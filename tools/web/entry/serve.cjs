"use strict";

const {once} = require("node:events");
const fs = require("node:fs");
const http = require("node:http");
const path = require("node:path");
const {pipeline} = require("node:stream");

const types = {
  ".html":"text/html; charset=utf-8", ".css":"text/css", ".js":"text/javascript",
  ".mjs":"text/javascript", ".wasm":"application/wasm", ".json":"application/json",
  ".webmanifest":"application/manifest+json", ".woff2":"font/woff2", ".webp":"image/webp",
  ".png":"image/png", ".jpg":"image/jpeg", ".svg":"image/svg+xml",
  ".mp4":"video/mp4", ".ogg":"audio/ogg", ".mp3":"audio/mpeg", ".wav":"audio/wav"
};

// Serve the exported file list, never a request-relative path on disk.
function files(root) {
  const entries = new Map();
  function visit(dir, prefix) {
    for (const item of fs.readdirSync(dir, {withFileTypes:true})) {
      if (item.name.startsWith(".") || item.name === "_headers") continue;
      const file = path.join(dir,item.name);
      const key = prefix + item.name;
      if (item.isDirectory()) visit(file,key + "/");
      else if (item.isFile()) entries.set(key,file);
      else throw Error("Not a regular site asset: " + key);
    }
  }
  visit(root,"/");
  if (!entries.has("/index.html")) throw Error("No exported index.html in " + root);
  entries.set("/",entries.get("/index.html"));
  return entries;
}

function range(header, length) {
  const result = /^bytes=(\d*)-(\d*)$/.exec(header);
  if (!result || (!result[1] && !result[2])) return null;
  const [,a,b] = result;
  const start = a ? Number(a) : Math.max(0,length-Number(b));
  const end = a && b ? Math.min(length-1,Number(b)) : length-1;
  return start <= end ? {start,end} : null;
}

module.exports = async function serve(root) {
  const table = files(root);
  const headers = fs.readFileSync(path.join(root,"_headers"),"utf8").split(/\r?\n/);
  const site = http.createServer((req,res) => {
    if (req.method !== "GET" && req.method !== "HEAD") return res.writeHead(405).end();
    let key;
    try { key = decodeURIComponent(req.url.split("?")[0]); }
    catch { return res.writeHead(400).end(); }
    const file = table.get(key);
    if (!file) return res.writeHead(404).end();
    let match = false;
    for (const line of headers) {
      if (line.startsWith("/")) match = line.endsWith("*") ? key.startsWith(line.slice(0,-1)) : key === line;
      const i = line.indexOf(": ");
      if (match && line.startsWith("  ") && i > 2) res.setHeader(line.slice(2,i),line.slice(i+2));
    }
    fs.stat(file,(error,info) => {
      if (error) return res.writeHead(404).end();
      res.setHeader("Content-Type",types[path.extname(file)] ?? "application/octet-stream");
      res.setHeader("Accept-Ranges","bytes");
      let part;
      if (req.headers.range) {
        part = range(req.headers.range,info.size);
        if (!part) return res.writeHead(416,{"Content-Range":"bytes */"+info.size}).end();
        res.statusCode = 206;
        res.setHeader("Content-Range","bytes "+part.start+"-"+part.end+"/"+info.size);
      }
      res.setHeader("Content-Length",part ? part.end-part.start+1 : info.size);
      if (req.method === "HEAD") return res.end();
      pipeline(fs.createReadStream(file,part),res,err => {
        if (err && !res.destroyed) res.destroy(err);
      });
    });
  });
  site.listen(0,"127.0.0.1");
  await once(site,"listening");
  return {
    origin:"http://127.0.0.1:"+site.address().port+"/",
    close() { site.close(); site.closeAllConnections(); }
  };
};
