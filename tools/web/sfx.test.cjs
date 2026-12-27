const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const tick = () => new Promise(resolve => setImmediate(resolve));
const sfx = fs.readFileSync(path.join(__dirname, 'sfx.js'), 'utf8');

function fixture() {
  const pending = [];
  const notices = new Map();
  const ramped = [];
  const nodes = [];
  const starts = [];
  const stops = [];
  const events = {
    hidden: false,
    addEventListener(name, fn) { notices.set(name, fn); },
    removeEventListener(name) { notices.delete(name); },
  };
  function parameter() {
    return {
      value: 1,
      cancelAndHoldAtTime() {},
      linearRampToValueAtTime(value, time) { this.value = value; ramped.push({param: this, value, time}); },
    };
  }
  function node(type) {
    const n = {type, wires: [], connect(to) { this.wires.push(to); }, disconnect() {},
      start() { starts.push(this); }, stop() { stops.push(this); },
      gain: parameter(), delayTime: parameter(), pan: parameter(), frequency: parameter(), Q: parameter(),
      playbackRate: parameter()};
    nodes.push(n);
    return n;
  }
  const ctx = {
    currentTime: 1, state: 'running', createGain: () => node('gain'),
    createChannelMerger: () => node('merger'), createStereoPanner: () => node('pan'),
    createBiquadFilter: () => node('filter'), createDelay: () => node('delay'),
    createBufferSource: () => node('source'), decodeAudioData: async file => ({length: 7200, numberOfChannels: 1, file}),
  };
  const environment = {window: {}, document: events, AbortController, setTimeout: fn => fn(),
    fetch: file => new Promise(resolve => {
      pending.push(() => resolve({ok: true, arrayBuffer: async () => file}));
    })};
  vm.runInNewContext(sfx, environment);
  const output = node('output');
  const graph = environment.window.ochreCreateSoundscape(ctx, output, '/foley/');
  const play = (id, file, loop = false) => graph.play(id, file, 0, 1, loop, .4, .2, 7000, .2);
  return {ctx, graph, play, pending, starts, stops, ramped, nodes, output,
    hidden(on) { events.hidden = on; notices.get('visibilitychange')?.(); }};
}

test('decode jobs stay bounded and a late file never replays a contact', async () => {
  const d = fixture();
  for (const id of ['foot-a', 'foot-b', 'foot-c', 'foot-d']) d.graph.warm(id, true);
  assert.equal(d.pending.length, 2);
  assert.equal(d.play(0, 'foot-a'), false);
  d.pending.shift()();
  await tick();
  assert.equal(d.pending.length, 2);
  assert.equal(d.graph.ready('foot-a'), true);
  assert.equal(d.starts.length, 0);
  assert.equal(d.play(0, 'foot-a'), true);
  assert.equal(d.starts.length, 1);
});

test('a hidden tab drops its contacts, holds loops and rejects new starts', async () => {
  const d = fixture();
  d.graph.warm('cue', true);
  d.pending.shift()();
  await tick();
  assert.equal(d.play(0, 'cue'), true);
  assert.equal(d.play(1, 'cue', true), true);
  d.hidden(true);
  assert.equal(d.stops.length, 1);
  assert.equal(d.stops[0], d.starts[0]);
  assert.equal(d.play(2, 'cue'), false);
  d.hidden(false);
  assert.equal(d.starts.length, 2);
  assert.equal(d.play(2, 'cue'), true);
});

test('the master fade applies to both direct and reflected output', () => {
  const d = fixture();
  const [master] = d.nodes.filter(n => n.wires.includes(d.output));
  assert.ok(master);
  d.graph.gains(.8, .85, 1.3, .6, .9);
  const dry = d.nodes.find(n => n.type === 'gain' && n.wires.includes(master));
  assert.ok(d.nodes.some(n=>n.type==='merger' && n.wires.includes(dry)));
  d.graph.gains(0, .85, 1.3, .6, .9);
  assert.ok(d.ramped.some(ramp => ramp.param === master.gain && ramp.value === 0 && ramp.time > 1));
  assert.ok(d.ramped.some(ramp => ramp.value === 1.3 && ramp.time > 1));
});
