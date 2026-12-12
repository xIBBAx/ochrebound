// Ishia's loader and the settings, checked on the real page in real Chrome (4 Dec 2026, owner: "changing ONE option must
// never freeze or break the Shadow Ishia spinner"; "toggling Reduce Motion back off must resume her at once, no reload").
//   NODE_PATH=<dir with playwright-core> node tools/web/loader_check.cjs URL OUTDIR
// (D:\ochrebound-tools\winnode has playwright-core; Chrome is the installed one, headed: the street needs the GPU)
// A fresh profile. In order, each step PASS or FAIL with what was seen (OUTDIR/loader_check.json), exit 1 on any FAIL:
//   1 the title: no host of hers display:none, no page-wide calm class;
//   2 the Options spammed through every quality (Eco included) and every other domain: only their own domains' handlers
//     ran, Reduced Motion's never; she is not calm;
//   3 Reduced Motion on in the Options: every host calm; off again: none; then Eco saved;
//   4 WANDER, the film skipped, the gold cover: on Eco, every loop of hers running on its shared start time, sampled every
//     200 ms for the whole cover; the system's Reduced Motion switched on mid-cover: all paused, calm; off: all running
//     again on their time at once, no reload;
//   5 in the street: the stall loader armed, its loops running; a 1.2 s stall of the page shows it during the stall;
//   6 the keys on the game's canvas once the stall loader has gone (a tab switch is checked live with real keys);
//   7 WEBGL_lose_context: the loss cancelled (preventDefault: only a cancelled loss is restored), the card shown, the
//     stored picture never heavier than the saved one.
const { chromium } = require('playwright-core');
const fs = require('fs'), path = require('path'), os = require('os');
const [url, outDir] = process.argv.slice(2);
if (!url || !outDir) { console.error('usage: node loader_check.cjs URL OUTDIR'); process.exit(2); }
// the live site hides its console and its test switches from visitors (9 Dec 2026); this machine's test key (outside the
// repo, module ochre-qa on NODE_PATH) opens them. A local preview needs none. Without the key a live check would watch a
// silent console and pass for nothing, so it refuses to run.
let qa = null;
try { qa = require('ochre-qa'); } catch (e) { console.warn('loader_check: no test key on this machine (' + (e.code || e) + ')'); }
if (qa) qa.patch(chromium);
else if (!/^https?:\/\/(127\.0\.0\.1|localhost)[:/]/.test(url)) { console.error('loader_check: the live site needs the test key (module ochre-qa)'); process.exit(2); }
fs.mkdirSync(outDir, { recursive: true });
const results = [];
const check = (name, ok, seen) => { results.push({ name, ok: !!ok, seen }); console.log(`${ok ? 'PASS' : 'FAIL'} ${name}${ok ? '' : ' :: ' + JSON.stringify(seen).slice(0, 600)}`); };
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const waitEval = async (page, fn, timeout = 30000) => {
  const end = Date.now() + timeout;
  while (Date.now() < end) {
    if (await page.evaluate(fn)) return;
    await sleep(100);
  }
  throw new Error('waitEval timed out after ' + timeout + ' ms');
};

