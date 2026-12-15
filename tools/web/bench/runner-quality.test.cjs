'use strict';
const assert = require('node:assert/strict');
const test = require('node:test');
const {cacheGate, settleAndClose} = require('./runner-quality.cjs');
const observed = (build, entries, available = true) => ({before:{build,cache:{available,entries}}});

test('an observed empty build cache is required for cold and seed', () => {
  assert.deepEqual(cacheGate('cold', observed('new', {})), []);
  assert.deepEqual(cacheGate('seed', observed('new', {'ochrebound-build-old':[]})), []);
  assert.match(cacheGate('cold', observed('new', {'ochrebound-build-old':['x']}))[0], /pre-existing/);
  assert.match(cacheGate('seed', observed('new', undefined, false))[0], /unavailable/);
});

test('warm requires a current-build cache from the same cold build', () => {
  assert.deepEqual(cacheGate('warm', observed('new', {'ochrebound-build-new':['x']}), 'new'), []);
  assert.match(cacheGate('warm', observed('new', {'ochrebound-build-old':['x']}), 'new')[0], /not observed/);
  assert.match(cacheGate('warm', observed('new', {'ochrebound-build-new':['x']}), 'old')[0], /changed/);
  assert.deepEqual(cacheGate('aged', observed('new', {}), 'old'), []);
});

test('crash and invalid attempts bypass settle and preserve the original error', async () => {
  let waits = 0, closes = 0;
  const page = {isClosed:() => false, waitForTimeout:async () => { waits++; throw Error('secondary'); },
    close:async () => { closes++; throw Error('close failed'); }};
  await settleAndClose(page, false, true);
  await settleAndClose(page, false, false);
  await settleAndClose({...page,isClosed:() => true}, false, true);
  assert.equal(waits, 0);
  assert.equal(closes, 2);
});

test('valid visits still settle before closing the browser page', async () => {
  const calls = [];
  await settleAndClose({isClosed:() => false, waitForTimeout:async ms => calls.push(ms),
    close:async () => calls.push('close')}, true, false);
  assert.deepEqual(calls, [10000,'close']);
});

test('a page lost after a valid cold sample does not advance to warm', async () => {
  await assert.rejects(settleAndClose({isClosed:() => true}, true, true), /before settling/);
});
