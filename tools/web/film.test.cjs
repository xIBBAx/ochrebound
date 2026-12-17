// Node tests for the typed arrival-stinger policy (film.js): fresh visits, 14-day cooldown, QA override, storage faults.
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, 'film.js'), 'utf8');
function load(initial = {}) {
  const data = new Map(Object.entries(initial));
  const storage = {
    getItem: (key) => (data.has(key) ? data.get(key) : null),
    setItem: (key, value) => { data.set(key, String(value)); },
  };
  const window = {};
  vm.runInNewContext(source, { window, localStorage: storage, Date, JSON, Number, Math, Object, console }, { filename: 'film.js' });
  return { intro: window.OchreIntro, storage, data };
}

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
