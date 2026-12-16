// From a clean checkout run npm ci --prefix tools/web/bench then
// node tools/web/bench/node_modules/playwright/cli.js install chromium --no-shell
// node tools/web/entry/run.cjs DIST NEW_OUTPUT [--development] [--native | --case night] [--visits 100]
"use strict";

const fs = require("node:fs");
const {createHash} = require("node:crypto");
const path = require("node:path");
const {parseArgs} = require("node:util");
const {createRequire} = require("node:module");
const {check, checkHeap, checkReturn} = require("./check.cjs");
const serve = require("./serve.cjs");
const {begin} = require("./identity.cjs");
const probe = require("./probe.cjs");
const {inspect} = require("./texture.cjs");
const bench = createRequire(path.join(__dirname,"../bench/package.json"));

const cases = {
  immediate: {viewport:[1440,900], hour:0, immediate:true},
  day: {viewport:[1920,1080], hour:0},
  keyboard: {viewport:[1366,768], hour:4, key:"Enter"},
  space: {viewport:[1440,900], hour:0, key:"Space"},
  flick: {viewport:[1440,900], hour:0, flick:true},
  night: {viewport:[1920,1080], hour:4}
};

const nativeCases = {
  nativeDay: {viewport:[3840,2160], hour:0},
  nativeNight: {viewport:[3840,2160], hour:4}
};

const pause = ms => new Promise(resolve => setTimeout(resolve,ms));
async function backToTitle(page) {
  // The pause page is drawn in Unity. Traverse it with its actual keys.
  await page.keyboard.press("Escape", {delay:65});
  await pause(950);
  for (let i = 0; i < 5; i++) {
    await page.keyboard.press("ArrowDown", {delay:65});
    await pause(115);
  }
  await page.keyboard.press("Enter", {delay:65});
  await page.locator("#title.ready:not([hidden])").waitFor({timeout:10000});
  await page.waitForFunction(() => window.ochreWindow.active && !document.querySelector("#menu").inert);
  await pause(720);
  return page.evaluate(() => entryProbe.snapshot());
}

async function activate(page, row) {
  if (row.key) {
    // A keyboard choice must win even with the mouse over another item.
    await page.locator("#sound").hover();
    await page.keyboard.press("Escape");
    await page.locator("#wander:focus").waitFor({timeout:4000});
    await pause(500);
    const snapshot = await page.evaluate(() => entryProbe.snapshot());
    if (checkReturn(snapshot,"wander").length) throw Error("stale hover before keyboard activation");
    await page.keyboard.press(row.key);
    return;
  }
  const b = await page.locator("#wander").boundingBox();
  const x = Math.round(b.x + b.width * .35), y = Math.round(b.y + b.height / 2);
  if (!row.immediate) {
    await page.mouse.move(x,y,{steps:12});
    await pause(950);
  }
  if (row.flick) {
    await page.mouse.move(row.viewport[0]*.65,row.viewport[1]*.67);
    await pause(110);
  }
  await page.mouse.click(x,y);
}

function monitor(page, log) {
  page.on("pageerror", e => log.errors.push(e.message));
  page.on("response", r => {
    if (r.status() >= 400) log.errors.push(r.status()+" "+new URL(r.url()).pathname);
  });
  page.on("console", m => {
    const s = m.text();
    if (s === "entry-observer") log.console = true;
    if (m.type() === "error" || /\[Exception\]|shader error/i.test(s)) log.errors.push(s.slice(0,300));
    for (const [label,key] of [["OCHRE_FLIGHT ","frames"],["OCHRE_GC ","heap"]]) {
      if (!s.includes(label)) continue;
      try { log[key] = JSON.parse(s.split(label)[1].split("\n")[0]); }
      catch (e) { log.errors.push(key+" counter read failed: "+e.message); }
    }
  });
}

