// Offline two-colour print. Feed RGB24 to ffmpeg, never to the player.
// At repository root, repeat with tone=night. Requires Node and ffmpeg with libx264.
// tone=day
// node tools/web/print-plate.mjs "$tone" | ffmpeg -nostdin -v error -f rawvideo -pix_fmt rgb24 \
//   -s 1280x720 -framerate 24 -i - -an -map_metadata -1 -threads 3 -pix_fmt yuv420p -c:v libx264 \
//   -profile:v high -crf 24 -g 144 -sc_threshold 0 -preset slow -movflags +faststart \
//   -flags +bitexact -fflags +bitexact "tools/web/menu/print-$tone.mp4"
import { spawnSync } from "node:child_process";
import { writeSync } from "node:fs";
import { strict as assert } from "node:assert";
const w = 1280,
  h = 720,
  count = w * h,
  fps = 24,
  seconds = 5;
const night = process.argv[2] === "night";
assert(night || process.argv[2] === "day");
function plate(name) {
  const result = spawnSync(
    "ffmpeg",
    [
      "-nostdin",
      "-loglevel",
      "error",
      "-i",
      "tools/web/menu/" + name + ".webp",
      "-vf",
      "scale=1280:720:flags=lanczos",
      "-threads",
      "1",
      "-pix_fmt",
      "rgb24",
      "-f",
      "rawvideo",
      "-",
    ],
    { maxBuffer: count * 4 },
  );
  assert.equal(result.status, 0, result.stderr.toString());
  assert.equal(result.stdout.length, 3 * count);
  return result.stdout;
}
const drawing = plate("folio"),
  wash = plate("folio_colour");
const slice = () => new Float32Array(count);
const arrival = slice(),
  edge = slice(),
  key = slice(),
  lit = slice();
