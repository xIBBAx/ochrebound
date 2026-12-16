"use strict";
const {checkGPU} = require("./gpu.cjs");
const test = require("node:test");
const assert = require("node:assert/strict");

test("the GPU budget only accepts a complete full-size multisampled run", () => {
  const ok = {frames:Array(360).fill(14.5),size:[3840,2160],disjoint:false,msaa:[[4,35907,3840,2160]],
    renderer:"discrete GPU",errors:[]};
  assert.deepEqual(checkGPU(ok).failures,[]);
  for (const change of [
    {frames:Array(360).fill(14.71)}, {renderer:"SwiftShader"}, {disjoint:true},
    {size:[1920,1080]}, {frames:ok.frames.slice(1)}, {frames:[0,...ok.frames.slice(1)]},
    {msaa:[[2,35907,3840,2160]]}, {msaa:[[4,35907,1920,1080]]}, {errors:["context lost"]}
  ]) assert.ok(checkGPU({...ok,...change}).failures.length);
});
