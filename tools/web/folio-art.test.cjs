"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.resolve(__dirname,
  "../../unity/Ochrebound/Assets/Plugins/WebGL/HardwareProbe.jslib"), "utf8");

function player(createImageBitmap) {
  const library = {};
  const gl = {
    TEXTURE_BINDING_2D:1, PIXEL_UNPACK_BUFFER_BINDING:2,
    bindings:{1:"street", 2:"video"}, isContextLost:() => false,
    getParameter(key) { return this.bindings[key]; },
    bindTexture(target, value) { this.bindings[1] = value; },
    bindBuffer(target, value) { this.bindings[2] = value; },
    texSubImage2D(...args) {
      assert.deepEqual(this.bindings, {1:"cover",2:null});
      this.upload = args.at(-1);
    },
    generateMipmap() { this.mips = true; }
  };
  const page = {
    LibraryManager:{library}, mergeInto:Object.assign, Blob, createImageBitmap,
    HEAPU8:new Uint8Array([0,1,2,3]), GL:{currentContext:{GLctx:gl},textures:{4:"cover"}}
  };
  vm.runInNewContext(source, page);
  page.OchreSleeves = library.$OchreSleeves;
  return {api:library, gl, page};
}

test("a late cover cannot cross a Back and a second open", async () => {
  let closed = 0;
  const pending = [];
  const {api, page} = player(() => new Promise(resolve => pending.push(resolve)));
  const first = api.OchreSleeveStart(1, 2);
  assert.equal(api.OchreSleeveSize(first), 0);
  api.OchreSleeveEnd(first);
  const next = api.OchreSleeveStart(1, 2);
  pending[0]({close() { closed++; }});
  await Promise.resolve();
  assert.equal(closed, 1);
  assert.equal(api.OchreSleeveSize(first), -1);
  assert.equal(api.OchreSleeveSize(next), 0);
  api.OchreSleeveEnd(next);
  pending[1]({close() { closed++; }});
  await Promise.resolve();
  assert.equal(closed, 2);
  assert.deepEqual(Object.keys(page.OchreSleeves.jobs), []);
});

test("Unity keeps its bindings, heap and texture handle", async () => {
  let buffer, closed = 0;
  const bitmap = {width:1254, height:1254, close() { closed++; }};
  const {api, gl, page} = player((blob, options) => {
    buffer = blob;
    assert.equal(options.imageOrientation, "flipY");
    assert.equal(options.premultiplyAlpha, "none");
    assert.equal(options.colorSpaceConversion, "none");
    return Promise.resolve(bitmap);
  });
  const ticket = api.OchreSleeveStart(1, 2);
  page.HEAPU8.fill(0);
  assert.deepEqual([...new Uint8Array(await buffer.arrayBuffer())], [1,2]);
  assert.equal(api.OchreSleeveSize(ticket), 1254 * 65536 + 1254);
  assert.equal(api.OchreSleeveUpload(ticket, 99), 0);
  assert.equal(api.OchreSleeveUpload(ticket, 4), 1);
  assert.equal(gl.upload, bitmap);
  assert.equal(gl.mips, true);
  assert.deepEqual(gl.bindings, {1:"street", 2:"video"});
  api.OchreSleeveEnd(ticket);
  api.OchreSleeveEnd(ticket);
  assert.equal(closed, 1);
});

test("unsupported and failed decodes return to the built-in path", async () => {
  assert.equal(player().api.OchreSleeveStart(1, 2), 0);
  const {api} = player(() => Promise.reject(new Error("unsupported")));
  const ticket = api.OchreSleeveStart(1, 2);
  await Promise.resolve();
  assert.equal(api.OchreSleeveSize(ticket), -1);
  api.OchreSleeveEnd(ticket);
});