const frame = Buffer.alloc(count * 3);
const bound = (n) => Math.max(0, Math.min(1, n));
const smooth = (x) => ((x = bound(x)), x * x * (3 - 2 * x));
const mix = (a, b, x) => a + (b - a) * x;
function hash(x, y) {
  let v = Math.imul(x, 2747636419) ^ Math.imul(y, 2654435769);
  v = Math.imul(v ^ (v >>> 16), 0x7feb352d);
  v = Math.imul(v ^ (v >>> 15), 0x846ca68b);
  return ((v ^ (v >>> 16)) >>> 0) / 4294967296;
}
function fibre(x, y) {
  const i = Math.floor(x),
    j = Math.floor(y),
    a = smooth(x - i),
    b = smooth(y - j);
  return mix(mix(hash(i, j), hash(i + 1, j), a), mix(hash(i, j + 1), hash(i + 1, j + 1), a), b) - 0.5;
}
// Times of contact in seconds. Wet leading edges travel with the pitch of the
// roofs, fill the viaduct arch by arch, climb the terraces and reach the ridge.
function lay() {
  for (let j = 0; j < h; j++)
    for (let i = 0; i < w; i++) {
      const p = j * w + i,
        k = p * 3,
        x = i / w,
        y = j / h;
      const r = drawing[k],
        g = drawing[k + 1],
        b = drawing[k + 2];
      const Y = (r * 0.26 + g * 0.65 + b * 0.09) / 255;
      const c = wash[k],
        m = wash[k + 1],
        a = wash[k + 2];
      const value = (c * 0.26 + m * 0.65 + a * 0.09) / 255;
      const tooth =
        fibre(i * 0.44, j * 0.8) * 0.14 +
        fibre(i * 0.13, j * 0.12) * 0.27 +
        fibre(i * 0.043, j * 0.032) * 0.39 +
        fibre(i * 0.008, j * 0.012) * 0.45;
      const bleed = tooth * 0.38 + (Y - 0.74) * 0.17;
      const xRoof = x - 0.762 + 0.08 * (y - 0.83),
        yRoof = y - 0.83 + 0.32 * xRoof;
      const roof = 0.12 + 2.6 * Math.hypot(1.06 * xRoof, yRoof) + 0.28 * smooth((0.68 - y) * 12);
      const tower = 0.66 + 3.45 * Math.hypot(x - 0.93, 0.77 * (y - 0.59));
      const along = (0.813 - x) * 12.16;
      const archY = y - 0.566 - 0.083 * (1 - Math.sqrt(Math.max(0, 1 - ((along % 1) * 2 - 1) ** 2)));
      const bridge = 1.02 + Math.max(-0.5, along) * 0.144 + Math.abs(archY) * 4.8;
      const terraces = 1.84 + Math.hypot((x - 0.67) * 1.5, (y - 0.478 + 0.34 * (x - 0.67)) * 2.6);
      const mountain = 2.68 + 1.17 * Math.hypot((x - 0.465) * 2.12, (y - 0.319 + 0.41 * (x - 0.465)) * 1.74);
      const sky = 3.17 + 1.25 * x - 0.93 * y;
      const lower = mix(Math.min(roof, tower), bridge, smooth((0.76 - y) * 7.9) * smooth((0.88 - x) * 9));
      let t = mix(lower, terraces, smooth((0.6 - y) * 11));
      t = mix(t, mountain, smooth((0.569 - y - 0.237 * x + tooth * 0.12) * 16));
      t = mix(t, sky, smooth((0.427 - y - 0.375 * x + tooth * 0.12) * 15));
      arrival[p] = Math.max(0.05, Math.min(4.23, t + bleed));
      edge[p] = 0.08 + 0.19 * bound(Y * Y + tooth * 0.35);
      key[p] = smooth((x - 0.2) * 3.7);
      lit[p] = 0.92 + 0.075 * fibre(x * 6, y * 9);
      if (night) {
        // The second impression is cool lithographic ink. The shutters keep the
        // reflected lamplight from their warm glazed tiles.
        const line = bound((0.91 - Y) * 1.25);
        const stone = bound(value * value * 0.93);
        const lamp = smooth((c - a - 60) / 58) * smooth((y - 0.28) * 6);
        drawing[k] = 13 + line * 104;
        drawing[k + 1] = 21 + line * 114;
        drawing[k + 2] = 38 + line * 128;
        const mist = smooth((0.6 - y) * 2.6) * smooth((x - 0.29) * 5);
        const edgeLight = 12 * smooth((y - 0.15) * 6);
        wash[k] = 12 + 63 * stone + 27 * lamp + 12 * mist;
        wash[k + 1] = 18 + 81 * stone + 12 * lamp + 17 * mist;
        wash[k + 2] = 28 + 104 * stone - 6 * lamp + 24 * mist + edgeLight;
      }
    }
}
function writeFrame(s) {
  const paper = night ? [16, 21, 34] : [243, 233, 216];
  for (let p = 0, i = 0; p < count; p++, i += 3) {
    const delta = (s - arrival[p]) / edge[p];
    const ink = smooth(0.46 + delta * 0.74);
    // A dark pigment rim follows the moisture. A lighter edge precedes it by
    // roughly one fibre's width; shape and luminance are kept on the plate.
    let rim = Math.max(0, 1 - Math.abs(delta - 0.02) * 3.1);
    const damp = ink * (1 - ink);
    const wet = rim * rim * (night ? -14 : 18) + damp * (night ? -8 : 12);
    const amount = key[p] * (night ? 0.94 : 0.97);
    for (let c = 0; c < 3; c++) {
      const val = mix(drawing[i + c], wash[i + c], ink) - wet * lit[p] * (1 - 0.19 * c);
      frame[i + c] = Math.max(0, Math.min(255, mix(paper[c], val, amount) + 0.5));
    }
  }
  lamps(s);
  swifts(s);
  let n = 0;
  while (n < frame.length) n += writeSync(1, frame, n, frame.length - n);
}
// Locations are the clear openings in the original 1280 x 720 plate.
// Lamplight stays inside the reveals. Keep the lattice and window mullions dark.
const windows = [
  [1181, 547, 7, 40, 1.05],
  [823, 648, 6, 12, 1.37],
  [712, 619, 5, 11, 1.59],
  [924, 498, 2.6, 12, 1.64],
  [914, 498, 2.6, 12, 1.78],
  [836, 517, 2, 7, 1.84],
  [653, 535, 2, 6, 1.95],
  [643, 535, 2, 6, 2.03],
  [514, 606, 2, 5, 2.14],
  [504, 606, 2, 6, 2.2],
  [755, 503, 1.4, 6, 2.23],
  [1034, 458, 4, 17, 2.42],
  [992, 414, 1.7, 5, 2.59],
  [1004, 414, 1.7, 5, 2.67],
  [1016, 414, 1.7, 5, 2.72],
  [643, 363, 1.3, 3, 2.8],
  [707, 344, 1.2, 3, 2.86],
  [829, 362, 7, 12, 3.02],
  [866, 291, 1.4, 3, 3.14],
  [882, 306, 1.2, 2, 3.21],
  [924, 300, 1.6, 3, 3.24],
  [959, 288, 3.2, 16, 3.42],
  [976, 287, 2, 12, 3.54],
];
function lamps(s) {
  if (!night) return;
  for (const [x, y, r, height, t] of windows) {
    const amount = smooth((s - t) * 3.4) * (0.985 + 0.015 * Math.sin(6 * s + 117 * x));
    if (!amount) continue;
    const fall = 6 + 5 * r,
      reach = Math.ceil(fall * 1.5);
    for (let j = y - reach; j <= y + height + reach; j++)
      for (let i = x - reach; i <= x + reach; i++) {
        const k = (j * w + i) * 3;
        const a = (i - x) / r;
        // The intrados is a pointed arch on the nearer workshop.
        const cap = y + (x === 1181 ? 1.8 : 1) * r * (1 - Math.sqrt(Math.max(0, 1 - a * a)));
        const inside =
          bound(r + 0.25 - Math.abs(x - i)) * bound(j - cap + 0.52) * bound(height + y - j + 0.55);
        const lattice = x === 1181 || x === 712;
        const u = (i + j) * 0.77,
          v = (i - j) * 0.77;
        const bars = lattice
          ? 0.25 + 0.75 * smooth(1.9 * Math.min(Math.abs(Math.sin(u)), Math.abs(Math.sin(v))))
          : 1;
        const transmission = inside * bars * (0.71 + 0.28 * hash(i, j));
        const d = ((x - i) ** 2 + (y + height * 0.44 - j) ** 2) / (fall * fall);
        const light = 0.24 * Math.exp(-d * 4) + 0.22 * Math.exp(-d * 21);
        for (let ch = 0; ch < 3; ch++) {
          const value = frame[k + ch];
          const warm = ch === 0 ? 255 : ch === 1 ? 176 : 76;
          frame[k + ch] = Math.min(
            255,
            value + amount * ((warm - value) * transmission + light * (ch === 2 ? 20 : warm)) + 0.5,
          );
        }
      }
  }
}
// Two forked tails. Bend only at the wing joints and bank into the upper air.
function wing(x, y, r, slope, cycle, tilt, fade) {
  const a = Math.atan(slope) + tilt,
    b = Math.cos(a),
    c = Math.sin(a);
  const wing = Math.cos(cycle) * 0.44 + 0.51;
  const bank = 0.82 + 0.13 * Math.sin(cycle - 0.98);
  const points = [
    [0.46, 0],
    [0.19, -0.1],
    [-0.03, -0.5 * wing],
    [-0.64 - 0.2 * wing, -0.98 * wing],
    [-0.28, -0.32 * wing],
    [-0.19, -0.1],
    [-0.65, -0.15],
    [-0.37, 0],
    [-0.68, 0.16],
    [-0.13, 0.078],
    [-0.44, 0.73 * bank],
    [-0.1, 0.44 * bank],
    [0.16, 0.1],
    [0.33, 0.06],
  ].map(([i, j]) => [x + r * (b * i - c * j), y + r * (c * i + b * j)]);
  const tint = night ? [184, 193, 210] : [75, 51, 37];
  // Twice-sampled scan conversion gives a fine edge even at seven pixels wide.
  const last = Math.min(w, Math.ceil(x + r * 2));
  for (let j = Math.max(0, Math.floor(y - r * 2)); j < Math.min(h, y + r * 2); j++) {
    const rows = [];
    for (const v of [0.25, 0.75]) {
      let line = j + v,
        inter = [];
      for (let i = 0; i < points.length; i++) {
        const [x0, y0] = points[i],
          [x1, y1] = points[(i + 1) % points.length];
        if (y0 > line !== y1 > line) inter.push(x0 + ((line - y0) * (x1 - x0)) / (y1 - y0));
      }
      inter.sort((a, b) => a - b);
      rows.push(inter);
    }
    for (let i = Math.max(0, Math.floor(x - r * 2)); i < last; i++) {
      let alpha = 0;
      for (const row of rows)
        for (let k = 0; k < row.length; k += 2)
          alpha += 0.5 * Math.max(0, Math.min(i + 1, row[k + 1]) - Math.max(i, row[k]));
      const off = (j * w + i) * 3;
      for (let k = 0; k < 3; k++) frame[off + k] = mix(frame[off + k], tint[k], Math.min(1, alpha) * fade);
    }
  }
}
function swifts(s) {
  for (let pair = 0; pair < 2; pair++) {
    const t = (s - 1.12 - 0.2 * pair) / 3.19;
    if (t < 0 || t > 1) continue;
    const position = (u) => [
      w * (0.423 + 0.653 * u - 0.017 * pair),
      h * (0.622 - 0.416 * u - 0.159 * Math.sin(3.55 * u) + 0.038 * Math.sin(8.1 * u + pair * 0.88)),
    ];
    const [x, y] = position(t),
      [nx, ny] = position(t + 0.002);
    const size = (7 + 10 * Math.sin(Math.PI * t)) * (1 - 0.23 * pair);
    wing(
      x,
      y,
      size,
      (ny - y) / (nx - x),
      Math.min(t, 0.29) * 47 + Math.max(0, t - 0.66) * 57 + 0.7 * pair,
      0.44 * Math.sin(t * 7 + pair * 0.44),
      smooth(t * 7) * (0.91 - 0.18 * pair),
    );
  }
}
lay();
for (let i = 0; i < fps * seconds; i++) writeFrame(i / fps);
