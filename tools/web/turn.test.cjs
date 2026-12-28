"use strict";
// Guards the page's half of the turning camera (turn.js): moving to a line of the menu turns the head and leaves the menu up, a press opens the page there, without the world every page still opens, and with Reduced Motion every page is still reached. Lives beside turn.js in tools/web.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const web = process.env.OCHRE_WEB || __dirname;                       // the folder with turn.js and webgl_living.html
const source = fs.readFileSync(path.join(web, "turn.js"), "utf8"), html = fs.readFileSync(path.join(web, "webgl_living.html"), "utf8");
const line = start => { const at = html.indexOf(start); assert.ok(at > 0 && html.indexOf(start, at + 1) < 0, "one line in the page: " + start); return html.slice(at, html.indexOf("\n", at)); };
// the words of the menu that the camera may take over, as the page wires them, and the way a line is chosen
const words = ['  $("chapter").addEventListener("click", () => {', '  $("opts").addEventListener("click", () => {', '  $("sound").addEventListener("click", () => {'].map(line).join("\n");
const film = line('    if (source === "button" && turn.ready) {'), choosing = line('  function choose(p, i, explain = true) {');
const MENU = ["wander", "chapter", "sound", "opts", "opening", "trailer"];

function page({ calm = false, tier = 2, mobile = false, net } = {}) {
  const opened = [], timers = [], els = {}, clock = { t:0 };
  const element = id => {
    const on = {}, names = new Set();
    return { id, on, hidden:false, inert:false, textContent:"", dataset:{}, style:{ setProperty() {}, removeProperty() {} }, parentElement:null, offsetLeft:0, offsetTop:0, isConnected:true,
      classList:{ add:n => names.add(n), remove:n => names.delete(n), contains:n => names.has(n), toggle:(n, v) => { if (v) names.add(n); else names.delete(n); } }, focus() {}, animate() {}, contains:() => true, closest:() => null,
      querySelector:() => { const e = $(id + " .sheet"); e.parentElement = $(id); return e; }, getBoundingClientRect:() => ({ left:0, top:0, width:1600, height:900 }),
      addEventListener:(type, fn) => { (on[type] ||= []).push(fn); }, click() { for (const fn of on.click || []) fn({}); } };
  };
  const $ = id => els[id] ||= element(id);
  for (const id of ["chapters", "film", "ledger"]) $(id).hidden = true;
  $("film-frame").parentElement = $("film");
  const pane = { active:true, calm, intent:0, muted:1, paper:1, lookX:0, lookY:0 };
  const context = { console, $, pane, opened, busy:false, page:"title", fill:1, padUsed:false, lockedNoteTimer:0, innerWidth:1600, innerHeight:900, performance:{ now:() => clock.t }, Float64Array, Math, Promise,
    navigator:{ connection:net }, deviceInfo:{ isMobile:mobile }, activeTier:() => tier, mark() {}, touchTitle() {}, clearLockedNote() {}, selectMargin() {}, strike() {}, enterStreet() {}, sendMode() {}, countWanderChoice() {},
    lists:{ title:() => MENU.map($) }, sel:{ title:0 }, notes:{ title:$("note") }, words:$("words"), foot:$("foot-l"), paper:$("paper"), edge:$("edge"), jamb:$("jamb"), title:$("title"), cv:$("cv"), document:{ activeElement:null, contains:() => true },
    getComputedStyle:() => ({ opacity:"1" }), requestAnimationFrame:fn => fn(), setTimeout:(fn, ms) => { timers.push({ fn, ms }); return timers.at(-1); }, clearTimeout:t => { const i = timers.indexOf(t); if (i >= 0) timers.splice(i, 1); }, drift:(el, on) => { el.gone = !on; el.inert = !on; },
    openLedger:() => { opened.push("options"); $("ledger").hidden = false; }, showLockedChapter:() => opened.push("story note"), straightIn:to => opened.push(to), menuTheme() {} };
  context.window = { addEventListener() {} };
  vm.runInNewContext(source + "\n" + choosing + "\n" + words + "\nfunction showFilm(source) { let arrived = null; " + film + " return arrived; }\nthis.showFilm = showFilm; this.choose = choose;", context, { filename:"turn.js" });
  const turn = context.window.ochreTurn;
  // what the game answers after a draw: how much of the picture each view is, and the rest of its 25 numbers; `draws` of them, 50 ms apart
  const answer = (view, share = 1, draws = 1) => { const f = new Float32Array(25); f[0] = 1 - share; if (view) f[view] = share; else f[0] = 1; f[8] = 50; for (let i = 0; i < 16; i += 2) { f[9 + i] = .3 + (i % 8 === 2 || i % 8 === 4 ? .4 : 0); f[10 + i] = i % 8 > 3 ? .7 : .3; } for (let i = 0; i < draws; i++) { clock.t += 50; turn.frame(f, 0); } };
  // the menu's light moves to a line, and rests there as long as a hand does
  const move = id => context.choose("title", MENU.indexOf(id)), rest = () => { for (const t of timers.splice(0)) t.fn(); };
  return { turn, opened, timers, $, pane, context, answer, move, rest };
}

