// NODE_PATH=<directory with playwright-core> node tools/web/programs_record.cjs http://127.0.0.1:PORT/ programs.json
// Writes down every shader program the engine links on a first visit to this packaged site: the title, its four views, the
// street, by day and by night, in the installed Chrome on the graphics card. Package the same build once more with
// `webgl_site.py --programs programs.json` and the page links them while it downloads (programs.js). Record again after
// every web build: the packaging refuses a list that belongs to another one.
const { chromium } = require('playwright-core');
const fs = require('node:fs'), os = require('node:os'), path = require('node:path');
const [address, file] = process.argv.slice(2), url = new URL(address);
if (!['localhost', '127.0.0.1', '[::1]'].includes(url.hostname) || !file) { console.error('Use a local packaged build and a file to write'); process.exit(2); }
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const listen = () => {
  const C = WebGL2RenderingContext.prototype, real = {}, extensions = window.programsExtensions = [], all = window.programsLinked = [], source = new WeakMap(), shaders = new WeakMap(), known = new WeakMap();
  for (const n of ['getExtension', 'shaderSource', 'attachShader', 'bindAttribLocation', 'transformFeedbackVaryings', 'linkProgram', 'getProgramParameter']) real[n] = C[n];
  const about = (p) => { let r = known.get(p); if (!r) known.set(p, r = { bind: [] }); return r; };
  C.getExtension = function (n) { const v = real.getExtension.call(this, n); if (v && this.canvas && this.canvas.id === 'cv' && !all.length && !extensions.includes(n)) extensions.push(n); return v; };
  C.shaderSource = function (s, text) { source.set(s, text); return real.shaderSource.call(this, s, text); };
  C.attachShader = function (p, s) { const l = shaders.get(p) || []; l.push(s); shaders.set(p, l); return real.attachShader.call(this, p, s); };
  C.bindAttribLocation = function (p, place, name) { about(p).bind.push([place, name]); return real.bindAttribLocation.call(this, p, place, name); };
  C.transformFeedbackVaryings = function (p, names, mode) { about(p).feed = [names, mode]; return real.transformFeedbackVaryings.call(this, p, names, mode); };
  C.linkProgram = function (p) {
    if (this.canvas && this.canvas.id === 'cv') { const r = about(p); r.cost = 0; r.text = (shaders.get(p) || []).map((s) => source.get(s) || ''); all.push(r); }
    return real.linkProgram.call(this, p);
  };
  C.getProgramParameter = function (p, n) { const from = performance.now(), v = real.getProgramParameter.call(this, p, n), r = known.get(p); if (r && r.cost !== undefined) r.cost += performance.now() - from; return v; };
};

(async () => {
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'ochre-programs-'));
  const context = await chromium.launchPersistentContext(profile, { channel: 'chrome', headless: true, viewport: { width: 1920, height: 1080 }, deviceScaleFactor: 1,
    args: ['--headless=new', '--enable-gpu', '--ignore-gpu-blocklist', '--force_high_performance_gpu', '--autoplay-policy=no-user-gesture-required', '--disable-renderer-backgrounding', '--disable-background-timer-throttling'] });
  const page = context.pages()[0] || await context.newPage(), found = new Map(); await page.addInitScript(listen);
  const until = async (fn, ms) => { for (const from = Date.now(); Date.now() - from < ms; await sleep(120)) { try { const v = await page.evaluate(fn); if (v) return v; } catch { /* the page is changing */ } } throw new Error('waited in vain for ' + fn); };
  const home = () => until(() => { const t = window.ochreTurn; return !document.getElementById('title').hidden && t && !t.turned && t.wanted <= 0; }, 20000);
  let build = '', extensions = [];
  for (const hour of [0, 4]) {
    await page.goto(new URL('robots.txt', url).href);
    await page.evaluate((h) => { localStorage.setItem('ochre.options', JSON.stringify({ schema_version: 2, sun_hour: h, hour_clock: 0 })); localStorage.setItem('ochrebound_teaser_last_seen_v1', JSON.stringify({ version: 1, lastSeenAt: Date.now() })); localStorage.setItem('ochre.taught', '1'); }, hour);
    await page.goto(url.href, { waitUntil: 'load', timeout: 180000 });
    await until(() => document.getElementById('title') && document.getElementById('title').classList.contains('ready'), 300000);
    await until(() => window.ochreTurn && window.ochreTurn.ready, 300000); await sleep(2500);
    for (const [word, back] of [['#chapter', '#chapters-back'], ['#opts'], ['#sound'], ['#opening']]) {
      await page.click(word, { force: true }); await sleep(3500); if (back) await page.click(back); else await page.keyboard.press('Escape');
      // the menu is back over that view; Escape on the menu looks back at the street
      await until(() => !document.getElementById('title').hidden && !window.ochreTurn.opened && !document.getElementById('words').inert, 20000); await sleep(1200); await page.keyboard.press('Escape'); await home(); await sleep(700);
    }
    await page.click('#wander'); await until(() => performance.getEntriesByName('ochre:playable').length > 0, 120000); await sleep(2500);
    await page.keyboard.down('ArrowRight'); await sleep(2500); await page.keyboard.up('ArrowRight'); await sleep(500);
    if (!build) build = await page.evaluate(async () => { for (const s of document.scripts) if (s.src.startsWith(location.origin)) { const m = /["']?build["']?\s*:\s*["']([0-9a-f]{12})["']/.exec(await (await fetch(s.src)).text()); if (m) return m[1]; } return ''; });
    extensions = await page.evaluate(() => window.programsExtensions);
    for (const r of await page.evaluate(() => window.programsLinked)) {
      const key = JSON.stringify([r.text, r.bind, r.feed]), was = found.get(key); r.cost = Math.round(Math.max(r.cost, was ? was.cost : 0)); if (was) was.cost = r.cost; else found.set(key, r);
    }
    console.log(`hour ${hour}: ${found.size} programs so far`);
  }
  await context.close(); fs.rmSync(profile, { recursive: true, force: true });
  if (!build) throw new Error('the page does not say which build it is');
  const programs = [...found.values()]; fs.writeFileSync(file, JSON.stringify({ build, extensions, programs }));
  console.log(`build ${build}: ${programs.length} programs, ${extensions.length} extensions, the engine waited ${programs.reduce((a, r) => a + r.cost, 0)} ms for them; written to ${file}`);
})().catch((e) => { console.error(e); process.exit(1); });
