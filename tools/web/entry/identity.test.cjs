"use strict";
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const test = require("node:test");
const assert = require("node:assert/strict");
const {identity,begin} = require("./identity.cjs");

test("the seal includes the deployment policy and a single changed streamed byte", t => {
  const temp = fs.mkdtempSync(path.join(os.tmpdir(),"ochre-seal-"));
  t.after(() => fs.rmSync(temp,{recursive:true}));
  const root = path.join(temp,"export");
  fs.mkdirSync(path.join(root,"Build"),{recursive:true});
  const headers = path.join(root,"_headers"), part = path.join(root,"Build","site.part");
  fs.writeFileSync(part,Buffer.alloc(1048577));
  fs.writeFileSync(headers,"same");
  const a = begin(root,path.join(temp,"proof"));
  assert.equal(identity(root).sha256,a);
  assert.throws(() => begin(root,path.join(root,"proof")),/outside/);
  assert.throws(() => begin(root,path.join(temp,"proof")),/EEXIST/);
  fs.writeFileSync(headers,"diff");
  assert.notEqual(identity(root).sha256,a);
  fs.writeFileSync(headers,"same");
  fs.writeFileSync(part,Buffer.concat([Buffer.alloc(1048576),Buffer.from([1])]));
  assert.notEqual(identity(root).sha256,a);
  fs.renameSync(part,part+".copy");
  assert.equal(identity(root).files,2);
});
