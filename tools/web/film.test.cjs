// Node tests for the typed arrival-stinger policy (film.js): fresh visits, 14-day cooldown, QA override, storage faults.
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, 'film.js'), 'utf8');
function load(initial = {}, globals = {}) {
  const data = new Map(Object.entries(initial));
  const storage = {
    getItem: (key) => (data.has(key) ? data.get(key) : null),
    setItem: (key, value) => { data.set(key, String(value)); },
  };
  const window = {};
  vm.runInNewContext(source, { window, localStorage: storage, Date, JSON, Number, Math, Object, console, ...globals }, { filename: 'film.js' });
  return { intro: window.OchreIntro, storage, data };
}

test('Ishia ignores short waits, stays visible for the minimum and clears immediately at a handoff', () => {
  let now = 0, next = 0;
  const timers = new Map(), states = [];
  const {intro} = load({}, {
    performance: {now: () => now},
    setTimeout: (fn, delay) => { timers.set(++next, [now + delay, fn]); return next; },
    clearTimeout: id => timers.delete(id),
  });
  const advance = target => {
    now = target;
    for (const [id, [at, fn]] of timers) if (at <= now) { timers.delete(id); fn(); }
  };
  const wait = intro.waitIndicator((on, immediate) => states.push([now, on, immediate]));
  wait(true); advance(399); wait(false); advance(400);
  assert.deepEqual(states, []);
  wait(true); advance(800); wait(false); advance(1074);
  assert.deepEqual(states, [[800, true, false]]);
  advance(1075);
  wait(true); advance(1475); wait(true, true);
  assert.deepEqual(states, [[800, true, false], [1075, false, false], [1475, true, false], [1475, false, true]]);
});

test('video reports buffering and seeking but releases the indicator on an intentional pause and dismissal', () => {
  const {intro} = load({}, {AbortController, HTMLMediaElement: {HAVE_FUTURE_DATA: 3}});
  const video = Object.assign(new EventTarget(), {paused: false, seeking: false, readyState: 4});
  const states = [];
  const stop = intro.watchLoading(video, (show, immediate = false) => states.push([show, immediate]));
  const event = name => video.dispatchEvent(new Event(name));
  event('playing');
  event('stalled');                    // data is still ahead of the playhead
  video.readyState = 2; event('stalled');
  video.paused = true; event('pause'); event('waiting');
  video.seeking = true; event('seeking'); event('seeked');
  assert.deepEqual(states, [[true, false], [false, false], [true, false], [false, true]]);
  video.paused = false; event('play');
  stop(); event('loadstart');
  assert.deepEqual(states, [[true, false], [false, false], [true, false], [false, true], [true, false], [false, false]]);
});

test('fresh, calm, unavailable and forced arrivals', () => {
  const { intro } = load();
  assert.equal(intro.KEY, 'ochrebound_teaser_last_seen_v1');
  assert.equal(intro.COOLDOWN_MS, 14 * 24 * 60 * 60 * 1000);
  assert.equal(intro.shouldPlayArrival({ available: true, now: 1000 }), true);
  assert.equal(intro.shouldPlayArrival({ available: false, now: 1000 }), false);
  assert.equal(intro.shouldPlayArrival({ available: true, calm: true, now: 1000 }), false);
  assert.equal(intro.shouldPlayArrival({ available: true, calm: true, force: true, now: 1000 }), true);
});

test('a completed view writes a typed epoch record and suppresses repeat visits', () => {
  const { intro, storage, data } = load();
  const now = 1_800_000_000_000;
  const record = JSON.parse(JSON.stringify(intro.markSeen(now, storage)));
  assert.deepEqual(record, { version: 1, lastSeenAt: now });
  assert.deepEqual(JSON.parse(data.get(intro.KEY)), record);
  assert.equal(intro.shouldPlayArrival({ available: true, storage, now: now + 1 }), false);
  assert.equal(intro.shouldPlayArrival({ available: true, storage, now: now + intro.COOLDOWN_MS - 1 }), false);
  assert.equal(intro.shouldPlayArrival({ available: true, storage, now: now + intro.COOLDOWN_MS }), true);
  assert.equal(intro.remainingMs(now + 3600_000, storage), intro.COOLDOWN_MS - 3600_000);
  assert.equal(intro.remainingMs(now + intro.COOLDOWN_MS + 1, storage), 0);
});

test('the QA override plays within cooldown without wiping the stored record', () => {
  const { intro, storage, data } = load();
  const now = 1_800_000_000_000;
  intro.markSeen(now, storage);
  const before = data.get(intro.KEY);
  assert.equal(intro.shouldPlayArrival({ available: true, storage, now: now + 5000 }), false);
  assert.equal(intro.shouldPlayArrival({ available: true, storage, now: now + 5000, force: true }), true);
  assert.equal(data.get(intro.KEY), before);
});

test('a numeric epoch timestamp, a corrupt record and an unavailable store are handled safely', () => {
  const now = 1_800_000_000_000;
  const numeric = load({ ochrebound_teaser_last_seen_v1: String(now - 15 * 24 * 3600 * 1000) });
  assert.equal(numeric.intro.shouldPlayArrival({ available: true, storage: numeric.storage, now }), true);
  const corrupt = load({ ochrebound_teaser_last_seen_v1: '{not json' });
  assert.equal(corrupt.intro.read(corrupt.storage), null);
  assert.equal(corrupt.intro.shouldPlayArrival({ available: true, storage: corrupt.storage, now }), true);
  const throwing = { getItem() { throw new Error('denied'); }, setItem() { throw new Error('denied'); } };
  assert.equal(load().intro.read(throwing), null);
  assert.doesNotThrow(() => load().intro.markSeen(now, throwing));
  assert.equal(load().intro.shouldPlayArrival({ available: true, storage: throwing, now }), true);
});

test('rampClip smoothly fades volume in without clicks and yields to softenClip', () => {
  let now = 0, nextId = 0;
  const rafs = new Map();
  const { intro } = load({}, {
    performance: { now: () => now },
    requestAnimationFrame: (fn) => { const id = ++nextId; rafs.set(id, fn); return id; },
    cancelAnimationFrame: (id) => { rafs.delete(id); },
  });
  const stepTo = (t) => {
    now = t;
    const pending = [...rafs.entries()];
    rafs.clear();
    for (const [, fn] of pending) fn(now);
  };
  const video = { isConnected: true, muted: false, paused: false, ended: false, volume: 0 };
  intro.rampClip(video, 0.8, 120, 0.0001);
  assert.equal(video.volume, 0.0001);
  stepTo(60);
  assert.ok(video.volume > 0.4 && video.volume < 0.8, `midpoint volume=${video.volume}`);
  stepTo(120);
  assert.equal(video.volume, 0.8);
  assert.equal(rafs.size, 0);

  intro.rampClip(video, 1.0, 200, 0.1);
  intro.softenClip(video, 100);
  stepTo(now + 50);
  assert.ok(video.volume < 0.1, `softenClip must cancel rampClip cleanly (vol=${video.volume})`);
});
