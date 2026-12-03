// The page takes a stitch (2 Dec 2026). The owner asked for Ishia and Kai's thimbles ("the pixels of their body are
// deteriorating and then coming back") and for Anime.js v5 to be put to work on Ochrebound. The title page now moves the
// way the children do:
//   out: pressing WANDER, the Folio and its "Ibrahim Sultan presents OCHREBOUND" plate step down into their grain (the
//        full drawing, then blocks a quarter, a half and a whole cell wide) and the cells leave along the stitch, the
//        leading edge first, thinning as they go, while the teaser comes up underneath;
//   in:  the game's "Main menu" brings the Folio back over the paused street the same way: the cells arrive from behind,
//        settle as whole blocks and the drawing steps back up to its full resolution.
// It is the in-game stitch (Assets/Ochrebound/Resources/Shaders/OchreStitch.shader) ported to one WebGL2 draw of
// instanced cells. Anime.js runs the choreography: one timeline with labels (grain, stitch), the grain on a steps(3)
// ease, the cells' order from a grid stagger (from the middle of the leading edge, so the front is the arc a needle
// pulls through cloth), seeded jitter for a feathered front, and seeded randoms for each cell's scatter.
// Built by tools/web/stitch/build.sh into tools/web/menu/page_stitch.js (Anime.js tree-shaken in, MIT notice kept).
import { createTimeline, stagger, steps, createSeededRandom } from "animejs";

const VS = `#version 300 es
precision highp float;
layout(location = 0) in vec2 aCorner;   // the quad's corner (0/1, 0/1)
layout(location = 1) in vec4 aCell;     // the cell's centre (device px, y down), its order along the stitch (0 = first), seed
uniform vec2 uView;                     // the canvas (device px)
uniform float uCell;                    // a cell's side (device px)
uniform vec4 uS;                        // x: the stitch's clock 0..1, y: 0 out / 1 in, z: the grain 0..1, w: share of the way the cells travel
uniform vec2 uTravel;                   // the stitch (device px)
out vec2 vUv;
out vec2 vF;
out vec2 vCell;
out float vBlocks;
out float vA;
float blocksFor(float g) { return g >= 0.75 ? 1.0 : g >= 0.5 ? 2.0 : g >= 0.25 ? 4.0 : 0.0; }
void main() {
  vec2 c = aCell.xy;
  float k = aCell.z, seed = aCell.w;
  vec2 corner = c + (aCorner - 0.5) * uCell;
  float len = max(length(uTravel), 1e-4);
  vec2 dir = uTravel / len, perp = vec2(-dir.y, dir.x);
  float s2 = fract(seed * 7.31 + 0.17), s3 = fract(seed * 13.7 + 0.53);
  float spread = uView.y * 0.16;
  float P = uS.x, scale, a;
  vec2 off;
  float t = 0.55 * k + 0.12 * seed;                         // this cell's turn: the leading edge goes (and comes) first
  if (uS.y < 0.5) {
    float q = clamp((P - t) / 0.33, 0.0, 1.0);
    // the thread takes up: a cell loosens by a sliver of itself just before it lifts
    float loose = clamp((P - t + 0.07) / 0.07, 0.0, 1.0) * (1.0 - q) * 0.14 * uCell;
    off = uTravel * uS.w * q * q
        + perp * (s2 - 0.5) * spread * q
        + vec2(sin(P * 61.0 + seed * 40.0), cos(P * 53.0 + seed * 29.0)) * loose;
    scale = mix(1.0, 0.42, q);
    a = 1.0 - smoothstep(0.5, 1.0, q);
  } else {
    float q = clamp((P - t) / 0.33, 0.0, 1.0);
    float e = 1.0 - (1.0 - q) * (1.0 - q);                  // easing into its place
    off = -uTravel * (1.0 - uS.w) * (1.0 - e) + perp * (s3 - 0.5) * spread * (1.0 - e);
    scale = mix(0.42, 1.0, e);
    a = smoothstep(0.0, 0.35, q);
  }
  vec2 p = c + off + (corner - c) * scale;
  gl_Position = vec4(p.x / uView.x * 2.0 - 1.0, 1.0 - p.y / uView.y * 2.0, 0.0, 1.0);
  vUv = corner / uView;
  vF = aCorner;
  vCell = c / uView;
  vBlocks = blocksFor(uS.z);
  vA = a;
}`;

