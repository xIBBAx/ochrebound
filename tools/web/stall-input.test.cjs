"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const html = fs.readFileSync(path.join(__dirname, "webgl_living.html"), "utf8");
const begin = html.indexOf("const PAUSE_DELAY =");
const end = html.indexOf('document.addEventListener("visibilitychange"', begin);
assert.ok(begin > 0 && end > begin);

function watch() {
  const listeners = {};
  let now = 1000;
  let animation;
  const layer = {
    classList: new Set(),
    animate() { return animation = { currentTime: 0, cancel() {} }; }
  };
  layer.classList.remove = (...keys) => keys.forEach(key => layer.classList.delete(key));
  const context = {
    performance: { now: () => now },
    window: { addEventListener(name, handle) { listeners[name] = handle; } },
    document: { visibilityState: "visible", hasFocus: () => true },
    navigator: { onLine: true },
    getComputedStyle: () => ({ opacity: "1" }),
    setInterval: () => 1, clearInterval() {}, Spinner: { arm() {} }, leaving: true,
    stingerActive: false, filmActive: () => false, pendingMode: "wander",
    $: id => id === "pause" ? layer : {hidden: true}
  };
  vm.runInNewContext(html.slice(begin, end), context);
  context.pauseEnable(true);
  return {
    at(ms, frame) { now = ms; animation.currentTime = frame; },
    advance(ms) { now += ms; animation.currentTime += ms; },
    frame: context.gameFrameDone,
    tick: context.pauseTick,
    stop() { context.pauseEnable(false); },
    restart() { context.pauseEnable(true); },
    visible: () => layer.classList.has("block"),
    blocked(type, stamp = now, event = {}) {
      let canceled = false, stopped = false;
      listeners[type]({
        type, isTrusted: true, ...event, timeStamp: stamp,
        preventDefault() { canceled = true; },
        stopImmediatePropagation() { stopped = true; }
      });
      assert.equal(canceled, stopped);
      return stopped;
    }
  };
}

test("a tap queued by a 900 ms stall cannot pass the compositor before the next frame", () => {
  const game = watch();
  game.at(1100, 100);
  game.frame();
  game.tick();
  game.at(1399, 76);
  assert.equal(game.blocked("click"), false);
  game.at(2000, 76);
  for (const action of ["pointerdown", "mousedown", "pointerup", "mouseup", "click"]) {
    assert.equal(game.blocked(action, 1725), true, action);
  }
  game.tick();
  assert.ok(game.visible());
  game.at(2600, 1500);
  game.frame();
  game.tick();
  assert.ok(!game.visible());
  assert.ok(game.blocked("click", 1800));
  game.at(2900, 0);
  assert.ok(!game.blocked("click"));
});

test("regular ticks, blur and a fresh arm do not retain a stale input gate", () => {
  const game = watch();
  for (let ms = 1100; ms < 3200; ms += 100) {
    game.at(ms, 100);
    game.frame();
    game.tick();
    assert.ok(!game.visible());
    assert.ok(!game.blocked("pointerdown"));
  }
  game.at(4120, 1020);
  game.tick();
  assert.ok(game.blocked("click", 3750));
  game.stop();
  assert.ok(!game.blocked("click"));
  game.at(6790, 0);
  game.restart();
  assert.ok(!game.blocked("pointerdown"));
});

test("a failed Unity frame keeps Ishia visible until drawing resumes", () => {
  const game = watch();
  game.at(1100, 100);
  game.frame();
  game.tick();
  game.at(1510, 410);
  game.tick();
  assert.ok(!game.visible());
  game.at(1560, 460);
  game.tick();
  assert.ok(game.visible());
  game.at(1950, 850);
  game.tick();
  assert.ok(game.visible());
  game.frame();
  game.tick();
  assert.ok(!game.visible());
});

test("a stall after the last frame shows Ishia 450 ms after that frame, not after the next sample", () => {
  const game = watch();
  game.advance(100);
  game.frame();
  game.tick();
  game.advance(5);
  game.frame();
  game.advance(95);
  game.tick();
  game.advance(350);
  game.tick();
  assert.ok(!game.visible());
  game.advance(10);
  game.tick();
  assert.ok(game.visible());
  game.advance(250);
  game.frame();
  game.tick();
  assert.ok(game.visible());
  game.advance(25);
  game.tick();
  assert.ok(!game.visible());
});

test("encoding a postcard can stall a frame without losing its local file handoff", () => {
  const game = watch();
  game.at(1710, 21);
  const target = { download: "Ochrebound.png", protocol: "blob:" };
  assert.ok(!game.blocked("click", 1710, { isTrusted: false, target }));
  assert.ok(game.blocked("click", 1420, { target }));
  assert.ok(game.blocked("click", 1710, { isTrusted: false, target: { ...target, protocol: "https:" } }));
  assert.ok(game.blocked("click", 1710, { isTrusted: false, target: { protocol: "blob:" } }));
});
