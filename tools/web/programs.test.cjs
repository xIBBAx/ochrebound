"use strict";
// Guards programs.js: every recorded program is linked once, two at a time at most, nobody waits for it, and a page without the list (or a browser that cannot do it unseen) does nothing at all.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const web = process.env.OCHRE_WEB || __dirname, source = fs.readFileSync(path.join(web, "programs.js"), "utf8");
const LIST = [["a", 5], ["b", 900], ["c", 40], ["d", 4000], ["e", 10]].map(([name, cost]) => ({ text: ["vertex " + name, "fragment " + name], bind: [[0, "in_POSITION0"]], cost })), HAVE = ["EXT_float_blend", "KHR_parallel_shader_compile"];

function page({ chrome = true, parallel = true, soft = false, listed = true, answer = { extensions: HAVE, programs: LIST }, status = 200, lostAfter = Infinity } = {}) {
  const log = { linked: [], open: 0, most: 0, marks: [], said: [], lost: 0, fetched: [], had: [] };
  const gl = { FRAGMENT_SHADER: 1, VERTEX_SHADER: 2, getSupportedExtensions: () => [...HAVE, "OVR_multiview2", "WEBGL_lose_context", "WEBGL_debug_shaders"],
    getExtension: (n) => { log.had.push(n); return n === "WEBGL_lose_context" ? { loseContext() { log.lost++; } } : { COMPLETION_STATUS_KHR: 7 }; },
    createProgram: () => ({ shaders: [], asked: 0 }), createShader: () => ({}), shaderSource: (s, t) => { s.text = t; }, compileShader() {}, attachShader: (p, s) => p.shaders.push(s.text), bindAttribLocation() {}, transformFeedbackVaryings() {},
    linkProgram: (p) => { log.linked.push(p.shaders[1]); log.most = Math.max(log.most, ++log.open); }, isContextLost: () => log.linked.length > lostAfter,
    getProgramParameter: (p, n) => { assert.equal(n, 7, "only asks whether it is done, never the result: that would wait"); if (++p.asked < 3) return false; log.open--; return true; } };
  const context = { M: listed ? { programsUrl: { url: "Build/programs.1.json" } } : {}, hw: { parallelCompile: parallel, swRenderer: soft }, navigator: { userAgent: chrome ? "Mozilla/5.0 Chrome/150.0.0.0 Safari/537.36" : "Mozilla/5.0 Version/20.0 Safari/605.1.15" },
    document: { createElement: () => ({ getContext: () => gl }) }, mark: (m) => log.marks.push(m), console: { info: (m) => log.said.push(m) }, setTimeout: (fn) => setImmediate(fn),
    fetch: async (url) => { log.fetched.push(url); return { ok: status === 200, status, json: async () => answer }; } };
  vm.runInNewContext(source + "\nthis.go = programsAhead;", context, { filename: "programs.js" });
  return { log, go: context.go };
}

test("every program is linked once, never more than two at a time, the first asked for and the longest first", async () => {
  const { log, go } = page(); await go();
  assert.deepEqual([...log.linked].sort(), LIST.map((r) => r.text[1]).sort());
  assert.deepEqual(log.linked.slice(0, 2), ["fragment a", "fragment d"]);
  assert.equal(log.most, 2); assert.deepEqual(log.marks, ["programs-ahead"]); assert.equal(log.lost, 1); assert.deepEqual(log.said, []);
  assert.equal(await go(), null, "a second call does nothing"); assert.equal(log.fetched.length, 1);
});
test("its context has the engine's own extensions when the first program is linked, no more and no fewer: the browser finds a program again only so", async () => {
  const { log, go } = page(); await go(); const own = log.had.filter((n) => n !== "WEBGL_lose_context");
  assert.deepEqual([...new Set(own)], HAVE); assert.equal(log.had.at(-1), "WEBGL_lose_context", "asked for only to end it");
});
test("without the list, without the silent question, on a software renderer and outside Chromium nothing is fetched", async () => {
  for (const o of [{ listed: false }, { parallel: false }, { soft: true }, { chrome: false }]) { const { log, go } = page(o); assert.equal(await go(), null); assert.deepEqual(log.fetched, []); assert.deepEqual(log.linked, []); }
});
test("a missing list is said once and never thrown into the page", async () => {
  const { log, go } = page({ status: 404 }); await go(); assert.equal(log.said.length, 1); assert.deepEqual(log.linked, []);
});
test("a lost context ends it", async () => {
  const { log, go } = page({ lostAfter: 1 }); await go(); assert.ok(log.linked.length <= 2);
});
test("the page asks for it when the downloads begin, and the packaging writes it in", () => {
  const html = fs.readFileSync(path.join(web, "webgl_living.html"), "utf8"), site = fs.readFileSync(path.join(web, "webgl_site.py"), "utf8");
  assert.equal(html.split("/*PROGRAMS_JS*/").length, 2); const from = html.indexOf("function prefetch() {"); assert.ok(from > 0 && html.slice(from, from + 700).includes("programsAhead();"));
  assert.ok(site.includes('"/*PROGRAMS_JS*/"') && site.includes("--programs"));
});
