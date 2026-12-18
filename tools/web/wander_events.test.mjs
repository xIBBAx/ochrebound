import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import vm from "node:vm";
import worker from "./wander_events.mjs";

const source = readFileSync(new URL("./webgl_living.html", import.meta.url), "utf8");
const origin = "https://ochrebound.ibrahimsultan.com";
const endpoint = origin + "/events/wander";
const headers = { "Sec-Fetch-Site": "same-origin", "Content-Type": "text/plain", Origin: "null" };
const request = (body, options = {}) =>
  new Request(endpoint, { method: "POST", body, headers, ...options });
function env() {
  const writes = [];
  return { writes, WANDER_ANALYTICS: { writeDataPoint: (data) => writes.push(data) },
    ASSETS: { fetch: (req) => new Response(new URL(req.url).pathname) } };
}

test("worker counts only the two event literals and passes assets through", async () => {
  const e = env();
  for (const event of ["wander_clicked", "street_playable"]) {
    const response = await worker.fetch(request(event), e);
    assert.equal(response.status, 204);
    assert.equal(response.headers.get("Cache-Control"), "no-store");
  }
  assert.deepEqual(e.writes, ["wander_clicked", "street_playable"].map((name) =>
    ({ indexes: [name], blobs: [name] })));
  assert.equal(await (await worker.fetch(new Request(origin + "/Build/game.wasm"), e)).text(), "/Build/game.wasm");
});

test("worker ignores opt-outs and rejects cross-origin, malformed and oversized input", async () => {
  const e = env();
  assert.equal((await worker.fetch(new Request(endpoint), e)).status, 405);
  assert.equal((await worker.fetch(request("wander_clicked", { headers: { ...headers, "Sec-Fetch-Site": "cross-site" } }), e)).status, 403);
  assert.equal((await worker.fetch(request("wander_clicked", { headers: { ...headers, Origin: "https://example.com" } }), e)).status, 403);
  assert.equal((await worker.fetch(request("wander_clicked", { headers: { ...headers, "Sec-GPC": "1" } }), e)).status, 204);
  assert.equal((await worker.fetch(request("wander_clicked", { headers: { ...headers, DNT: "1" } }), e)).status, 204);
  assert.equal((await worker.fetch(request("anything"), e)).status, 400);
  assert.equal((await worker.fetch(request("wander_clicked" + "x".repeat(40)), e)).status, 400);
  assert.equal((await worker.fetch(request("wander_clicked", { headers: { ...headers, "Content-Type": "application/json" } }), e)).status, 400);
  assert.deepEqual(e.writes, []);
  assert.equal((await worker.fetch(request("wander_clicked"), {})).status, 503);
});

function page({ navigator = {}, location = { hostname: new URL(origin).hostname }, window = {}, failFetch = false } = {}) {
  const events = [], clicks = {}, actions = [];
  const script = source.slice(source.indexOf("  let wanderCounted"), source.indexOf("  function sendMode"));
  assert.ok(script.includes('sendPlayEvent("street_playable")'));
  const listener = source.match(/  \$\("wander"\)\.addEventListener\("click", \(\) => \{\n    if \(busy\) return;[^]*?^  \}\);/m)?.[0];
  assert.ok(listener);
  const context = vm.createContext({
    navigator, window, location, busy: false, FILM: true,
    $: (id) => ({ addEventListener: (_, fn) => { clicks[id] = fn; } }),
    filmSkipped: () => true, mark: (mark) => actions.push(mark),
    straightIn: (mode) => actions.push(mode), teaser: () => actions.push("teaser"),
    fetch: (...args) => {
      events.push(args);
      return failFetch ? Promise.reject(new Error("analytics offline")) : Promise.resolve();
    },
  });
  vm.runInContext(script + listener, context);
  return { events, context, actions, click: clicks.wander,
    arrive: (mode = "wander") => vm.runInContext(`countWanderPlayable(${JSON.stringify(mode)})`, context) };
}

test("page records a successful Wander funnel at most once, never counting Sound Folio as an arrival", () => {
  const p = page();
  p.arrive(); // No actual click: title background and QA autostart must not count.
  p.context.busy = true;
  p.click();
  assert.equal(p.events.length, 0);
  p.context.busy = false;
  p.click();
  p.arrive("soundtrack");
  assert.equal(p.events.length, 1);
  p.click();
  p.arrive();
  p.arrive();
  assert.deepEqual(p.events.map(([url, options]) => [url, options.body, options.credentials, options.referrerPolicy]),
    [["/events/wander", "wander_clicked", "omit", "no-referrer"], ["/events/wander", "street_playable", "omit", "no-referrer"]]);
  assert.deepEqual(p.actions.slice(0, 2), ["wander", "wander"]);
});

test("page skips automation, privacy opt-outs, and previews, and ignores transport errors", async () => {
  for (const options of [
    { navigator: { webdriver: true } }, { navigator: { globalPrivacyControl: true } },
    { navigator: { doNotTrack: "1" } }, { window: { __ochreQa: true } },
    { location: { hostname: "localhost" } },
  ]) {
    const p = page(options);
    p.click();
    p.arrive();
    assert.deepEqual(p.events, []);
  }
  const p = page({ failFetch: true });
  p.click();
  p.arrive();
  await new Promise(setImmediate);
  assert.deepEqual(p.actions.slice(0, 2), ["wander", "wander"]);
});

test("main page script still parses and only counts after the playable handoff", () => {
  const script = [...source.matchAll(/<script(?:\s[^>]*)?>\s*([\s\S]*?)<\/script>/g)].find(([, body]) =>
    body.includes('mark("playable")'))?.[1];
  assert.ok(script);
  new vm.Script(script);
  const intoGame = script.slice(script.indexOf("async function intoGame()"), script.indexOf('let pendingMode'));
  assert.ok(intoGame.indexOf('else if (modeSent) countWanderPlayable(pendingMode);') > intoGame.indexOf('focusGame();'));
});
