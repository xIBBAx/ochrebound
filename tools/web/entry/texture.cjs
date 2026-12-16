"use strict";

// Full-quality WebGL build, in pixels. The ten street sprite textures use
// one level. The other single-level images belong to the menus and effects.
// Review changes against the plates, not a newly generated golden file.
const street = [
  [192,768], [224,356], [300,300], [384,284], [516,436],
  [716,600], [1420,232], [1536,1024], [3336,696], [3396,1152]
];
const format = 0x8e8d;
const plan = [
  ...[...street,[512,512],[2048,1024],[2048,1024]].map(([w,h]) => [1,format,w,h]),
  ...[
    [11,512,1024,1], [11,1024,128,1], [11,1024,256,1], [12,2048,1024,2],
    [12,2048,2048,1], [13,4096,1024,2], [13,4096,2048,9], [14,8192,2048,2]
  ].flatMap(([n,w,h,count]) => Array.from({length:count}, () => [n,format,w,h]))
];
const bytes = (w,h) => 16 * Math.ceil(w/4) * Math.ceil(h/4);
const signature = rows => rows.map(r => JSON.stringify(r)).sort().join("\n");

function levels(rows) {
  return rows.flatMap(([n,f,w,h]) => Array.from({length:n}, (_,i) =>
    [i,0,0,Math.max(1,w>>i),Math.max(1,h>>i),f]));
}

function inspect(bc7, returns, visits) {
  const failures = [];
  const total = {failures};
  if (!Array.isArray(bc7?.storage) || !Array.isArray(bc7?.uploads)) {
    failures.push("missing BC7 counters");
    return total;
  }
  const {storage,uploads,deleted} = bc7;
  if (signature(storage) !== signature(plan)) failures.push("BC7 layout");
  if (signature(uploads) !== signature(levels(plan))) failures.push("BC7 transfers");
  if (deleted !== 0) failures.push("BC7 deallocation");
  total.transferred = uploads.reduce((sum,[,,,w,h]) => sum + bytes(w,h),0);
  total.street = storage.filter(([n,,w,h]) =>
    n === 1 && street.some(([x,y]) => x === w && y === h))
    .reduce((sum,[,,w,h]) => sum + bytes(w,h),0);
  total.levels = uploads.length;
  total.images = storage.length;
  if (total.street !== 9217184 || total.street > 19700000) failures.push("street bytes");
  if (!visits || returns.length !== visits) failures.push("missing return");
  const base = [storage.length,uploads.length,deleted];
  const counts = returns.map(r => r.textures);
  if (returns.some(r => !Number.isInteger(r.textures) || r.textures < storage.length ||
      !Array.isArray(r.bc7) || r.bc7.length !== 3 || base.some((n,i) => n !== r.bc7[i])))
    failures.push("return residency");
  // Temporary render targets may cycle. Compare the low and high watermarks
  // after the pool has warmed, checking all 100 visits for BC7 churn above.
  if (counts.length === 100) {
    const warm = counts.slice(10,30), late = counts.slice(-20);
    total.warm = [Math.min(...warm),Math.max(...warm)];
    total.late = [Math.min(...late),Math.max(...late)];
    if (total.late.some((n,i) => n > total.warm[i])) failures.push("texture growth");
  }
  return total;
}

module.exports = {inspect, levels, plan};
