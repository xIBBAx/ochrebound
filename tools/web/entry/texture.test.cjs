"use strict";
const test = require("node:test");
const assert = require("node:assert/strict");
const {inspect, levels, plan} = require("./texture.cjs");

function reference() {
  const storage = structuredClone(plan);
  const uploads = levels(plan).reverse();
  const returns = Array.from({length:100}, () => ({textures:95,bc7:[storage.length,uploads.length,0]}));
  return {bc7:{storage,uploads,deleted:0},returns};
}

test("a full image set fits the ten street sprite budget across 100 returns", () => {
  const {bc7,returns} = reference();
  const t = inspect(bc7,returns,100);
  assert.deepEqual(t.failures,[]);
  assert.equal(t.street,9217184);
  assert.equal(t.transferred,182670000);
  assert.equal(t.levels,253);
  assert.equal(t.images,32);
});

for (const [defect,breakOne,reason] of [
  ["four-pixel edge", ({bc7}) => { bc7.storage[0][2] -= 4; }, "BC7 layout"],
  ["transfer origin", ({bc7}) => { bc7.uploads[10][1] = 4; }, "BC7 transfers"],
  ["duplicate", ({bc7}) => bc7.uploads.push(bc7.uploads[3]), "BC7 transfers"],
  ["missing last mip", ({bc7}) => bc7.uploads.shift(), "BC7 transfers"],
  ["wrong format", ({bc7}) => { bc7.storage[0][1]--; }, "BC7 layout"],
  ["mip number", ({bc7}) => { bc7.uploads[3][0]--; }, "BC7 transfers"],
  ["reload on visit 57", ({returns}) => { returns[56].bc7[1]++; }, "return residency"],
  ["one leaked texture", ({returns}) => { returns[99].textures++; }, "texture growth"],
  ["ended early", ({returns}) => returns.pop(), "missing return"]
]) {
  test("rejects "+defect, () => {
    const x = reference();
    breakOne(x);
    assert.ok(inspect(x.bc7,x.returns,100).failures.includes(reason));
  });
}
