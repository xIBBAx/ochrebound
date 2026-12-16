// Replay the same routes as TitleRouteTests.cs, retaining the failing prefix.
"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const serve = require("./serve.cjs");
const {begin} = require("./identity.cjs");
const probe = require("./probe.cjs");
const {launch, monitor, backToTitle} = require("./run.cjs");
const {checkReturn} = require("./check.cjs");
const cases = require("../../../unity/Ochrebound/Assets/Ochrebound/Tests/EditMode/TitleRoutes.json");

async function route(page, row, history) {
  const press = key => page.keyboard.press(key, {delay:55});
  const state = name => page.locator('#title[data-state="' + name + '"]').waitFor({state:"attached",timeout:6000});
  const focus = selector => page.locator(selector+":focus").waitFor({timeout:6000});
  history.push({button:row.button});
  await page.locator("#chapter").hover();
  await press("Escape");
  await focus("#wander");
  for (let i = 0; i < row.arrows; i++) await press("ArrowDown");
  await focus("#"+row.button);
  const key = await page.evaluate(() => entryProbe.snapshot());
  history.at(-1).before = key;
  assert.deepEqual(checkReturn(key,row.button),[]);
  await press(row.press);
  await state(row.state);
  await focus(row.focus);
  if (row.state === "Wander") {
    await page.waitForTimeout(780);
    history.at(-1).back = await backToTitle(page);
  } else {
    if (row.state === "Folio") await page.waitForTimeout(1600);
    await press("Escape");
    await focus("#"+row.restored);
    await page.waitForTimeout(650);
    history.at(-1).back = await page.evaluate(() => entryProbe.snapshot());
  }
  assert.deepEqual(checkReturn(history.at(-1).back,row.restored),[]);
}

function qualityFaults(expected, before, now) {
  const errors = [];
  if (now.shown !== expected.preview || now.saved !== expected.saved) errors.push("quality");
  if (!now.focus || !now.bc7[0] || !now.bc7[1]) errors.push("unobserved");
  if (before && expected.upload) {
    if (!(now.bc7[0] > before.bc7[0] && now.bc7[1] > before.bc7[1])) errors.push("missing uploads");
  } else if (before && !now.bc7.every((count,i) => count === before.bc7[i])) {
    errors.push("unexpected residency change");
  }
  return errors;
}

async function quality(page, history) {
  const button = page.locator("#rows .row").filter({has:page.locator(".l",{hasText:/^Quality$/})}).locator("button");
  let previous;
  for (const s of cases.quality) {
    switch (s.event) {
      case "Open": await page.locator("#opts").click(); break;
      case "Next": await button.click(); break;
      case "Save": await page.locator('#acts [data-act="0"]').click(); break;
      case "Discard": await page.locator('#acts [data-act="1"]').click(); break;
      default: throw Error("Unknown event "+s.event);
    }
    // Persistence is deferred until the new picture has drawn for two seconds.
    if (s.event === "Save") {
      await page.waitForFunction(quality => document.getElementById("now").textContent === "Saved" &&
        JSON.parse(localStorage.getItem("ochre.options")).quality === quality, s.saved, {timeout:12000});
    }
    await page.waitForTimeout(730);
    const now = await page.evaluate(() => ({
      shown:OchreTiers.LABEL.indexOf(document.querySelector("#rows .vt").innerText.trim()),
      saved:JSON.parse(localStorage.getItem("ochre.options")).quality,
      focus:document.getElementById("ledger").contains(document.activeElement),
      owner:document.activeElement.id || document.activeElement.className,
      bc7:entryProbe.snapshot().bc7
    }));
    history.push({step:s.event,...now});
    assert.deepEqual(qualityFaults(s,previous,now),[]);
    previous = now;
  }
}

async function run() {
  const [dist,out,...extra] = process.argv.slice(2);
  if (!dist || !out || extra.length) throw Error("Use DIST NEW_OUTPUT");
  const digest = begin(dist,out);
  const log = {digest,ok:false,history:[],quality:[],errors:[]};
  const site = await serve(dist);
  let browser, page;
  try {
    browser = await launch();
    page = await browser.newPage({viewport:{width:1440,height:900}});
    monitor(page,log);
    await page.addInitScript(probe,{hour:0,quality:cases.quality[0].preview});
    await page.goto(site.origin,{waitUntil:"domcontentloaded",timeout:90000});
    await page.locator("#title.ready").waitFor({timeout:120000});
    for (const row of [...cases.routes].sort((a,b) => a.arrows-b.arrows)) {
      await route(page,row,log.history);
    }
    // Close and reopen before the delayed hide from the last close can run.
    await page.locator("#opts").click();
    await page.locator("#ledger .sheet:focus").waitFor({timeout:4000});
    await page.keyboard.press("Escape");
    await page.locator("#opts:focus").waitFor({timeout:4000});
    await page.keyboard.press("Enter");
    await page.locator("#ledger .sheet:focus").waitFor({timeout:4000});
    await page.waitForTimeout(420);
    log.reopened = await page.locator("#ledger:not([hidden]) .sheet:focus").count();
    assert.equal(log.reopened,1);
    await page.keyboard.press("Escape");
    await page.locator("#opts:focus").waitFor({timeout:4000});
    await page.waitForTimeout(450);
    await quality(page,log.quality);
    const {faults, shifts} = await page.evaluate(() => entryProbe.finish());
    log.errors.push(...faults);
    assert.deepEqual(shifts,[]);
    assert.deepEqual(log.errors,[]);
    log.ok = true;
  } catch (error) {
    log.errors.push(error.message.slice(0,450));
    if (page && !page.isClosed()) await page.screenshot({path:path.join(out,"stopped.png")});
    throw error;
  } finally {
    fs.writeFileSync(path.join(out,"routes.json"),JSON.stringify(log,null,2));
    if (browser) await browser.close();
    site.close();
  }
}
if (require.main === module) run().catch(e => { console.error(e.message); process.exitCode = 1; });
module.exports = {qualityFaults,cases};
