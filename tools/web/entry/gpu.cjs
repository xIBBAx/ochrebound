// Native 4K, four samples. Time the entire rendering callback in GPU time.
// No screenshots, shader capture, synchronous waits or dynamic resolution.
"use strict";

const fs = require("node:fs");
const path = require("node:path");
const {launch,monitor} = require("./run.cjs");
const serve = require("./serve.cjs");
const {begin} = require("./identity.cjs");

function install() {
  localStorage.setItem("ochre.film","skip");
  localStorage.setItem("ochre.options",JSON.stringify({schema_version:2,quality:3,sun_hour:4,hour_clock:0}));
  const output = {errors:[], frames:[], msaa:[], size:[], renderer:"", disjoint:false};
  const queue = [];
  let gl, ext, active = false, draws = 0, submitted = 0;
  const context = HTMLCanvasElement.prototype.getContext;
  HTMLCanvasElement.prototype.getContext = function(type) {
    const ctx = context.apply(this,arguments);
    if (!gl && ctx && this.id === "cv" && type === "webgl2") {
      gl = ctx;
      ext = ctx.getExtension("EXT_disjoint_timer_query_webgl2");
      const info = ctx.getExtension("WEBGL_debug_renderer_info");
      output.renderer = info ? ctx.getParameter(info.UNMASKED_RENDERER_WEBGL) : "";
    }
    return ctx;
  };
  addEventListener("webglcontextlost", () => output.errors.push("context loss"),true);
  addEventListener("securitypolicyviolation", e => output.errors.push(e.effectiveDirective));
  const proto = WebGL2RenderingContext.prototype;
  for (const name of ["drawElements","drawArrays","drawElementsInstanced","drawArraysInstanced"]) {
    const call = proto[name];
    proto[name] = function() {
      if (this === gl) draws++;
      return call.apply(this,arguments);
    };
  }
  const storage = proto.renderbufferStorageMultisample;
  proto.renderbufferStorageMultisample = function(target,samples,format,w,h) {
    if (this === gl) output.msaa.push([samples,format,w,h]);
    return storage.apply(this,arguments);
  };
  const raf = requestAnimationFrame.bind(window);
  window.requestAnimationFrame = callback => raf(time => {
    if (!active) return callback(time);
    if (gl.isContextLost() || gl.getParameter(ext.GPU_DISJOINT_EXT)) {
      active = false;
      output.disjoint = true;
      return callback(time);
    }
    while (queue.length && gl.getQueryParameter(queue[0],gl.QUERY_RESULT_AVAILABLE)) {
      const q = queue.shift();
      output.frames.push(gl.getQueryParameter(q,gl.QUERY_RESULT)/1e6);
      gl.deleteQuery(q);
    }
    if (submitted === 360) {
      if (!queue.length) active = false;
      return callback(time);
    }
    const q = gl.createQuery(), before = draws;
    gl.beginQuery(ext.TIME_ELAPSED_EXT,q);
    try { return callback(time); }
    finally {
      gl.endQuery(ext.TIME_ELAPSED_EXT);
      if (draws > before) {
        submitted++;
        queue.push(q);
        const w = gl.drawingBufferWidth, h = gl.drawingBufferHeight;
        if (w !== output.size[0] || h !== output.size[1]) {
          if (output.size.length) output.errors.push("buffer resized");
          output.size = [w,h];
        }
      } else gl.deleteQuery(q);
    }
  });
  window.nativeProbe = {
    start() {
      if (!ext) throw Error("GPU timer unavailable");
      active = true;
    },
    done:() => !active,
    read:() => output
  };
}

function checkGPU(t) {
  const failures = [];
  const a = [...t.frames].sort((x,y) => x-y);
  const median = (a[179]+a[180])/2;
  if (!t.renderer || /swiftshader|llvmpipe|software/i.test(t.renderer)) failures.push("no hardware");
  if (t.disjoint !== false || t.errors.length || a.length !== 360 ||
      a.some(x => !(x > 0 && Number.isFinite(x)))) failures.push("invalid GPU timing");
  if (t.size[0] !== 3840 || t.size[1] !== 2160 ||
      !t.msaa.some(([samples,,w,h]) => samples === 4 && w === 3840 && h === 2160)) failures.push("native quality");
  if (!(median <= 14.7)) failures.push("GPU budget");
  return {failures,median,p95:a[341],max:a.at(-1)};
}

async function measure(browser, origin, scene) {
  const page = await browser.newPage({viewport:{width:3840,height:2160}});
  const log = {errors:[]};
  monitor(page,log);
  try {
    await page.addInitScript(install);
    await page.goto(origin,{waitUntil:"domcontentloaded",timeout:90000});
    await page.locator("#title.ready.night").waitFor({timeout:120000});
    if (scene === "street") {
      await page.locator("#wander").click();
      await page.waitForFunction(() => window.ochreBootReport().marks.playable > 0);
    }
    await page.waitForTimeout(1800);
    await page.evaluate(() => nativeProbe.start());
    await page.waitForFunction(() => nativeProbe.done(),undefined,{timeout:45000});
    const sample = await page.evaluate(() => nativeProbe.read());
    sample.errors.push(...log.errors);
    sample.stats = checkGPU(sample);
    return sample;
  } finally {
    await page.close();
  }
}

async function run() {
  const [dist,out,...extra] = process.argv.slice(2);
  if (!dist || !out || extra.length) throw Error("Use DIST NEW_OUTPUT");
  const digest = begin(dist,out);
  const site = await serve(dist);
  let browser;
  try {
    browser = await launch();
    for (const name of ["title","street"]) {
      const result = await measure(browser,site.origin,name);
      result.digest = digest;
      fs.writeFileSync(path.join(out,name+".json"),JSON.stringify(result,null,2));
      console.log(name,result.stats);
      if (result.stats.failures.length) process.exitCode = 1;
    }
  } finally {
    if (browser) await browser.close();
    site.close();
  }
}
if (require.main === module) run().catch(e => { console.error(e.message); process.exitCode = 1; });
module.exports = {checkGPU};