const without = {
  "the world never comes (no paint, or a card that cannot hold it)":p => { p.turn.prepare(); assert.equal(p.turn.wanted, 0, "it was asked for"); p.turn.world(-1); assert.equal(p.turn.wanted, -1, "and is never asked for again"); },
  "the world is still on its way":p => { p.turn.prepare(); p.turn.world(0); },
  "nobody asked for it yet":() => {},
};
for (const [when, arrange] of Object.entries(without))
  test(when + ": Options, Sound and the film open the old way, and the card of the story lies on the paper until it is put away", () => {
    const p = page(); arrange(p); const asked = p.turn.wanted;
    p.$("chapter").click(); assert.equal(p.$("chapters").hidden, false); assert.equal(p.$("words").gone, true); p.rest(); assert.equal(p.$("chapters").hidden, false, "it does not go by itself");
    assert.equal(p.turn.key("Escape"), true); p.rest(); assert.equal(p.$("chapters").hidden, true); assert.equal(p.$("words").gone, false);
    p.$("opts").click(); p.$("sound").click();
    assert.deepEqual(p.opened, ["options", "soundtrack"]);
    assert.equal(p.context.showFilm("button"), null, "the film waits for no wall");
    assert.equal(p.pane.intent, 0); assert.equal(p.turn.turned, false); assert.equal(p.turn.wanted, asked); assert.equal(p.$("ledger").classList.contains("world"), false); assert.equal(p.$("film").classList.contains("world"), false);
    p.turn.home(); assert.equal(p.turn.key("Escape"), null, "the keys stay the title's own"); assert.equal(p.turn.putAway(), false);
  });

test("a phone, the lowest tier and a line that saves data are never asked to load the world; a slow line is, for the street it waited for is seven times as much", () => {
  for (const o of [{ mobile:true }, { tier:0 }, { net:{ saveData:true } }]) { const p = page(o); p.turn.prepare(); assert.equal(p.turn.wanted, -1); }
  const slow = page({ net:{ effectiveType:"3g" } }); slow.turn.prepare(); assert.equal(slow.turn.wanted, 0);
  const phone = page({ mobile:true }); phone.$("chapter").click(); assert.deepEqual(phone.opened, ["story note"]);
});

const lines = { chapter:1, sound:3, opts:2, opening:4 };
for (const calm of [false, true])
  test((calm ? "Reduced Motion" : "with the world") + ": moving down the menu turns the head line by line, and the menu stays up", () => {
    const p = page({ calm }); p.turn.prepare(); p.turn.world(1); p.move("wander"); p.rest(); assert.equal(p.turn.wanted, 0);
    for (const [id, view] of Object.entries(lines)) {
      p.move(id); p.rest(); assert.equal(p.turn.wanted, view, id); p.answer(view, .4, 8); p.answer(view, 1, 8);
      assert.equal(p.turn.turned, true); assert.deepEqual(p.opened, [], "nothing opens by itself"); assert.equal(p.$("chapters").hidden, true);
      for (const el of ["words", "foot-l"]) { assert.equal(p.$(el).inert, false); assert.ok(!p.$(el).style.opacity, el + " keeps its ink"); assert.ok(!p.$(el).style.visibility); }
      assert.ok(!p.$("paper").style.opacity, "the paper stays");
    }
    p.move("trailer"); p.rest(); assert.equal(p.turn.wanted, 4, "a link looks nowhere of its own");
    assert.equal(p.turn.key("ArrowUp"), null, "the keys stay the menu's own"); p.move("wander"); p.rest(); assert.equal(p.turn.wanted, 0); p.answer(0); assert.equal(p.turn.turned, false);
  });

test("a pointer that only crosses a line turns nobody's head, and a line chosen before the world is here is turned to when it comes", () => {
  const p = page(); p.turn.prepare(); p.turn.world(1); p.move("chapter"); p.move("sound"); p.move("opts"); assert.equal(p.turn.wanted, 0); assert.equal(p.timers.length, 1); assert.ok(p.timers[0].ms <= 150); p.rest(); assert.equal(p.turn.wanted, 2);
  const q = page(); q.turn.prepare(); q.move("opts"); q.rest(); assert.equal(q.turn.wanted, 0); q.turn.world(1); assert.equal(q.turn.wanted, 2);
});

test("Escape looks back at the street while the menu is up", () => {
  const p = page(); p.turn.prepare(); p.turn.world(1); assert.equal(p.turn.key("Escape"), null); p.move("sound"); p.rest(); p.answer(3, 1, 4); assert.equal(p.turn.key("Escape"), true); assert.equal(p.turn.wanted, 0); assert.equal(p.context.sel.title, 0); p.rest(); assert.equal(p.turn.wanted, 0);
});

