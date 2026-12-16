const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const serve = require("./serve.cjs");

test("the local player has the release policy, byte range support and an isolated root", async t => {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "ochre-title-"));
  t.after(() => {
    for (const name of ["_headers","index.html","menu/print.mp4"]) fs.unlinkSync(path.join(root,name));
    fs.rmdirSync(path.join(root,"menu"));
    fs.rmdirSync(root);
  });
  fs.mkdirSync(path.join(root, "menu"));
  fs.writeFileSync(path.join(root, "_headers"), "/*\n  Content-Security-Policy: default-src 'self'\n/menu/*\n  Cache-Control: public\n");
  fs.writeFileSync(path.join(root, "index.html"), "Title");
  fs.writeFileSync(path.join(root, "menu/print.mp4"), "abcdef");
  const site = await serve(root);
  t.after(() => site.close());
  const page = await fetch(site.origin);
  assert.equal(page.headers.get("content-security-policy"), "default-src 'self'");
  assert.equal(await page.text(), "Title");
  const url = site.origin + "menu/print.mp4?v=325";
  const range = value => fetch(url, {headers:{Range:"bytes=" + value}});
  const part = await range("1-3");
  assert.equal(part.status, 206);
  assert.equal(part.headers.get("content-type"), "video/mp4");
  assert.equal(part.headers.get("content-range"), "bytes 1-3/6");
  assert.equal(part.headers.get("cache-control"), "public");
  assert.equal(await part.text(),"bcd");
  assert.equal(await (await range("-2")).text(),"ef");
  assert.equal(await (await range("2-")).text(),"cdef");
  assert.equal((await range("10-")).status,416);
  assert.equal((await fetch(site.origin+"_headers")).status,404);
  assert.equal((await fetch(site.origin+"missing.wasm")).status,404);
  assert.equal((await fetch(site.origin+"menu/%2e%2e%2findex.html")).status,404);
  assert.equal((await fetch(url,{method:"POST"})).status,405);
});
