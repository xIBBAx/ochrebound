"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const html = fs.readFileSync(path.join(__dirname, "webgl_living.html"), "utf8");
const factory = html.slice(html.indexOf("// every <video>"), html.indexOf("const M = /*MANIFEST*/"));
const url = "blob:test#giants/idle.mp4";

// Exercise the page's video factory against the readiness check in Unity 6000.6.10.
// Media time advances between drawings. One call represents one Unity draw.
function player(source = url, support = true) {
  let now = 0, notify;
  const document = {createElement() { return new EventTarget(); }};
  const window = {ochreGiantUrls:{idle:url}};
  vm.runInNewContext(factory, {window, document, performance:{now:() => now}});
  const video = document.createElement("video");
  Object.assign(video, {src:source, currentSrc:source, isLoaded:true, paused:false, ended:false});
  if (support) {
    video.requestVideoFrameCallback = callback => { assert.equal(notify, undefined); notify = callback; return 1; };
    video.cancelVideoFrameCallback = () => { notify = undefined; };
  }
  const fire = name => video.dispatchEvent(new Event(name));
  fire("playing");
  return {
    video, fire,
    present() { const f = notify; notify = undefined; f?.(); },
    draw(ms = 14) {
      now += ms;
      video.currentTime = now / 1000;
      if (!video.isLoaded || video.lastUpdateTextureTime === video.currentTime || video.seeking) return false;
      video.lastUpdateTextureTime = video.currentTime;
      return true;
    }
  };
}

test("three draws of one giant picture upload once, then admit the next picture", () => {
  const p = player();
  const transfers = [];
  for (let i = 0; i < 12; i++) {
    if (i % 3 === 0) p.present();
    if (p.draw()) transfers.push(i);
  }
  assert.deepEqual(transfers, [0, 3, 6, 9]);
  assert.equal(p.video.currentTime, .168);
});

test("a seek, resume and missed notification all recover without changing the media clock", () => {
  const p = player();
  assert.ok(p.draw());
  assert.equal(p.draw(), false);
  p.video.seeking = true;
  assert.equal(p.draw(), false);
  p.video.seeking = false;
  p.video.lastUpdateTextureTime = null;
  p.fire("seeked");
  assert.ok(p.draw());
  assert.equal(p.draw(), false);
  p.video.paused = true;
  p.fire("pause");
  p.video.paused = false;
  p.fire("playing");
  assert.ok(p.draw());
  assert.equal(p.draw(), false);
  assert.ok(p.draw(200));
  p.video.isLoaded = false;
  p.present();
  assert.equal(p.draw(), false);
  p.video.isLoaded = true;
  assert.ok(p.draw());
  p.fire("emptied");
  assert.ok(p.draw());
  assert.ok(p.draw());
});

test("opening, Folio, loading art and players without video callbacks retain native behavior", () => {
  for (const p of [player("film/opening.mp4"), player("film/song.mp4"),
    player("menu/print-day.mp4"), player(url, false)]) {
    assert.equal(p.video.preload, "auto");
    assert.ok(p.draw() && p.draw() && p.draw());
    assert.equal(Object.getOwnPropertyDescriptor(p.video, "isLoaded").get, undefined);
  }
});