async function visit(browser, origin, name, out, development, visits, digest) {
  const native = Object.hasOwn(nativeCases,name);
  const row = native ? nativeCases[name] : cases[name];
  const [width,height] = row.viewport;
  const page = await browser.newPage({viewport:{width,height}});
  const run = {name,digest,development,visits,errors:[],failures:[],console:false,returns:[]};
  monitor(page,run);
  const save = () => fs.writeFileSync(path.join(out,name+".json"),JSON.stringify(run,null,2));
  try {
    await page.addInitScript(probe,{quality:native ? 3 : 2,hour:row.hour});
    const gc = "?ochre-gc=1&ochre-gc-menu=handoff&ochre-gc-seconds=1.9";
    await page.goto(origin + (development ? gc : ""),{waitUntil:"domcontentloaded",timeout:90000});
    await page.evaluate(() => console.info("entry-observer"));
    await page.waitForFunction(() => document.querySelector("#title.ready, #lost:not([hidden])"),
      undefined, {timeout:120000});
    await page.evaluate(() => entryProbe.bind());
    await activate(page,row);
    await page.waitForFunction(() => document.getElementById("title").hidden &&
      window.ochreBootReport().marks.playable > 0, undefined, {timeout:8000});
    await pause(820);
    run.trace = await page.evaluate(() => entryProbe.finish());
    run.report = check(run.trace,native);
    run.failures.push(...run.report.failures);
    if (development) {
      for (let n=0; n<50 && (!run.frames || !run.heap); n++) await pause(100);
      run.failures.push(...checkHeap(run.heap,run.frames));
    }
    if (!run.console) run.failures.push("missing console");
    for (let i = 0; i < visits; i++) {
      if (i) {
        await page.locator("#wander").click();
        await page.locator("#title[hidden]").waitFor({state:"attached",timeout:8000});
        await pause(640);
      }
      const back = await backToTitle(page);
      run.returns.push(back);
      run.failures.push(...checkReturn(back,"wander"));
      if (run.failures.length || run.errors.length) break;
      if ((i+1)%10 === 0) save();
    }
    const final = await page.evaluate(() => entryProbe.finish().faults);
    if (final.length) run.errors.push(...final);
    run.texture = inspect(run.trace.bc7,run.returns,visits);
    run.failures.push(...run.texture.failures);
  } catch (e) {
    run.errors.push(e.message.slice(0,500));
  } finally {
    run.ok = !run.errors.length && !run.failures.length;
    save();
    if (!run.ok && !page.isClosed()) await page.screenshot({path:path.join(out,name+".png"),timeout:8000});
    await page.close();
  }
  return {name,ok:run.ok,errors:run.errors,failures:run.failures,ms:run.report?.ms,
    draws:run.report?.draws,visits:run.returns.length,gcBytes:run.heap?.gc_bytes_total};
}

function launch() {
  const {chromium} = bench("playwright");
  return chromium.launch({channel:"chromium",headless:true,args:[
    "--enable-gpu","--enable-webgl","--force_high_performance_gpu",
    ...(process.platform === "win32" ? ["--use-angle=d3d11"] : [])
  ]});
}

async function run() {
  const {values,positionals} = parseArgs({allowPositionals:true,options:{
    native:{type:"boolean",default:false},
    case:{type:"string"}, development:{type:"boolean",default:false}, visits:{type:"string",default:"1"}
  }});
  const [root,out] = positionals;
  const count = Number(values.visits);
  if (positionals.length !== 2 || !Number.isInteger(count) || count < 1 || count > 100 ||
      (values.case !== undefined && (values.native || !Object.hasOwn(cases,values.case))) ||
      (count > 1 && !values.case)) throw Error("Use DIST NEW_OUTPUT [--development] [--native | --case "+Object.keys(cases).join("|")+"] [--visits 1..100 for one case]");
  const digest = begin(root,out);
  const report = {digest,ok:false,runs:[],node:process.version};
  let site, browser;
  try {
    site = await serve(root);
    browser = await launch();
    report.browser = browser.version();
    for (const key of values.case ? [values.case] : Object.keys(values.native ? nativeCases : cases)) {
      const result = await visit(browser,site.origin,key,out,values.development,count,digest);
      const trace = fs.readFileSync(path.join(out,key+".json"));
      result.traceSha256 = createHash("sha256").update(trace).digest("hex");
      report.runs.push(result);
      console.log(key, result.ok ? "passed" : "failed",result.draws?.p99,result.draws?.max,result.failures);
    }
    report.ok = report.runs.length > 0 && report.runs.every(s => s.ok);
  } finally {
    fs.writeFileSync(path.join(out,"index.json"),JSON.stringify(report,null,2));
    if (browser) await browser.close();
    if (site) site.close();
  }
  if (!report.ok) process.exitCode = 1;
}
if (require.main === module) run().catch(e => { console.error(e.message); process.exitCode = 1; });
module.exports = {launch, backToTitle, monitor};
