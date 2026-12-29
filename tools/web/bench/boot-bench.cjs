'use strict';
// Usage: node boot-bench.cjs <chrome|webkit> <pair|seed|aged> <profile-dir> <output-dir> [URL]
const fs = require('node:fs');
const path = require('node:path');
const os = require('node:os');
const { chromium, webkit } = require('playwright');
const {cacheGate, settleAndClose, waitForBoot} = require('./runner-quality.cjs');
const [engine, mode, profileArg, outArg, urlArg] = process.argv.slice(2);
const url = urlArg || 'https://ochrebound.ibrahimsultan.com/';
const target = new URL(url);
if (!['chrome','webkit'].includes(engine) || !['pair','seed','aged'].includes(mode) || !profileArg || !outArg)
  throw Error('usage: node boot-bench.cjs <chrome|webkit> <pair|seed|aged> <profile-dir> <output-dir> [URL]');
const profile = path.resolve(profileArg), out = path.resolve(outArg);
const stateFile = profile + '.seed.json';
if (out === profile || out.startsWith(profile + path.sep)) throw Error('Output must be outside browser profile');
const ageMs = 7 * 24 * 3600 * 1000;
let seed = null;
if (mode === 'aged') {
  seed = JSON.parse(fs.readFileSync(stateFile,'utf8'));
  if (seed.engine !== engine || seed.url !== url || seed.status !== 'seeded')
    throw Error('Seed mismatch/already consumed; use a dedicated unvisited seeded profile');
  if (!fs.existsSync(profile)) throw Error('Seed profile missing');
  if (Date.now() - Date.parse(seed.closedAt) < ageMs) throw Error('Not yet 168 hours since seed closed');
} else {
  if (fs.existsSync(profile) || fs.existsSync(stateFile)) throw Error('Use a new dedicated profile directory');
}
fs.mkdirSync(out,{recursive:true});
const file = n => path.join(out,n + '.json');
const noClobber = (p,data) => fs.writeFileSync(p,JSON.stringify(data,null,2)+'\n',{flag:'wx'});
const common = { engine: engine === 'chrome' ? 'Google Chrome (Playwright channel)' : 'Playwright WebKit (not Safari)',
  mode, profile, url, host: { os: os.type(), release: os.release(), arch: os.arch(), cpu: os.cpus()[0]?.model,
    ramBytes: os.totalmem(), node: process.version }, playwright: require('playwright/package.json').version };
const softwareRunner = process.env.OCHRE_CI_SOFTWARE === '1';
const chromeExecutable = process.env.OCHRE_CHROME_EXECUTABLE;
const hostedWindowsBootPhases = engine === 'chrome' && process.platform === 'win32' &&
  process.env.GITHUB_ACTIONS === 'true' && process.env.OCHRE_CI_WINDOWS_BOOT_PHASES === '1';
const bootLimits = hostedWindowsBootPhases
  ? {filmMs:720000, postFilmMs:240000, totalMs:960000}
  : {totalMs:600000};
common.execution = { headed: true, softwareRunner, hostedWindowsBootPhases, chromeExecutableOverride: Boolean(chromeExecutable) };
let ctx;
async function visit(label, pairedColdBuild = null) {
  const visitStarted = Date.now();
  const page = await ctx.newPage();
  await page.bringToFront();
  const pageErrors = [], failures = [], responses = [], appWarnings = [];
  let pageCrashed = false;
  page.on('crash', () => {pageCrashed = true;});
  page.on('console', m => {
    if (['warning','error'].includes(m.type()) && /^Ochrebound:/.test(m.text()))
      appWarnings.push({atMs:Date.now()-visitStarted,text:m.text()});
  });
  page.on('pageerror', e => pageErrors.push(String(e)));
  page.on('requestfailed', r => failures.push({url:r.url(),reason:r.failure()?.errorText}));
  page.on('response', r => {
    if (r.url().startsWith(target.origin + '/')) {
      const h = r.headers();
      responses.push({url:r.url(),status:r.status(),encoding:h['content-encoding']??null,
        cfCacheStatus:h['cf-cache-status']??null, age:h.age??null, cacheControl:h['cache-control']??null,
        atMs:Date.now()-visitStarted, requestRange:r.request().headers().range??null,
        contentRange:h['content-range']??null, contentLength:h['content-length']??null});
    }
  });
  let result;
  const bootWait = {};
  try {
    await page.goto(url,{waitUntil:'load',timeout:180000});
    await page.locator('#wander').waitFor({state:'visible',timeout:30000});
    await page.waitForTimeout(3500);
    // Direct evaluation does not inject an external script or change network requests.
    await page.evaluate(fs.readFileSync(path.join(__dirname,'boot-probe.js'),'utf8'));
    await page.evaluate(() => window.obBench.arm());
    await page.locator('#wander').click({timeout:30000});
    // Do not skip film, alter media playback rate, disable cache, use routing, or poll at high frequency.
    await waitForBoot((mark, timeout) => page.waitForFunction(name =>
      performance.getEntriesByName('ochre:' + name).length > 0, mark, {polling:500,timeout}), bootLimits, bootWait);
    await page.waitForTimeout(300); // allow final PerformanceObserver delivery; filtered by playable mark
    result = await page.evaluate(() => window.obBench.finish());
  } catch (e) {
    let partial = null;
    try { partial = await page.evaluate(() => window.obBench?.finish()); } catch {}
    result = {...partial, valid:false, error:pageCrashed ? 'Browser page crashed: '+String(e) : String(e)};
  }
  try {
    result.storageBeforeConfiguration = await page.evaluate(() => window.__obInitialStorage ?? null);
  } catch {}
  if (result.valid) {
    const cacheReasons = cacheGate(label, result, pairedColdBuild);
    if (cacheReasons.length) result = {...result,valid:false,invalidReasons:[...result.invalidReasons,...cacheReasons]};
  }
  result = {...common, label, measuredAt:new Date().toISOString(), seedClosedAt:seed?.closedAt??null,
    ageHours:seed ? (visitStarted-Date.parse(seed.closedAt))/3600000 : null,
    seedBuild:seed?.build??null, seedUrls:seed?.urls??null, result, pageCrashed, bootWait, pageErrors, appWarnings, failures, responses};
  noClobber(file(label),result);
  const r = result.result;
  process.stdout.write(JSON.stringify({label,valid:r.valid,build:r.before?.build,metrics:r.metrics,
    invalidReasons:r.invalidReasons,error:r.error,bootWait,seedBuild:result.seedBuild})+'\n');
  // Allow ordinary post-boot resources to settle a fixed period before closing the page.
  await settleAndClose(page, r.valid, pageCrashed);
  return r;
}