const FS = `#version 300 es
precision highp float;
uniform sampler2D uTex;
uniform vec2 uView;
uniform float uCell;
in vec2 vUv;
in vec2 vF;
in vec2 vCell;
in float vBlocks;
in float vA;
out vec4 o;
void main() {
  vec2 uv = vUv;
  float lod = 0.0;
  if (vBlocks > 0.5) {
    // the centre of this fragment's block, read from the mip level that averages a block (the grain, not a sampled speck)
    vec2 q = (floor(clamp(vF, 0.0, 1.0) * vBlocks - 1e-4) + 0.5) / vBlocks - 0.5;
    uv = vCell + q * (uCell / uView);
    lod = log2(uCell / vBlocks);
  }
  vec4 c = textureLod(uTex, uv, lod);
  o = c * vA;                                               // the page is opaque, so this is premultiplied
}`;

let gl = null, canvas = null, prog = null, vao = null, tex = null, texW = 0, texH = 0, inst = null, U = null, cached = null;

function shader(type, src) {
  const s = gl.createShader(type);
  gl.shaderSource(s, src); gl.compileShader(s);
  if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error("stitch shader: " + gl.getShaderInfoLog(s));
  return s;
}

// one canvas for the page's life, above everything, never taking a click
function setup() {
  if (gl) return true;
  canvas = document.createElement("canvas");
  canvas.id = "stitch";
  canvas.setAttribute("aria-hidden", "true");
  canvas.style.cssText = "position:fixed;inset:0;width:100vw;height:100vh;height:100dvh;z-index:6;pointer-events:none;display:none";
  document.body.appendChild(canvas);
  gl = canvas.getContext("webgl2", { alpha: true, premultipliedAlpha: true, antialias: false, depth: false, stencil: false, preserveDrawingBuffer: false });
  if (!gl) { canvas.remove(); canvas = null; return false; }
  prog = gl.createProgram();
  gl.attachShader(prog, shader(gl.VERTEX_SHADER, VS));
  gl.attachShader(prog, shader(gl.FRAGMENT_SHADER, FS));
  gl.linkProgram(prog);
  if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) throw new Error("stitch program: " + gl.getProgramInfoLog(prog));
  U = {};
  for (const n of ["uView", "uCell", "uS", "uTravel", "uTex"]) U[n] = gl.getUniformLocation(prog, n);
  vao = gl.createVertexArray();
  gl.bindVertexArray(vao);
  const quad = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, quad);
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), gl.STATIC_DRAW);
  gl.enableVertexAttribArray(0);
  gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
  inst = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, inst);
  gl.enableVertexAttribArray(1);
  gl.vertexAttribPointer(1, 4, gl.FLOAT, false, 0, 0);
  gl.vertexAttribDivisor(1, 1);
  gl.bindVertexArray(null);
  canvas.addEventListener("webglcontextlost", (e) => { e.preventDefault(); gl = null; cached = null; texW = texH = 0; });
  return true;
}

function prepare() {
  try { return setup(); } catch (e) { console.warn("Ochrebound: the page's stitch is off: " + e.message); gl = null; return false; }
}

// the page's size in device pixels and a cell's side, for this window and machine
function measure(opts) {
  const dpr = Math.min(window.devicePixelRatio || 1, opts.maxDpr || 2);
  const W = Math.max(1, Math.round(innerWidth * dpr)), H = Math.max(1, Math.round(innerHeight * dpr));
  return { dpr, W, H, cellCss: innerHeight / (opts.rows || 54) };
}

