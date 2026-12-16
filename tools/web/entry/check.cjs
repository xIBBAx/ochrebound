"use strict";

const windowMs = 1800;
const ms = n => Math.round(n * 1000) / 1000;

function pacing(rows, start) {
  const values = [];
  const end = start + windowMs;
  for (let i = 1; i < rows.length; i++) {
    const a = rows[i-1][0], b = rows[i][0];
    // Include the last pre-input frame so a slow first draw cannot disappear.
    if (b >= start && a < end) values.push(ms(b - a));
  }
  values.sort((a,b) => a - b);
  return {
    covered: rows[0]?.[0] <= start && rows.at(-1)?.[0] >= end &&
      values.every(v => v > 0 && Number.isFinite(v)),
    frames: values.length,
    p99: values[Math.ceil(values.length * .99) - 1] ?? null,
    max: values.at(-1) ?? null,
    over24: values.filter(v => v > 24).length
  };
}

function checkHeap(counters, frames) {
  if (!counters?.development_player || !counters.gc_valid || !frames?.length)
    return ["no development counters"];
  const failures = [];
  if (counters.frames !== frames.length ||
      frames.some(([dt]) => !Number.isFinite(dt) || dt <= 0) ||
      frames.reduce((us, row) => us + row[0], 0) < windowMs * 1000)
    failures.push("incomplete counter window");
  const keys = ["gc_collections","gc_bytes_total","gc_allocs_total","frames_with_gc"];
  if (keys.some(key => counters[key] !== 0) || frames.some(([,bytes,count]) => bytes !== 0 || count !== 0))
    failures.push("managed allocation or collection");
  return failures;
}

function checkReturn(state, target) {
  const failures = [];
  if (!state?.context) failures.push("context");
  if (!state?.active || !state?.title) failures.push("title inactive");
  if (state?.focus !== target) failures.push("focus");
  if (state?.selected?.length !== 1 || state.selected[0] !== target) failures.push("selection");
  return failures;
}

function check(t, native = false) {
  const {start, phase, viewport} = t;
  const end = start + windowMs;
  const result = {ms:ms(t.playable - start), failures:[]};
  const fail = reason => result.failures.push(reason);
  if (native && (viewport[0] !== 3840 || viewport[1] !== 2160 ||
      t.base?.[0] !== 3840 || t.base?.[1] !== 2160 ||
      !t.msaa?.some(([n,w,h]) => n === 4 && w === 3840 && h === 2160)))
    fail("native quality");
  if (!Number.isFinite(start) || !(t.click >= start && t.click < t.playable) ||
      !(result.ms >= 1480 && result.ms <= 1600)) fail("activation");
  for (const field of ["draws","raf"]) {
    const p = result[field] = pacing(t[field], start);
    if (!p.covered || p.frames < 75 || p.p99 > 18.5 || p.over24) fail(field);
  }
  if (t.focus !== "cv") fail("focus");
  if (t.faults.length) fail("faults");
  if (t.shifts.some(([,score]) => score > 0)) fail("shifts");
  if (t.stalls.some(([at,duration]) => at < end && at + duration > start)) fail("stalls");
  if (t.setup.some(([at]) => at >= start && at <= end)) fail("setup");
  if (!t.base?.length || t.base.some((size,i) => !(size > 0) || size !== t.end[i]) ||
      t.changes.some(([at]) => at >= start && at <= end)) fail("resize");
  const centers = t.centers.filter(([at]) => at >= start && at <= end);
  if (!centers.length || centers.some(([,x,y]) =>
    !(Math.abs(x - viewport[0] / 2) < .5 && Math.abs(y - viewport[1] / 2) < .5))) fail("center");
  const tail = phase.at(-1);
  let valid = phase.length > 1 && tail[1] === 1.5 && tail[2] === 0 && tail[3] === 0;
  let reverse = 0, maxStep = 0;
  for (let i = 0; i < phase.length; i++) {
    const step = phase[i][1] - (i ? phase[i-1][1] : 0);
    maxStep = Math.max(maxStep, step);
    if (!phase[i].every(Number.isFinite) || step < 0 || step > 1/30 + 1e-6) valid = false;
    if (i) reverse = Math.max(reverse, (phase[i-1][2] - phase[i][2]) * viewport[0]);
  }
  result.reversePx = ms(reverse);
  result.maxStepMs = ms(maxStep * 1000);
  if (!valid) fail("clock");
  if (result.reversePx >= 1) fail("camera");
  return result;
}
module.exports = {check, checkHeap, checkReturn};