(async () => {
  if (mode === 'aged') {
    // Consume BEFORE opening the browser: a failed/retried run is no longer an untouched visit.
    fs.writeFileSync(stateFile, JSON.stringify({...seed,status:'consumed',consumedAt:new Date().toISOString()},null,2));
  }
  ctx = await (engine === 'chrome' ? chromium : webkit).launchPersistentContext(profile,{
    ...(engine === 'chrome' ? {
      ...(chromeExecutable ? {executablePath:chromeExecutable} : {channel:'chrome'}),
      ...(softwareRunner ? {args:['--enable-unsafe-swiftshader']} : {})
    } : {}),
    headless:false, viewport:{width:1280,height:720}, deviceScaleFactor:1,
    reducedMotion:'no-preference'
  });
  common.browserVersion = ctx.browser()?.version() ?? null;
  await ctx.addInitScript(({origin}) => {
    if (location.origin !== origin || window.top !== window) return;
    try {
      const raw = localStorage.getItem('ochre.options');
      const film = localStorage.getItem('ochre.film');
      window.__obInitialStorage = {optionsPresent:raw!==null,filmPreference:film};
      let options = {};
      try { options = JSON.parse(raw || '{}') || {}; } catch {}
      // Record pre-existing storage before standardizing only settings required for this experiment.
      if (options.quality !== 3 || options.schema_version !== 2) {
        localStorage.setItem('ochre.options',JSON.stringify({...options,schema_version:2,quality:3,gpu:''}));
      }
      if (film === 'skip') localStorage.setItem('ochre.film','play');
    } catch(e) { window.__obInitialStorage = {error:String(e)}; }
  },{origin:target.origin});
  // Keep an empty anchor window so closing the measured tab cannot end the browser.
  if (!ctx.pages().some(p => p.url() === "about:blank")) throw Error("Expected an empty dedicated profile startup page");
  let r;
  try {
    if (mode === 'pair') {
      const cold = await visit('cold');
      if (!cold.valid) throw Error('Cold run invalid; do not classify a subsequent visit as warm');
      r = await visit('warm', cold.after?.build);
    } else {
      r = await visit(mode);
    }
  } finally {
    await ctx.close(); ctx = null;
  }
  if (mode === 'seed' && r.valid) {
    const name = 'ochrebound-build-' + r.after.build;
    const urls = r.after.cache.entries?.[name] || [];
    if (!urls.length) throw Error('Seed has no observed current-build cache entries; cannot claim an aged populated cache');
    noClobber(stateFile,{status:'seeded',engine,url,closedAt:new Date().toISOString(),build:r.after.build,urls,
      playwright:common.playwright});
  }
  if (!r?.valid) process.exitCode=1;
})().catch(async e => {
  console.error(e);
  // Preserve a diagnostic even if no browser launch or first navigation succeeded.
  const firstLabel = mode === 'pair' ? 'cold' : mode;
  if (!fs.existsSync(file(firstLabel))) {
    noClobber(file(firstLabel), {...common,label:firstLabel,measuredAt:new Date().toISOString(),
      result:{valid:false,invalidReasons:['benchmark setup failed'],error:String(e)}});
  }
  if (ctx) await ctx.close().catch(()=>{});
  process.exitCode=1;
});
