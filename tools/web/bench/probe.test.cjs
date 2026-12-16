'use strict';
// Synthetic fixture tests ONLY. These are not Ochrebound performance observations.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const source = fs.readFileSync(path.join(__dirname,'boot-probe.js'),'utf8');
async function fixture({natural=true, support=true, hidden=false, quality=3}={}) {
  const listeners = new Map(), timeline = [], cacheEntries = {};
  const document = {
    visibilityState:'visible',
    addEventListener(type,fn) { (listeners.get(type) || (listeners.set(type,[]),listeners.get(type))).push(fn); }
  };
  let t=0, now=()=>t, emit=(type,event)=>listeners.get(type)?.forEach(fn=>fn(event));
  let callback;
  class PO {
    static supportedEntryTypes = support ? ['longtask'] : [];
    constructor(fn) { callback=fn; }
    observe() {}
    takeRecords() { return []; }
    disconnect() {}
  }
  const context = {
    document, performance: {
      now, getEntriesByType: k=>k==='mark'?timeline:[], getEntriesByName:n=>timeline.filter(m=>m.name===n),
      setResourceTimingBufferSize(){}
    }, PerformanceObserver:PO,
    localStorage:{getItem(k) {return k==='ochre.options'?JSON.stringify({quality}):null;}},
    caches: {keys:async()=>Object.keys(cacheEntries),open:async k=>({keys:async()=>cacheEntries[k].map(url=>({url}))})},
    navigator:{userAgent:'SYNTHETIC',platform:'test'},
    location:{origin:'https://example.invalid',pathname:'/'}, innerWidth:1280, innerHeight:720,devicePixelRatio:1,
    requestAnimationFrame:()=>1,cancelAnimationFrame:()=>{},URL,
    ochreBootReport:()=>({build:'fixture',marks:{},worstStall:0,stalls:[]})
  };
  context.window=context;
  vm.createContext(context);
  vm.runInContext(source,context);
  await context.obBench.arm();
  t=100;
  emit('click',{target:{closest:()=>true}});
  timeline.push({name:'ochre:wander',startTime:t});
  if (hidden) {t=150;document.visibilityState='hidden';emit('visibilitychange',{});}
  t=1000;
  if (natural) emit('ended',{target:{id:'vid',currentTime:60,duration:60,currentSrc:'https://example.invalid/movie.mp4',error:null}});
  timeline.push({name:'ochre:film-end',startTime:t});
  if (support) callback({getEntries:()=>[{startTime:200,duration:120},{startTime:1100,duration:80},{startTime:3500,duration:999}]});
  t=3000;
  timeline.push({name:'ochre:playable',startTime:t});
  cacheEntries['ochrebound-build-fixture']=['https://example.invalid/Build/asset'];
  return context.obBench.finish();
}
(async()=>{
  const a=await fixture();
  assert.equal(a.valid,true);
  assert.equal(a.metrics.postFilmWaitMs,2000);
  assert.equal(a.metrics.longestLongTaskMs,120);
  assert.equal(a.metrics.postFilmLongestLongTaskMs,80);
  assert.equal(a.metrics.waitDeltaFromChromeColdMs,-760);
  assert.equal(a.metrics.stallDeltaFromChromeColdMs,-60);
  const b=await fixture({support:false});
  assert.equal(b.valid,true);
  assert.equal(b.metrics.longestLongTaskMs,null);
  assert.equal(b.metrics.stallDeltaFromChromeColdMs,null);
  assert.equal((await fixture({natural:false})).valid,false);
  assert.equal((await fixture({hidden:true})).valid,false);
  assert.equal((await fixture({quality:0})).valid,false);
  process.stdout.write('PASS: synthetic marks, unsupported Long Tasks, skip/error, visibility, and quality gates\n');
})().catch(e=>{console.error(e);process.exitCode=1});
