import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import test from "node:test";
import worker from "./film-range-worker.mjs";

// Node shim for Workers' fixed-length response stream.
globalThis.FixedLengthStream = class {
  constructor(remaining) {
    return new TransformStream({
      transform(chunk, ctl) {
        remaining -= chunk.byteLength;
        assert.ok(remaining >= 0);
        ctl.enqueue(chunk);
      },
      flush() { assert.equal(remaining, 0); },
    });
  }
};
const assetPath = "/film/opening.mp4?v=test";
const input = Uint8Array.from({length: 16}, (_, i) => i);
async function fetchFilm({path = assetPath, method = "GET", headers={}, status=200, encoding, assetBinding=false} = {}) {
  const called = [], settled = [];
  const env = { ASSETS: { fetch(req) {
    called.push(req);
    const h = new Headers({
      "content-length": String(input.byteLength), "content-type": "video/mp4",
      "etag": '"fingerprint"', "last-modified": "Tue, 15 Dec 2026 15:00:00 GMT",
      "cache-control": "public, max-age=31536000, immutable",
    });
    if (encoding) h.set("content-encoding", encoding);
    if (assetBinding) { h.delete("content-length"); h.set("x-ochre-film-length", String(input.byteLength)); }
    const body = req.method === "HEAD" || status === 304 ? null : new ReadableStream({
      start(ctl) {
        for (let i = 0; i < input.length; i += 3) ctl.enqueue(input.subarray(i,i+3));
        ctl.close();
      },
    });
    return new Response(body, {status, headers:h});
  } } };
  const request = new Request("https://example.test" + path, {method, headers});
  const response = await worker.fetch(request, env, {waitUntil(promise) {settled.push(promise);}});
  const data = Array.from(new Uint8Array(await response.arrayBuffer()));
  await Promise.all(settled);
  return {response,data,origin: called[0],request};
}

test("Wrangler routes only the direct opening film through this Worker", () => {
  const config = JSON.parse(readFileSync(new URL("../../wrangler.jsonc", import.meta.url)));
  assert.equal(config.main,"tools/web/film-range-worker.mjs");
  assert.equal(config.assets.binding,"ASSETS");
  assert.deepEqual(config.assets.run_worker_first,["/film/opening.mp4"]);
});
test("Safari bytes 0-1: exact bytes and cached asset validators", async () => {
  const {response,data,origin} = await fetchFilm({headers:{Range:"bytes=0-1"}});
  assert.equal(response.status,206);
  assert.deepEqual(data,[0,1]);
  assert.equal(response.headers.get("content-range"),"bytes 0-1/16");
  assert.equal(response.headers.get("accept-ranges"),"bytes");
  assert.equal(response.headers.get("content-length"),"2");
  assert.equal(response.headers.get("content-type"),"video/mp4");
  assert.equal(response.headers.get("etag"),'"fingerprint"');
  assert.match(response.headers.get("cache-control"),/immutable/);
  assert.equal(origin.headers.get("range"),null);
  assert.equal(origin.headers.get("accept-encoding"),"identity");
  assert.ok(origin.url.endsWith("?v=test"));
});
test("ranges spanning chunks and ending in mid-chunk", async () => {
  const {response,data} = await fetchFilm({headers:{Range:"bytes=4-10"}});
  assert.equal(response.headers.get("content-length"),"7");
  assert.deepEqual(data,[4,5,6,7,8,9,10]);
});
test("suffix, open-ended, and oversized end clamp correctly", async () => {
  for (const [range, expected] of [["bytes=-2",[14,15]],["bytes=15-",[15]],["bytes=14-9999999999999",[14,15]]]) {
    const {response,data} = await fetchFilm({headers:{Range:range}});
    assert.equal(response.status,206);
    assert.deepEqual(data,expected);
  }
});
test("invalid or unsatisfiable single byte ranges return 416", async () => {
  for (const range of ["bytes=-0","bytes=-","bytes=16-","bytes=8-4","bytes=bad"]) {
    const {response,data} = await fetchFilm({headers:{Range:range}});
    assert.equal(response.status,416);
    assert.equal(response.headers.get("content-range"),"bytes */16");
    assert.deepEqual(data,[]);
  }
});
test("ignores stale If-Range but honors correct strong ETag or exact Last-Modified", async () => {
  for (const [tag,status] of [['"stale"',200],['W/"fingerprint"',200],['"fingerprint"',206],
     ["Tue, 15 Dec 2026 15:00:00 GMT",206],["Tue, 15 Dec 2026 16:00:00 GMT",200]]) {
    const result = await fetchFilm({headers:{Range:"bytes=0-1","If-Range":tag}});
    assert.equal(result.response.status,status);
    assert.equal(result.data.length,status===200?16:2);
  }
});
test("non-range, unsupported units, and multipart retain full responses", async () => {
  for (const headers of [{},{Range:"items=0-1"},{Range:"bytes=0-1,5-6"}]) {
    const {response,data} = await fetchFilm({headers});
    assert.equal(response.status,200);
    assert.deepEqual(data,Array.from(input));
    assert.equal(response.headers.get("content-range"),null);
  }
});
test("HEAD preserves the asset response without returning a body", async () => {
  const {response,data,origin} = await fetchFilm({method:"HEAD",headers:{Range:"bytes=0-1"}});
  assert.equal(origin.method,"HEAD");
  assert.equal(response.status,200);
  assert.equal(response.headers.get("content-length"),"16");
  assert.equal(response.headers.get("etag"),'"fingerprint"');
  assert.deepEqual(data,[]);
});
test("revalidation, origin errors, and encoded representations are not sliced", async () => {
  for (const status of [304,404,503]) {
    const {response,origin} = await fetchFilm({status,headers:{Range:"bytes=0-1","If-None-Match":'"fingerprint"'}});
    assert.equal(response.status,status);
    assert.equal(origin.headers.get("if-none-match"),'"fingerprint"');
  }
  const {response,data} = await fetchFilm({encoding:"gzip",headers:{Range:"bytes=0-1"}});
  assert.equal(response.status,200);
  assert.equal(response.headers.get("accept-ranges"),null);
  assert.equal(data.length,16);
});
test("the title, split MSE tracks, other videos, and non-read methods pass through", async () => {
  for (const path of ["/","/index.html","/film/opening_v.mp4","/film/opening_a.mp4","/StreamingAssets/giants/x.mp4"]) {
    const {origin,request,response} = await fetchFilm({path,headers:{Range:"bytes=0-1"}});
    assert.equal(origin,request);
    assert.equal(response.status,200);
    assert.equal(response.headers.get("content-range"),null);
  }
  const {origin,request} = await fetchFilm({method:"POST"});
  assert.equal(origin,request);
});

test("fixed-length ranges also work when the asset binding exposes only built size metadata", async () => {
  const {response,data} = await fetchFilm({assetBinding:true,headers:{Range:"bytes=0-1"}});
  assert.equal(response.status,206);
  assert.equal(response.headers.get("content-range"),"bytes 0-1/16");
  assert.equal(response.headers.get("content-length"),"2");
  assert.deepEqual(data,[0,1]);
});
