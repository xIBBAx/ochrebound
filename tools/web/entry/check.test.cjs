const assert = require("node:assert/strict");
const test = require("node:test");
const { check, checkHeap, checkReturn } = require("./check.cjs");

function clean() {
  const stamps = Array.from({length: 150}, (_, i) => [984 + i * 16]);
  return {
    viewport: [1440, 900], start: 1000, click: 1002, playable: 2505, focus: "cv",
    raf: stamps, draws: structuredClone(stamps), base: [1440, 810], end: [1440, 810],
    centers: stamps.map(([t]) => [t, 720, 450]),
    phase: Array.from({length: 95}, (_, i) => [16 * i, 1.5 * i / 94, -.158 * (1 - i / 94), 0]),
    faults: [], changes: [], shifts: [], stalls: [], setup: [],
    returned: {focus:"wander", selected:["wander"], title:true, active:true, context:true}
  };
}

test("native entry requires full-size, four-sample rendering without new shadow targets", () => {
  const t = clean();
  t.viewport = [3840, 2160];
  t.centers = t.raf.map(([at]) => [at, 1920, 1080]);
  t.base = t.end = [3840, 2160, 3840, 2160];
  t.msaa = [[4,3840,2160]];
  assert.deepEqual(check(t, true).failures, []);
  for (const msaa of [[], [[2,3840,2160]], [[4,1920,1080]]])
    assert.ok(check({...t,msaa}, true).failures.includes("native quality"));
  const reduced = [1920,1080,3840,2160];
  assert.ok(check({...t,base:reduced,end:reduced}, true).failures.includes("native quality"));
  t.setup.push([t.playable - 15, "texStorage2D"]);
  assert.ok(check(t, true).failures.includes("setup"));
});

test("handoff covers the input boundary through the first playable frames", () => {
  const report = check(clean());
  assert.deepEqual(report.failures, []);
  assert.equal(report.draws.max, 16);
  assert.equal(report.ms, 1505);
});

for (const [label, seed] of [
  ["draws", t => t.draws.splice(25, 5)],
  ["raf", t => t.raf.splice(1, 3)],
  ["camera", t => { t.phase[62][2] = t.phase[61][2] - 1 / 1440; }],
  ["clock", t => { t.phase[32][1] += .04; }],
  ["center", t => { t.centers[87][2] += 1; }],
  ["resize", t => t.changes.push([1150, "width"])],
  ["setup", t => t.setup.push([1010, "createTexture"])],
  ["setup", t => t.setup.push([2480, "compileShader"])],
  ["stalls", t => t.stalls.push([999, 80])],
  ["shifts", t => t.shifts.push([1100, .003])],
  ["focus", t => { t.focus = "wander"; }],
  ["activation", t => { t.click = null; }],
  ["draws", t => t.draws.splice(60)],
  ["raf", t => { t.raf = []; }],
  ["faults", t => t.faults.push("context lost")],
  ["clock", t => { t.phase = []; }],
  ["clock", t => { t.phase[53][1] = NaN; }]
]) {
  test("reject " + label + " / " + String(seed), () => {
    const t = clean();
    seed(t);
    assert.ok(check(t).failures.includes(label));
  });
}

test("return requires exactly the restored choice even under a stationary pointer", () => {
  const r = clean().returned;
  assert.deepEqual(checkReturn(r, "wander"), []);
  assert.deepEqual(checkReturn({...r, selected:["wander","sound"]}, "wander"), ["selection"]);
  assert.deepEqual(checkReturn({...r, focus:"opts"}, "wander"), ["focus"]);
  assert.deepEqual(checkReturn({...r, context:false}, "wander"), ["context"]);
});

test("a single transient byte fails even when the collection and total counters read zero", () => {
  const counters = {development_player:true, gc_valid:true, frames:120, gc_bytes_total:0,
                    gc_allocs_total:0, gc_collections:0, frames_with_gc:0};
  const frames = Array.from({length:120}, () => [16000, 0, 0, 100]);
  assert.deepEqual(checkHeap(counters, frames), []);
  assert.ok(checkHeap({...counters, gc_valid:false}, frames).length);
  assert.ok(checkHeap({...counters, gc_collections:1}, frames).length);
  assert.ok(checkHeap({...counters, gc_bytes_total:64}, frames).length);
  assert.ok(checkHeap(counters, frames.slice(1)).length);
  frames[89][1] = 1;
  assert.ok(checkHeap(counters, frames).length);
  frames[89][1] = 0;
  frames[27][2] = 1;
  assert.ok(checkHeap(counters, frames).length);
  assert.ok(checkHeap(undefined, []).length);
});
