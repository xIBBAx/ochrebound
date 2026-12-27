"use strict";
// Guards the page's half of the turning camera (turn.js): without the world every menu word opens the way it always has, and with Reduced Motion every page is still reached. Lives beside turn.js in tools/web.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const web = process.env.OCHRE_WEB || __dirname;                       // the folder with turn.js and webgl_living.html
const source = fs.readFileSync(path.join(web, "turn.js"), "utf8"), html = fs.readFileSync(path.join(web, "webgl_living.html"), "utf8");
const line = start => { const at = html.indexOf(start); assert.ok(at > 0 && html.indexOf(start, at + 1) < 0, "one line in the page: " + start); return html.slice(at, html.indexOf("\n", at)); };
// the four words of the menu that the camera may take over, as the page wires them
const words = ['  $("chapter").addEventListener("click", () => {', '  $("opts").addEventListener("click", () => {', '  $("sound").addEventListener("click", () => {'].map(line).join("\n");
const film = line('    if (source === "button" && turn.ready) {');

function page({ calm = false, tier = 2, mobile = false, net } = {}) {
  const opened = [], timers = [], els = {};
  const element = id => {
    const on = {}, names = new Set();
    return { id, on, hidden:false, inert:false, textContent:"", style:{ setProperty() {}, removeProperty() {} }, parentElement:null, offsetLeft:0, offsetTop:0, isConnected:true,
      classList:{ add:n => names.add(n), remove:n => names.delete(n), contains:n => names.has(n) }, focus() {}, animate() {}, contains:() => true, closest:() => null,
      querySelector:() => { const e = $(id + " .sheet"); e.parentElement = $(id); return e; }, getBoundingClientRect:() => ({ left:0, top:0, width:1600, height:900 }),
      addEventListener:(type, fn) => { (on[type] ||= []).push(fn); }, click() { for (const fn of on.click || []) fn({}); } };
  };
  const $ = id => els[id] ||= element(id);
  for (const id of ["chapters", "film", "ledger"]) $(id).hidden = true;
  $("film-frame").parentElement = $("film");
  const pane = { active:true, calm, intent:0, muted:1, paper:1, lookX:0, lookY:0 };
  const context = { console, $, pane, opened, busy:false, page:"title", fill:1, padUsed:false, innerWidth:1600, innerHeight:900, performance, Float64Array, Math,
    navigator:{ connection:net }, deviceInfo:{ isMobile:mobile }, activeTier:() => tier, mark() {}, touchTitle() {}, clearLockedNote() {}, choose() {}, strike() {}, enterStreet() {}, sendMode() {},
    lists:{ title:() => [$("wander")] }, notes:{ title:{} }, words:$("words"), foot:$("foot-l"), paper:$("paper"), edge:$("edge"), jamb:$("jamb"), title:$("title"), cv:$("cv"), document:{ activeElement:null, contains:() => true },
    getComputedStyle:() => ({ opacity:"1" }), requestAnimationFrame:fn => fn(), setTimeout:(fn, ms) => { timers.push({ fn, ms }); },
    openLedger:() => { opened.push("options"); $("ledger").hidden = false; }, showLockedChapter:() => opened.push("story note"), straightIn:to => opened.push(to), menuTheme() {} };
  context.window = { addEventListener() {} };
  vm.runInNewContext(source + "\n" + words + "\nfunction showFilm(source) { let arrived = null; " + film + " return arrived; }\nthis.showFilm = showFilm;", context, { filename:"turn.js" });
  const turn = context.window.ochreTurn;
  // what the game answers: how much of the picture each view is, and the rest of its 25 numbers
  const answer = (view, share = 1) => { const f = new Float32Array(25); f[0] = 1 - share; if (view) f[view] = share; else f[0] = 1; f[8] = 50; for (let i = 0; i < 16; i += 2) { f[9 + i] = .3 + (i % 8 === 2 || i % 8 === 4 ? .4 : 0); f[10 + i] = i % 8 > 3 ? .7 : .3; } turn.frame(f, 0); };
  return { turn, opened, timers, $, pane, context, answer };
}

const without = {
  "the world never comes (no paint, or a card that cannot hold it)":p => { p.turn.prepare(); for (const t of p.timers.splice(0)) t.fn(); assert.equal(p.turn.wanted, 0, "it was asked for"); p.turn.world(-1); assert.equal(p.turn.wanted, -1, "and is never asked for again"); },
  "the world is still on its way":p => { p.turn.prepare(); for (const t of p.timers.splice(0)) t.fn(); p.turn.world(0); },
  "nobody asked for it yet":() => {},
};
for (const [when, arrange] of Object.entries(without))
  test(when + ": Story, Options, Sound and the film open the old way", () => {
    const p = page(); arrange(p);
    p.$("chapter").click(); p.$("opts").click(); p.$("sound").click();
    assert.deepEqual(p.opened, ["story note", "options", "soundtrack"]);
    assert.equal(p.context.showFilm("button"), null, "the film waits for no wall");
    assert.equal(p.pane.intent, 0); assert.equal(p.turn.turned, false); assert.equal(p.$("ledger").classList.contains("world"), false); assert.equal(p.$("film").classList.contains("world"), false);
    p.turn.home(); assert.equal(p.turn.key("Escape"), null, "the keys stay the title's own"); assert.equal(p.turn.putAway(), false);
  });

test("a phone, the lowest tier and a slow or saving line are never asked to load the world", () => {
  for (const o of [{ mobile:true }, { tier:0 }, { net:{ saveData:true } }, { net:{ effectiveType:"3g" } }]) { const p = page(o); p.turn.prepare(); assert.equal(p.timers.length, 0); assert.equal(p.turn.wanted, -1); }
});

for (const calm of [false, true])
  test((calm ? "Reduced Motion" : "with the world") + ": every page is reached once its view fills the picture, not before", () => {
    const go = { story:["chapter", 1], options:["opts", 2], soundtrack:["sound", 3] };
    for (const [name, [word, view]] of Object.entries(go)) {
      const p = page({ calm }); p.turn.world(1); p.$(word).click(); assert.equal(p.turn.wanted, view); assert.deepEqual(p.opened, []);
      p.answer(view, .3); assert.deepEqual(p.opened, [], name + " waits for the turn"); assert.equal(p.$("chapters").hidden, true);
      p.answer(view, 1); if (name === "story") assert.equal(p.$("chapters").hidden, false); else assert.deepEqual(p.opened, [name]);
      p.answer(view, 1); assert.ok(p.opened.length <= 1, "once");
      if (calm) { assert.equal(p.$("words").style.transform, undefined, "the type does not swing"); assert.equal(p.$("ledger").classList.contains("world"), false, "no sheet flies up from the book"); }
      p.turn.home(); p.answer(0); assert.equal(p.turn.turned, false); assert.equal(p.turn.wanted, 0);
    }
    const p = page({ calm }); p.turn.world(1); const wall = p.context.showFilm("button"); assert.ok(wall, "the film waits for its wall"); assert.equal(p.turn.wanted, 4);
    let lit = false; wall.then(() => { lit = true; }); p.answer(4, 1); return new Promise(r => setImmediate(r)).then(() => assert.equal(lit, true));
  });

test("a world lost after it came (state -1) leaves no page behind", () => {
  const p = page(); p.turn.world(1); p.turn.world(-1); p.$("opts").click(); assert.deepEqual(p.opened, ["options"]);
});
