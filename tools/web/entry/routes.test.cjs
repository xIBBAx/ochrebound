"use strict";
const test = require("node:test");
const assert = require("node:assert/strict");
const {qualityFaults, cases} = require("./routes.cjs");

test("shared routes cover all three focus transfers", () => {
  assert.deepEqual(cases.routes.map(row => row.state).sort(),["Folio","Options","Wander"]);
  for (const row of cases.routes) {
    assert.equal(["wander","chapter","sound","opts"][row.arrows],row.button);
    assert.equal(row.restored,row.button);
    assert.equal(row.focus,row.button === "opts" ? "#ledger .sheet" : "#cv");
  }
});

test("previews, discard and repeat save preserve residency", () => {
  let previous;
  for (const s of cases.quality) {
    const counts = s.limit ? [32,234,0] : [51,474,19];
    const sample = {shown:s.preview,saved:s.saved,focus:true,bc7:counts};
    assert.deepEqual(qualityFaults(s,previous,sample),[]);
    assert.ok(qualityFaults(s,previous,{...sample,focus:false}).length);
    assert.ok(qualityFaults(s,previous,{...sample,saved:-1}).length);
    if (previous) {
      const bad = s.upload ? previous.bc7 : counts.map(n => n+1);
      assert.ok(qualityFaults(s,previous,{...sample,bc7:bad}).length);
    }
    previous = sample;
  }
});
