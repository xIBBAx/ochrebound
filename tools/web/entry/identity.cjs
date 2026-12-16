"use strict";

const fs = require("node:fs");
const path = require("node:path");
const {createHash} = require("node:crypto");

// Bind evidence to every byte of the player, shell, delivery policy and
// streamed content. Names are relative to the export on all platforms.
function identity(root) {
  const file = Buffer.allocUnsafe(1024*1024);
  const rows = [];
  function scan(dir,prefix) {
    for (const entry of fs.readdirSync(dir,{withFileTypes:true})) {
      const name = prefix + entry.name;
      const full = path.join(dir,entry.name);
      if (entry.isDirectory()) { scan(full,name+"/"); continue; }
      if (!entry.isFile()) throw Error("Non-file in export: "+name);
      const digest = createHash("sha256");
      let size = 0;
      const fd = fs.openSync(full,"r");
      try {
        for (;;) {
          const n = fs.readSync(fd,file);
          if (!n) break;
          digest.update(file.subarray(0,n));
          size += n;
        }
      } finally { fs.closeSync(fd); }
      rows.push([name,size,digest.digest("hex")]);
    }
  }
  scan(root,"");
  rows.sort(([a],[b]) => a < b ? -1 : a > b ? 1 : 0);
  const sha256 = createHash("sha256").update(JSON.stringify(rows)).digest("hex");
  return {sha256,files:rows.length,bytes:rows.reduce((n,x) => n+x[1],0),rows};
}

function begin(root,out) {
  const parent = fs.realpathSync(path.dirname(path.resolve(out)));
  const dest = path.join(parent,path.basename(out));
  const relative = path.relative(fs.realpathSync(root),dest);
  if (!relative.startsWith(".."+path.sep) && !path.isAbsolute(relative)) throw Error("Save evidence outside the site");
  fs.mkdirSync(dest);
  const manifest = identity(root);
  fs.writeFileSync(path.join(dest,"manifest.json"),JSON.stringify(manifest,null,2));
  return manifest.sha256;
}
module.exports = {identity,begin};
