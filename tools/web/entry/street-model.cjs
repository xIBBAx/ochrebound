// node tools/web/entry/street-model.cjs DIST NEW_OUTPUT
// A movement test, separate from the uninstrumented frame-time gates.
"use strict";

const fs = require("node:fs");
const path = require("node:path");
const {begin} = require("./identity.cjs");
const {launch, monitor} = require("./run.cjs");
const serve = require("./serve.cjs");

function observe(hour) {
  localStorage.setItem("ochre.film", "skip");
  localStorage.setItem("ochre.options", JSON.stringify({schema_version:2, quality:3, hour_clock:0, sun_hour:hour}));
  const gl = WebGL2RenderingContext.prototype;
  const sources = new WeakSet(), programs = new WeakMap();
  const links = window.streetPrograms = [];
  const {shaderSource, attachShader, linkProgram, useProgram, getProgramParameter} = gl;
  gl.shaderSource = function(shader, text) {
    // StreetModel's gouache and hearth uniforms distinguish it from the lit planes.
    if (text.includes("_Flatten") && text.includes("_Gloss") && text.includes("_OchreHearth2")) {
      sources.add(shader);
    }
    return shaderSource.apply(this, arguments);
  };
  gl.attachShader = function(program, shader) {
    if (sources.has(shader)) programs.set(program, {linked:null, lastUse:null, waitMs:0});
    return attachShader.apply(this, arguments);
  };
  gl.linkProgram = function(program) {
    const record = programs.get(program);
    if (record) {
      record.linked = performance.now();
      links.push(record);
    }
    return linkProgram.apply(this, arguments);
  };
  gl.getProgramParameter = function(program) {
    const record = programs.get(program);
    if (!record) return getProgramParameter.apply(this, arguments);
    const start = performance.now();
    const value = getProgramParameter.apply(this, arguments);
    record.waitMs = Math.max(record.waitMs, performance.now() - start);
    return value;
  };
  gl.useProgram = function(program) {
    const record = programs.get(program);
    if (record) record.lastUse = performance.now();
    return useProgram.apply(this, arguments);
  };
}

async function walk(browser, origin, hour) {
  const record = {hour, errors:[]};
  const page = await browser.newPage({viewport:{width:1920, height:1080}});
  try {
    monitor(page, record);
    await page.addInitScript(observe, hour);
    await page.goto(origin, {waitUntil:"domcontentloaded", timeout:90000});
    await page.locator("#title.ready").waitFor({timeout:120000});
    await page.locator("#wander").click();
    await page.waitForFunction(() => window.ochreBootReport().marks.playable > 0, undefined, {timeout:8000});
    await page.keyboard.down("d");
    await page.waitForTimeout(1600);
    await page.keyboard.press("q", {delay:65});
    await page.waitForTimeout(2700);
    await page.keyboard.up("d");
    const data = await page.evaluate(() => {
      const marks = window.ochreBootReport().marks;
      return {ready:marks["menu-ready"], playable:marks.playable, links:window.streetPrograms};
    });
    Object.assign(record, data);
    if (!data.links.some(p => p.lastUse >= data.playable)) record.errors.push("walk did not use StreetModel");
    if (!data.links.some(p => p.linked < data.ready)) record.errors.push("StreetModel not ready on title");
    if (data.links.some(p => p.linked >= data.ready)) record.errors.push("late StreetModel link");
  } catch (error) {
    record.errors.push(error.message.slice(0,400));
  } finally {
    await page.close();
  }
  return record;
}

async function main(root, out) {
  if (!root || !out) throw Error("Use street-model.cjs DIST NEW_OUTPUT");
  const report = {digest:begin(root, out), cases:[]};
  const site = await serve(root);
  let browser;
  try {
    for (const hour of [0,4]) {
      // Separate processes keep the daylight run from priming the night shader cache.
      browser = await launch();
      const row = await walk(browser, site.origin, hour);
      await browser.close();
      browser = null;
      report.cases.push(row);
      console.log(hour, row.links, row.errors);
    }
    report.ok = report.cases.every(r => !r.errors.length);
    if (!report.ok) process.exitCode = 1;
  } finally {
    fs.writeFileSync(path.join(out, "street-model.json"), JSON.stringify(report, null, 2));
    if (browser) await browser.close();
    site.close();
  }
}
main(...process.argv.slice(2)).catch(e => { console.error(e.message); process.exitCode = 1; });