// a texture with room for every mip of the page, allocated once per window size and refilled in place
function ensureTexture(W, H) {
  if (tex && texW === W && texH === H) return;
  if (tex) gl.deleteTexture(tex);
  tex = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, tex);
  gl.texStorage2D(gl.TEXTURE_2D, Math.floor(Math.log2(Math.max(W, H))) + 1, gl.RGBA8, W, H);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  texW = W; texH = H;
}

// the cells for this size (laid out once: the stagger over five thousand cells is the slow part)
function cellsFor(m) {
  const key = m.W + "x" + m.H + "/" + m.cellCss.toFixed(3) + "/" + m.dpr;
  if (cached && cached.key === key) return cached;
  const L = layout(m.W, m.H, m.cellCss, m.dpr);
  gl.bindBuffer(gl.ARRAY_BUFFER, inst);
  gl.bufferData(gl.ARRAY_BUFFER, L.data, gl.STATIC_DRAW);
  cached = { key, cell: L.cell, n: L.n };
  return cached;
}

// Readies the GPU while the page is still: the program, the texture, a canvas-to-texture copy, the mips and one draw.
// The first of each costs Windows' ANGLE a few hundred ms (measured: 187 ms for the first upload, 3-5 ms after), so it is
// paid here, never on the frame the stitch begins. True when the stitch can run.
// els: the same elements out() or arrive() will be given; the page is drawn and uploaded exactly as it will be then.
export function prime(els, opts = {}) {
  if (!prepare()) return false;
  try {
    const m = measure(opts);
    if (!cached || cached.key.split("/")[0] !== m.W + "x" + m.H) {
      const t0 = performance.now();
      const st = stage((g, dpr) => paintPage(g, dpr, els), 0, opts, true);
      if (!st) return false;
      draw(Object.assign({}, st, { n: 1 }), { p: 0, grain: 0.5 });
      gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(4));
      console.info(`[Ochrebound] page stitch primed in ${(performance.now() - t0).toFixed(1)} ms`);
    }
    return !gl.isContextLost();
  } catch (e) { console.warn("Ochrebound: the page's stitch is off: " + e.message); return false; }
}
function paintPage(g, dpr, els) { drawFolio(g, dpr, els.folio, els.ink, els.shade); if (els.plate) drawPlate(g, dpr, els.plate); }