(async () => {
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'ochre-loader-check-'));
  const ctx = await chromium.launchPersistentContext(profile, {
    executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', headless: false, viewport: null,
    args: ['--start-maximized', '--autoplay-policy=no-user-gesture-required'],
  });
  const page = ctx.pages()[0] || await ctx.newPage();
  const errors = [];
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); });
  page.on('pageerror', (e) => errors.push('pageerror: ' + String(e).slice(0, 300)));
  const health = () => page.evaluate(() => window.ochreLoaderHealth());
  const stats = () => page.evaluate(() => window.ochreSettingsStats());
  const key = async (k, n = 1, gap = 40) => { for (let i = 0; i < n; i++) { await page.keyboard.press(k); await sleep(gap); } };

  // 1. the title
  await page.goto(url, { waitUntil: 'load', timeout: 180000 });
  await page.waitForSelector('#wander', { state: 'visible', timeout: 180000 });
  await sleep(3500);                                                   // the probe and the first apply (after the first paint)
  let h = await health();
  check('1 no host of hers is display:none', Object.values(h.hosts).every((x) => x.display !== 'none'), h.hosts);
  check('1 no page-wide calm class', !(await page.evaluate(() => document.documentElement.classList.contains('still'))), null);

  // 2. the Options spammed: every quality, then every other domain's rows (not Reduced Motion)
  const s0 = await stats();
  await page.click('#opts'); await sleep(700);
  await key('ArrowRight', 15, 25);                                     // Quality: Auto, Eco, Laptop Cool, Balanced, High, round again (spam)
  await key('ArrowDown'); await key('ArrowRight', 4, 25);              // Frame Cap
  await key('ArrowDown'); await key('ArrowRight', 3, 25);              // Resolution
  await key('e'); await sleep(300);                                    // Display & Sound (E turns the leaf; Tab walks the page's focus)
  await key('ArrowDown', 2); await key('ArrowRight', 2, 25);           // into the rows at Window, then UI Size
  await key('ArrowDown'); await key('ArrowLeft', 2, 25);               // Volume
  await key('ArrowDown', 2); await key('ArrowRight', 2, 25);           // Hour of Day
  await sleep(400);
  const s1 = await stats(); h = await health();
  const ran = (d) => s1.runs[d] - s0.runs[d];
  check('2 graphics, hud, audio and world handlers ran for their own rows', ran('graphics') > 0 && ran('hud') > 0 && ran('audio') > 0 && ran('world') > 0, { s0, s1 });
  check('2 Reduced Motion\'s handler never ran for them', ran('accessibility') === 0, { s0, s1 });
  check('2 she is not calm after every quality (Eco included)', !h.calm && Object.values(h.hosts).every((x) => !x.calm), { calm: h.calm });

  // 3. Reduced Motion on and off in the Options (row 7 of Display & Sound), then Eco saved
  await key('ArrowDown', 2); await key('ArrowRight'); await sleep(300);
  h = await health();
  check('3 Reduced Motion on: every host calm', h.calm && Object.values(h.hosts).every((x) => x.calm), { calm: h.calm, hosts: Object.fromEntries(Object.entries(h.hosts).map(([n, x]) => [n, x.calm])) });
  await key('ArrowRight'); await sleep(300);
  h = await health();
  check('3 Reduced Motion off: no host calm', !h.calm && Object.values(h.hosts).every((x) => !x.calm), { calm: h.calm });
  await key('q'); await sleep(300); await key('ArrowDown');            // back to Performance, into the rows at Quality
  for (let i = 0; i < 6; i++) {                                        // Quality to Eco
    const v = await page.evaluate(() => { const r = document.querySelector('#rows > *'); return r ? r.textContent : ''; });
    if (/Eco/.test(v) && !/Auto/.test(v)) break;
    await key('ArrowRight'); await sleep(120);
  }
  await key('Escape'); await sleep(300); await key('Enter'); await sleep(2600);   // Save (asked once), then two seconds drawn without losing the device
  const stored = await page.evaluate(() => JSON.parse(localStorage.getItem('ochre.options') || 'null'));
  check('3 Eco saved and kept after two seconds drawn without losing the device', stored && stored.quality === 0, stored);

  // 4. WANDER, the film skipped, the cover on Eco
  await page.click('#wander');
  await waitEval(page, () => { const v = document.getElementById('vid'); return !!(v && !v.paused && v.currentTime > 0.3); }, 120000);
  await sleep(800); await key('Escape');
  await waitEval(page, () => document.getElementById('gold').classList.contains('wait'), 30000);
  const samples = []; let toggled = 0, calmSeen = null, resumeSeen = null;
  const t0 = Date.now();
  while (Date.now() - t0 < 600000) {
    h = await health();
    const wait = await page.evaluate(() => document.getElementById('gold').classList.contains('wait'));
    if (!wait) break;
    const loops = h.hosts.gold.loops, want = (l) => (/^tk-/.test(l.name) && h.tricksStart != null ? h.tricksStart : h.epoch);
    const bad = loops.filter((l) => l.state !== 'running' || Math.abs(l.start - want(l)) > 1);
    samples.push({ t: Date.now() - t0, n: loops.length, bad: bad.length, calm: h.calm, badNames: bad.slice(0, 4).map((l) => l.name + ':' + l.state) });
    if (toggled === 0 && samples.length >= 5) {
      await page.emulateMedia({ reducedMotion: 'reduce' }); await sleep(250);
      const c = await health(); calmSeen = { calm: c.calm, paused: c.hosts.gold.loops.filter((l) => l.state === 'paused').length, n: c.hosts.gold.loops.length };
      await page.emulateMedia({ reducedMotion: 'no-preference' }); await sleep(250);
      const r = await health(); const wantR = (l) => (/^tk-/.test(l.name) && r.tricksStart != null ? r.tricksStart : r.epoch);
      resumeSeen = { calm: r.calm, n: r.hosts.gold.loops.length, off: r.hosts.gold.loops.filter((l) => l.state !== 'running' || Math.abs(l.start - wantR(l)) > 1).map((l) => l.name + ':' + l.state) };
      toggled = 1; continue;
    }
    await sleep(200);
  }
  const live = samples.filter((x) => !x.calm);
  check('4 the cover on Eco: every loop running on its time, every 200 ms', live.length > 3 && live.every((x) => x.bad === 0 && x.n >= 10), { samples: samples.slice(0, 40), count: samples.length });
  check('4 the system\'s Reduced Motion mid-cover: calm, all paused', calmSeen && calmSeen.calm && calmSeen.paused === calmSeen.n && calmSeen.n > 0, calmSeen);
  check('4 off again: all running on their time at once (no reload)', resumeSeen && !resumeSeen.calm && resumeSeen.off.length === 0 && resumeSeen.n > 0, resumeSeen);

  // 5. in the street: the stall loader armed, and a real stall shows it
  await sleep(2500);
  h = await health();
  check('5 the stall loader armed in the street, its loops running', h.live.pause && h.hosts.pause.loops.length > 0 && h.hosts.pause.loops.every((l) => l.state === 'running'), h.hosts.pause);
  // (inside one task the document timeline does not move, so what the stall showed is read after it: the page's own
  // dead-man switch marks her shown, "block", once its compositor fade has run past its delay DURING the stall)
  await page.evaluate(() => { const t = performance.now(); while (performance.now() - t < 1200) { /* the page stalls */ } });
  const stall = await page.evaluate(() => new Promise((r) => setTimeout(() => r({ block: document.getElementById('pause').classList.contains('block'), opacity: +getComputedStyle(document.getElementById('pause')).opacity }), 150)));
  check('5 a 1.2 s stall shows her during the stall', stall.block && stall.opacity > 0.8, stall);
  await sleep(1500);

  // 6. the keys on the game's canvas after the stall loader has gone. (A tab switch is NOT done here: Playwright keeps a
  // background page "visible" and "focused" (focus emulation, --disable-backgrounding-occluded-windows), so it cannot
  // stand for a player's switch; that one is checked live with real keystrokes, Ctrl+T / Ctrl+W, 4 Dec 2026.)
  await sleep(800);
  const focus = await page.evaluate(() => document.activeElement && document.activeElement.id);
  check('6 the keys are on the game\'s canvas', focus === 'cv', { focus });

  // 7. the graphics device lost
  const before = await page.evaluate(() => JSON.parse(localStorage.getItem('ochre.options') || 'null'));
  const lost = await page.evaluate(async () => {
    const cv = document.getElementById('cv'); let prevented = null;
    cv.addEventListener('webglcontextlost', (e) => { prevented = e.defaultPrevented; });   // after the page's own listener
    const gl = cv.getContext('webgl2') || cv.getContext('webgl'); const ext = gl && gl.getExtension('WEBGL_lose_context');
    if (!ext) return { ext: false };
    ext.loseContext(); await new Promise((r) => setTimeout(r, 600));
    return { ext: true, prevented, card: !document.getElementById('lost').hidden, stored: JSON.parse(localStorage.getItem('ochre.options') || 'null') };
  });
  check('7 the loss is cancelled (preventDefault) and the card shown', lost.ext && lost.prevented === true && lost.card, lost);
  check('7 the stored picture is never heavier than the saved one', lost.stored && before && (lost.stored.quality === -1 ? before.quality === -1 : lost.stored.quality <= Math.max(0, before.quality)), { before, after: lost.stored });

  check('no page errors', errors.length === 0, errors.slice(0, 10));
  fs.writeFileSync(path.join(outDir, 'loader_check.json'), JSON.stringify({ url, at: new Date().toISOString(), results, errors }, null, 1));
  await ctx.close();
  const failed = results.filter((r) => !r.ok).length;
  console.log(`${results.length - failed}/${results.length} passed`);
  process.exit(failed ? 1 : 0);
})().catch((e) => { console.error('loader_check failed to run: ' + (e && e.stack || e)); process.exit(2); });