test("the wait under the paper ends when the world is here, when it is not coming, and in any case in time", async () => {
  const p = page(); await p.turn.here(20000); p.turn.prepare(); let there = 0; p.turn.here(20000).then(() => { there++; }); p.turn.world(0); await null; assert.equal(there, 0); p.turn.world(1); await null; await null; assert.equal(there, 1); await p.turn.here(20000);
  const q = page(); q.turn.prepare(); q.turn.here(20000).then(() => { there++; }); q.turn.world(-1); await null; await null; assert.equal(there, 2);
  const r = page(); r.turn.prepare(); r.turn.here(20000).then(() => { there++; }); assert.equal(r.timers[0].ms, 20000); r.rest(); await null; await null; assert.equal(there, 3);
});

for (const calm of [false, true])
  test((calm ? "Reduced Motion" : "with the world") + ": every page is reached once its view fills the picture, not before, and closing it brings the menu back over the same view", () => {
    const go = { story:["chapter", 1], options:["opts", 2], soundtrack:["sound", 3] };
    for (const [name, [word, view]] of Object.entries(go)) {
      const p = page({ calm }); p.turn.prepare(); p.turn.world(1); p.$(word).click(); assert.equal(p.turn.wanted, view); assert.equal(p.turn.opened, view); assert.deepEqual(p.opened, []);
      p.answer(view, .3, 12); assert.deepEqual(p.opened, [], name + " waits for the turn"); assert.equal(p.$("chapters").hidden, true); assert.equal(p.$("words").style.visibility, "hidden", "the menu has lifted off"); assert.equal(p.$("words").inert, true);
      p.answer(view, 1, 12); if (name === "story") assert.equal(p.$("chapters").hidden, false); else assert.deepEqual(p.opened, [name]);
      p.answer(view, 1, 12); assert.ok(p.opened.length <= 1, "once");
      if (calm) assert.equal(p.$("ledger").classList.contains("world"), false, "no sheet flies up from the book");
      if (name === "options" && !calm) assert.equal(p.turn.putAway(() => {}), true); else p.turn.back();
      assert.equal(p.turn.opened, 0); assert.equal(p.turn.wanted, view, "the head stays"); p.answer(view, 1, 40); assert.equal(p.$("words").style.visibility, ""); assert.equal(p.$("words").style.opacity, "", "the menu is back");
      p.turn.home(); assert.equal(p.turn.wanted, 0); p.answer(0); assert.equal(p.turn.turned, false);
    }
    const p = page({ calm }); p.turn.prepare(); p.turn.world(1); const wall = p.context.showFilm("button"); assert.ok(wall, "the film waits for its wall"); assert.equal(p.turn.wanted, 4);
    let lit = false; wall.then(() => { lit = true; }); p.answer(4, 1, 12); return new Promise(r => setImmediate(r)).then(() => assert.equal(lit, true));
  });

test("a page opened from its own line opens at once, for the head is there already", () => {
  const p = page(); p.turn.prepare(); p.turn.world(1); p.move("opts"); p.rest(); p.answer(2, 1, 30); assert.deepEqual(p.opened, []); p.$("opts").click(); p.answer(2, 1, 6); assert.deepEqual(p.opened, ["options"]);
});

test("the game is told while the film hides the whole picture, while the paper waits for the world, and whether the paper is there at all", async () => {
  const p = page(); p.turn.prepare(); const wait = p.turn.here(20000); assert.equal(p.turn.waiting, true); p.turn.world(1); await wait; assert.equal(p.turn.waiting, false);
  p.move("opening"); p.rest(); assert.equal(p.pane.intent, 6, "the head turns behind the paper"); p.answer(4, 1, 4);
  p.context.showFilm("button"); assert.equal(p.pane.intent, 5); p.answer(4, 1, 4); assert.equal(p.turn.covered, false, "still on its way up from the wall"); p.answer(4, 1, 40); assert.equal(p.turn.covered, true);
  assert.equal(p.turn.putAway(() => {}), true); assert.equal(p.turn.covered, false, "the wall must be there to go back to"); assert.equal(p.pane.intent, 6); p.answer(4, 1); assert.equal(p.turn.covered, false);
  p.move("wander"); p.rest(); assert.equal(p.pane.intent, 6, "all the way home"); p.answer(0); assert.equal(p.pane.intent, 0);
  const o = page(); o.turn.prepare(); o.turn.world(1); o.$("opts").click(); o.answer(2, 1, 60); assert.equal(o.turn.covered, false, "the open ledger leaves the world round it to be seen");
});

test("a world lost after it came (state -1) leaves no page behind", () => {
  const p = page(); p.turn.prepare(); p.turn.world(1); p.turn.world(-1); p.$("opts").click(); assert.deepEqual(p.opened, ["options"]);
});