// ---- the snapshot: the page as it stands, drawn into a canvas at the stitch's resolution ----
const ruleImg = (() => {
  const v = getComputedStyle(document.documentElement).getPropertyValue("--rule").trim();
  const m = /^url\(["']?(.*?)["']?\)$/.exec(v);
  if (!m) return null;
  const i = new Image(); i.src = m[1]; return i;
})();

function originMatrix(el, ox, oy) {
  const t = getComputedStyle(el).transform;
  const m = t && t !== "none" ? new DOMMatrix(t) : new DOMMatrix();
  return new DOMMatrix().translate(ox, oy).multiply(m).translate(-ox, -oy);
}

// the Folio: the paper, the drawing (object-fit: cover, under #folio's slow breath) and the passing shade
function drawFolio(g, dpr, folio, ink, shade) {
  const vw = innerWidth, vh = innerHeight;
  g.fillStyle = getComputedStyle(document.documentElement).getPropertyValue("--paper").trim() || "#f3e9dc";
  g.fillRect(0, 0, vw, vh);
  const fr = { w: folio.offsetWidth || vw, h: folio.offsetHeight || vh };
  const m = originMatrix(folio, fr.w * 0.62, fr.h * 0.52);
  g.save();
  g.setTransform(new DOMMatrix().scale(dpr).multiply(m));
  const io = +getComputedStyle(ink).opacity;
  if (ink.complete && ink.naturalWidth && io > 0) {
    const s = Math.max(fr.w / ink.naturalWidth, fr.h / ink.naturalHeight), dw = ink.naturalWidth * s, dh = ink.naturalHeight * s;
    g.globalAlpha = io;
    g.drawImage(ink, (fr.w - dw) / 2, (fr.h - dh) / 2, dw, dh);
    g.globalAlpha = 1;
  }
  g.restore();
  for (const f of folio.querySelectorAll(".fibre")) {
    const fo = +getComputedStyle(f).opacity;
    if (fo < 0.01) continue;
    const r = f.getBoundingClientRect();
    g.save(); g.setTransform(dpr, 0, 0, dpr, 0, 0); g.filter = "blur(0.6px)";
    g.fillStyle = `rgba(88,63,48,${0.22 * fo})`; g.beginPath(); g.arc(r.left + r.width / 2, r.top + r.height / 2, r.width / 2, 0, Math.PI * 2); g.fill();
    g.restore();
  }
  const so = shade ? +getComputedStyle(shade).opacity : 0;
  if (so > 0.001) {
    const r = shade.getBoundingClientRect(), cx = r.left + r.width / 2, cy = r.top + r.height / 2, rad = Math.min(r.width, r.height) / 2;
    g.save();
    g.setTransform(dpr * (r.width / 2 / rad), 0, 0, dpr * (r.height / 2 / rad), dpr * cx, dpr * cy);
    const grad = g.createRadialGradient(0, 0, 0, 0, 0, rad);
    grad.addColorStop(0, `rgba(42,27,18,${0.075 * so})`); grad.addColorStop(1, "rgba(42,27,18,0)");
    g.fillStyle = grad; g.fillRect(-rad, -rad, rad * 2, rad * 2);
    g.restore();
  }
}

// a line of set type, where the page set it (its box, its tracking, half-leading above the face's own ascent)
function drawText(g, dpr, el, text) {
  const cs = getComputedStyle(el), r = el.getBoundingClientRect();
  if (!r.width) return;
  g.save();
  g.setTransform(dpr, 0, 0, dpr, 0, 0);
  g.font = `${cs.fontStyle} ${cs.fontWeight} ${cs.fontSize} ${cs.fontFamily}`;
  g.fillStyle = cs.color;
  g.textBaseline = "alphabetic";
  const ls = parseFloat(cs.letterSpacing) || 0, pl = parseFloat(cs.paddingLeft) || 0;
  const mt = g.measureText(text);
  const A = mt.fontBoundingBoxAscent || parseFloat(cs.fontSize) * 0.92, D = mt.fontBoundingBoxDescent || parseFloat(cs.fontSize) * 0.28;
  const y = r.top + (r.height - (A + D)) / 2 + A;
  if ("letterSpacing" in g) { g.letterSpacing = ls + "px"; g.fillText(text, r.left + pl, y); }
  else { let x = r.left + pl; for (const ch of text) { g.fillText(ch, x, y); x += g.measureText(ch).width + ls; } }
  g.restore();
}

function drawImg(g, dpr, img, alpha, op) {
  const r = img.getBoundingClientRect();
  if (!r.width || !img.complete || !img.naturalWidth) return;
  g.save();
  g.setTransform(dpr, 0, 0, dpr, 0, 0);
  g.globalAlpha = alpha; g.globalCompositeOperation = op || "source-over";
  g.drawImage(img, r.left, r.top, r.width, r.height);
  g.restore();
}

// the presenting plate, composited as the page does it: its own layer (an isolated group: the vellum wash, IBRAHIM SULTAN,
// presents, the rubric, the engraved OCHREBOUND multiplied into that wash), laid over the Folio at the layer's opacity
function drawPlate(g, dpr, plate) {
  const layer = plate.parentElement, lo = +getComputedStyle(layer).opacity;
  if (lo <= 0.001) return;
  const L = document.createElement("canvas"); L.width = g.canvas.width; L.height = g.canvas.height;
  const q = L.getContext("2d");
  const lw = layer.clientWidth || innerWidth, lh = layer.clientHeight || innerHeight;
  // background: radial-gradient(52% 46% at 50% 50%, paper .95, paper .82 55%, paper 0 100%)
  const rx = 0.52 * lw, ry = 0.46 * lh;
  q.save(); q.setTransform(dpr, 0, 0, dpr * ry / rx, dpr * lw / 2, dpr * lh / 2);
  const grad = q.createRadialGradient(0, 0, 0, 0, 0, rx);
  grad.addColorStop(0, "rgba(243,233,220,.95)"); grad.addColorStop(0.55, "rgba(243,233,220,.82)"); grad.addColorStop(1, "rgba(243,233,220,0)");
  q.fillStyle = grad; q.fillRect(-rx, -rx, rx * 2, rx * 2);
  q.restore();
  const span = plate.querySelector("span"), em = plate.querySelector("em"), rule = plate.querySelector("i"), img = plate.querySelector("img");
  if (span) drawText(q, dpr, span, span.textContent.toUpperCase());
  if (em) drawText(q, dpr, em, em.textContent);
  if (rule && ruleImg && ruleImg.complete) {
    const r = rule.getBoundingClientRect();
    q.save(); q.setTransform(dpr, 0, 0, dpr, 0, 0); q.globalAlpha = +getComputedStyle(rule).opacity || 0.75;
    q.drawImage(ruleImg, r.left, r.top, r.width, r.height); q.restore();
  }
  if (img) drawImg(q, dpr, img, 1, "multiply");
  g.save(); g.setTransform(1, 0, 0, 1, 0, 0); g.globalAlpha = lo; g.drawImage(L, 0, 0); g.restore();
}

// ---- the cells ----
function layout(W, H, cellCss, dpr) {
  const cell = Math.max(4, Math.round(cellCss * dpr));
  const cols = Math.ceil(W / cell), rows = Math.ceil(H / cell), n = cols * rows;
  const ox = (W - cols * cell) / 2, oy = (H - rows * cell) / 2;
  const cells = new Array(n);
  for (let j = 0; j < rows; j++) for (let i = 0; i < cols; i++) cells[j * cols + i] = { x: ox + (i + 0.5) * cell, y: oy + (j + 0.5) * cell };
  // the order along the stitch: the distance from the middle of the leading edge (an arc, as thread drawn through cloth
  // gathers it), with a seeded feather so the front is never a ruled line
  const order = stagger([0, 1], { grid: [cols, rows], from: [1, 0.5], jitter: 0.035, seed: 11 });
  const rnd = createSeededRandom(29);
  const data = new Float32Array(n * 4);
  for (let k = 0; k < n; k++) {
    const c = cells[k];
    data[k * 4] = c.x; data[k * 4 + 1] = c.y;
    data[k * 4 + 2] = Math.min(1, Math.max(0, order(c, k, cells)));
    data[k * 4 + 3] = rnd(0, 1, 4);
  }
  return { cell, n, data };
}

function draw(st, s) {
  gl.viewport(0, 0, canvas.width, canvas.height);
  gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT);
  gl.useProgram(prog);
  gl.bindVertexArray(vao);
  gl.uniform2f(U.uView, canvas.width, canvas.height);
  gl.uniform1f(U.uCell, st.cell);
  gl.uniform4f(U.uS, s.p, st.mode, s.grain, st.reach);
  gl.uniform2f(U.uTravel, st.travel[0], st.travel[1]);
  gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, tex); gl.uniform1i(U.uTex, 0);
  gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
  gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, st.n);
  gl.bindVertexArray(null);
}

