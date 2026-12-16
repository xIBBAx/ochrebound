"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const html = fs.readFileSync(path.join(__dirname, "webgl_living.html"), "utf8");
const gate = html.slice(html.indexOf("  const gameKeys ="), html.indexOf('  $("cv").addEventListener("click"'));
assert.match(gate, /addEventListener\("keydown"/);

// The player registers a bubbling window listener after the page. A handled
// gesture must have exactly one owner, even when the canvas gains focus mid-key.
function page() {
  const handlers = {};
  const state = {
    accepted:true, actions:0, page:"title", leaving:false, embedded:false,
    document:{}, window:{addEventListener(type, fn) { handlers[type] = fn; }},
    $: id => ({hidden:id !== "title"}),
    key() { if (state.accepted) state.actions++; return state.accepted; }
  };
  vm.runInNewContext(gate, state);
  state.send = (type, code, extra = {}) => {
    let reachedPlayer = true;
    handlers[type]?.({
      code, key:code === "Space" ? " " : code === "NumpadEnter" ? "Enter" : code,
      preventDefault() {}, stopImmediatePropagation() { reachedPlayer = false; }, ...extra
    });
    return reachedPlayer;
  };
  return state;
}

for (const code of ["Enter", "NumpadEnter", "Space"]) {
  test(code + " stays on the title until release, including repeat", () => {
    const p = page();
    assert.equal(p.send("keydown", code), false);
    assert.equal(p.send("keydown", code, {repeat:true}), false);
    assert.equal(p.actions, 1);
    p.accepted = false;
    assert.equal(p.send("keyup", code), false);
    assert.ok(p.send("keydown", code));
    assert.ok(p.send("keyup", code));
  });
}

test("browser shortcuts, native controls and independent gameplay keys survive", () => {
  const p = page();
  assert.ok(p.send("keydown", "Enter", {ctrlKey:true}));
  assert.equal(p.actions, 0);
  p.accepted = false;
  assert.ok(p.send("keydown", "Space"));
  assert.ok(p.send("keyup", "Space"));
  p.accepted = true;
  p.send("keydown", "Space");
  p.accepted = false;
  assert.ok(p.send("keyup", "Enter"));
  assert.ok(p.send("keydown", "ArrowLeft"));
  p.send("blur");
  assert.ok(p.send("keydown", "Space", {repeat:true}));
  assert.ok(p.send("keyup", "Space"));
});