// stage: draw the snapshot, upload it with its mips, lay the cells out; returns the state or null
// one snapshot canvas for the page's life: a canvas the browser has already copied to the GPU copies again in a few ms
let snap = null;
function stage(paint, mode, opts, quiet) {
  if (!gl || gl.isContextLost()) return null;
  const m = measure(opts), { dpr, W, H } = m;
  const t0 = performance.now();
  if (!snap) snap = document.createElement("canvas");
  if (snap.width !== W || snap.height !== H) { snap.width = W; snap.height = H; }
  const g = snap.getContext("2d");
  g.setTransform(1, 0, 0, 1, 0, 0); g.globalAlpha = 1; g.globalCompositeOperation = "source-over";
  paint(g, dpr);
  const t1 = performance.now();
  if (canvas.width !== W || canvas.height !== H) { canvas.width = W; canvas.height = H; }
  ensureTexture(W, H);
  gl.bindTexture(gl.TEXTURE_2D, tex);
  gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, false);
  gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false);              // the page is opaque paper
  gl.texSubImage2D(gl.TEXTURE_2D, 0, 0, 0, gl.RGBA, gl.UNSIGNED_BYTE, snap);
  gl.generateMipmap(gl.TEXTURE_2D);
  const t2 = performance.now();
  // a cell is 1/54 of the page's height (20 px at 1080p), larger on the lightest machines
  const L = cellsFor(m);
  if (!quiet) console.info(`[Ochrebound] page stitch ${mode ? "in" : "out"}: ${L.n} cells of ${L.cell} px on ${W}x${H}; drawn in ${(t1 - t0).toFixed(1)} ms, uploaded in ${(t2 - t1).toFixed(1)} ms, laid out in ${(performance.now() - t2).toFixed(1)} ms`);
  return { mode, cell: L.cell, n: L.n, reach: 0.55, travel: [W * 0.46, 0] };
}

let current = null;
function run(st, build, onFirst) {
  stop();
  return new Promise((resolve) => {
    const s = { p: 0, grain: st.mode ? 1 : 0 };
    let first = true, done = false, tl = null, watch = 0;
    const finish = () => {
      if (done) return; done = true; clearTimeout(watch);
      try { if (tl) tl.pause(); } catch (e) { /* already complete */ }
      if (current && current.finish === finish) current = null;
      if (canvas) canvas.style.display = "none";
      resolve();
    };
    tl = createTimeline({
      onUpdate: () => {
        if (done || !gl) { finish(); return; }
        draw(st, s);
        if (first) { first = false; canvas.style.display = "block"; if (onFirst) onFirst(); }
      },
      onComplete: () => { if (!first && gl) draw(st, s); finish(); },
    });
    build(tl, s);
    current = { finish };
    // never held: a hidden tab or a lost context ends it where it stands
    watch = setTimeout(finish, tl.duration + 2500);
  });
}

// ends a stitch where it stands (the teaser skipped, the page leaving): the canvas goes, its promise resolves
export function stop() { if (current) current.finish(); }

// OUT: the page (folio + plate) leaves in its grain along the stitch. onCovered runs on the frame the canvas first
// covers the page: the layers under it can change there unseen. Resolves when the last cell has gone.
export function out(els, opts = {}) {
  stop();
  if (!prepare()) return null;
  const st = stage((g, dpr) => paintPage(g, dpr, els), 0, opts);
  if (!st) return null;
  return run(st, (tl, s) => {
    tl.label("grain", 0)
      .add(s, { grain: [0, 1], duration: 420, ease: steps(3) }, "grain")       // full, then 1/4, 1/2 and whole-cell blocks
      .label("stitch", 300)
      .add(s, { p: [0, 1], duration: 1150, ease: "linear" }, "stitch");        // each cell eases itself on this clock
  }, opts.onCovered);
}

// IN: the Folio arrives in its grain over what is under the canvas, then steps up to the full drawing. onSettled runs
// on the frame the drawing is whole: the real page can take its place there.
export function arrive(els, opts = {}) {
  stop();
  if (!prepare()) return null;
  const st = stage((g, dpr) => paintPage(g, dpr, els), 1, opts);
  if (!st) return null;
  let settled = false;
  return run(st, (tl, s) => {
    tl.label("stitch", 0)
      .add(s, { p: [0, 1], duration: 1050, ease: "linear" }, "stitch")
      .label("grain", 900)
      .add(s, { grain: [1, 0], duration: 420, ease: steps(3) }, "grain")       // whole, 1/2, 1/4 blocks, then the drawing
      .call(() => { if (!settled && opts.onSettled) { settled = true; opts.onSettled(); } });
  }, opts.onCovered).then(() => { if (!settled && opts.onSettled) { settled = true; opts.onSettled(); } });
}
