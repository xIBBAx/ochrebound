// NODE_PATH=<directory with playwright-core> node tools/web/title_check.cjs http://127.0.0.1:PORT OUT [normal|reduce|mute|off]
// A fresh, isolated Playwright Chromium. Drive the actual release through the player-facing controls.
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const [address, out, mode = 'normal'] = process.argv.slice(2);
const url = new URL(address);
assert.ok(['localhost', '127.0.0.1', '[::1]'].includes(url.hostname), 'Use a local WebGL build');
assert.ok(['normal', 'reduce', 'mute', 'off'].includes(mode));
fs.mkdirSync(out, { recursive: true });

function observe(mode) {
  const options = { schema_version: 2, quality: 2, sun_hour: 0, master: mode === 'mute' ? 0 : 1 };
  if (mode === 'off') options.soundtrack = 2;
  localStorage.setItem('ochre.options', JSON.stringify(options));
  const log = window.titleProof = { hits: [], states: [], sizes: [], csp: [] };
  document.addEventListener('securitypolicyviolation', e => log.csp.push(e.effectiveDirective));
  new MutationObserver(changes => {
    for (const m of changes) if (m.target.id === 'title')
      log.states.push([performance.now(), m.target.dataset.state]);
  }).observe(document, { subtree: true, attributes: true, attributeFilter: ['data-state'] });

  new MutationObserver(changes => {
    if (changes.some(m => m.target.id === 'cv')) {
      const canvas = document.getElementById('cv');
      log.sizes.push([performance.now(), canvas.width, canvas.height]);
    }
  }).observe(document, { subtree: true, attributes: true, attributeFilter: ['width', 'height'] });

  // Read the player’s real source and gain nodes. The audio graph and the unlock policy stay intact.
  const gains = new WeakMap(), filters = new WeakMap();
  const connect = AudioNode.prototype.connect, start = AudioBufferSourceNode.prototype.start;
  AudioNode.prototype.connect = function(node, ...rest) {
    if (this instanceof AudioBufferSourceNode && node instanceof GainNode) gains.set(this, node);
    if (this instanceof GainNode && node instanceof BiquadFilterNode) filters.set(this, node);
    return connect.call(this, node, ...rest);
  };
  // The seven recorded contacts share one bank. Only measure the slice
  // submitted to the audio graph, on both channels, at the decoded rate.
  const bank = new WeakMap();
  const decode = BaseAudioContext.prototype.decodeAudioData;
  BaseAudioContext.prototype.decodeAudioData = function(...args) {
    const result = decode.apply(this, args);
    result.then(buffer => {
      if (buffer.numberOfChannels !== 2 || Math.abs(buffer.duration - 4.51) > .001) return;
      const levels = new Map();
      for (const [at, seconds] of [[.04, 1.08], [1.20, .43], [1.72, 1.02], [2.82, .34],
        [3.24, .72], [4.04, .215], [4.34, .089]]) {
        let peak = 0;
        for (let c = 0; c < 2; c++) {
          const data = buffer.getChannelData(c);
          const first = Math.round(at * buffer.sampleRate), count = Math.round(seconds * buffer.sampleRate);
          for (const v of data.subarray(first, first + count)) peak = Math.max(peak, Math.abs(v));
        }
        levels.set(at, { seconds, peak });
      }
      bank.set(buffer, levels);
    }, () => { log.decodeErrors++; });
    return result;
  };
  log.decodeErrors = 0;
  AudioBufferSourceNode.prototype.start = function(...rest) {
    const buffer = this.buffer;
    const recorded = bank.get(buffer);
    if (recorded || [.075, .32].some(s => Math.abs(s - buffer?.duration) < .0005)) {
      const duration = recorded ? rest[2] : buffer.duration;
      const gain = gains.get(this);
      const slice = recorded?.get(rest[1]);
      let peak = slice?.peak || 0;
      if (!recorded) for (const v of buffer.getChannelData(0)) peak = Math.max(peak, Math.abs(v));
      log.hits.push({ time: performance.now(), duration, rate: this.playbackRate.value,
        offset: rest[1], recorded: Boolean(recorded), lengthMatches: !recorded || slice?.seconds === duration,
        db: 20 * Math.log10(peak * gain.gain.value), hz: filters.get(gain)?.frequency.value, context: this.context.state });
    }
    return start.apply(this, rest);
  };
}

async function check() {
  const result = { mode, errors: [], interruptedReads: [], passed: false };
  const browser = await chromium.launch({ headless: true, channel: 'chromium',
    args: ['--enable-gpu', '--enable-webgl', ...(process.platform === 'win32' ? ['--use-angle=d3d11'] : [])] });
  try {
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 },
      reducedMotion: mode === 'reduce' ? 'reduce' : 'no-preference' });
    page.on('console', m => {
      if (m.type() === 'error' || /exception:|not delivered/i.test(m.text())) result.errors.push(m.text().slice(0, 240));
    });
    page.on('pageerror', e => result.errors.push(e.message));
    const statuses = new WeakMap();
    page.on('response', r => {
      statuses.set(r.request(), r.status());
      if (r.status() >= 400) result.errors.push([r.url(), r.status()]);
    });
    page.on('requestfailed', r => result.interruptedReads.push({
      url: r.url().slice(0, 180), type: r.resourceType(), status: statuses.get(r), reason: r.failure().errorText
    }));
    const state = (value, timeout = 6000) =>
      page.locator('#title[data-state="' + value + '"]').waitFor({ state: 'attached', timeout });
    const focus = id => page.locator('#' + id + ':focus').waitFor({ timeout: 5000 });
    const key = k => page.keyboard.press(k);
    const capture = name => page.screenshot({ path: path.join(out, name + '.png') });
    await page.addInitScript(observe, mode);
    assert.equal((await page.goto(url.href, { waitUntil: 'domcontentloaded' })).status(), 200);
    const marker = 'Local title console check';
    await Promise.all([
      page.waitForEvent('console', { predicate: message => message.text() === marker, timeout: 2500 }),
      page.evaluate(text => console.info(text), marker)
    ]);
    result.consoleVerified = true;
    assert.equal(await page.locator('#title #thread[role=progressbar]').count(), 1, 'Missing live title bridge');
    await page.locator('#title.ready, #lost:not([hidden])').waitFor({ timeout: 120000 });
    assert.ok(await page.locator('#title.ready').count(), JSON.stringify(result.errors));
    await page.waitForTimeout(1900);
    await state('Idle');
    await capture('idle');
    assert.equal(await page.title(), 'Ochrebound');
    const [wanderInk, archInk] = await page.locator('#wander').evaluate(el => [
      getComputedStyle(el.querySelector('.w')).color,
      getComputedStyle(el.querySelector('#marginal .press-cut path')).fill
    ]);
    assert.equal(archInk, wanderInk, 'The Wander arch should use the selected label ink');
    for (const control of await page.locator('#foot-l :is(a,button)').all()) {
      await control.hover();
      const decoration = await control.evaluate(el => [
        getComputedStyle(el).textDecorationLine, getComputedStyle(el, '::before').textDecorationLine,
        getComputedStyle(el, '::after').content, getComputedStyle(el.querySelector('span')).textDecorationLine
      ]);
      assert.deepEqual(decoration, ['none', 'none', 'none', 'none'], 'Footer label or separator gained a line');
    }
    const seal = page.locator('#foot-l [data-print="about"]');
    await seal.hover();
    const [arch, sun] = await seal.evaluate(el => [
      getComputedStyle(el.querySelector('.press-cut path')).fill,
      getComputedStyle(el.querySelector('.press-cut circle')).fill
    ]);
    assert.notEqual(arch, sun, 'The aqueduct and sun must keep distinct inks on hover');
    await page.locator('#sound').hover();
    await state('Hover');
    assert.equal(await page.evaluate(() => titleProof.hits.length), 0, 'Sound before first gesture');
    await page.mouse.click(1050, 510);
    for (const id of ['wander', 'sound', 'opts', 'chapter']) {
      await page.locator('#' + id).hover();
      await page.waitForTimeout(160);
    }
    const chapter = await page.locator('#chapter').boundingBox();
    await page.mouse.click(chapter.x + 32, chapter.y + 24);
    assert.match(await page.locator('#note').textContent(), /Wander/);
    for (const [press, id] of [['Escape', 'wander'], ['Tab', 'chapter'], ['Shift+Tab', 'wander'],
      ['ArrowDown', 'chapter'], ['ArrowDown', 'sound'], ['ArrowDown', 'opts']]) {
      await key(press);
      await focus(id);
    }
    await key('Enter');
    await state('Options');
    await page.locator('#ledger').waitFor();
    await key('Escape');
    await focus('opts');
    await key('ArrowUp');
    await focus('sound');
    await key('Enter');
    await state('Folio');
    await focus('cv');
    assert.equal(await page.locator('#title[hidden]:not(.filing)').count(), 1);
    await page.waitForTimeout(1500);
    await key('Escape');
    await focus('sound');
    await page.locator('#title.ready:not(.filing) #sound:focus-visible > .w').waitFor({ timeout: 5000 });
    assert.equal(await page.locator('#game.framed').count(), 1, 'Folio did not restore the title lens');
    await page.mouse.move(1120, 520, { steps: 8 });
    if (mode === 'normal') {
      await state('Attract', 27000);
      result.attractMs = await page.evaluate(() => performance.now() - ochreWindow.last);
      assert.ok(result.attractMs >= 20000 && result.attractMs < 25000);
      await capture('attract');
      await page.mouse.move(1121, 520);
      await page.waitForTimeout(180);
      assert.equal(await page.locator('#title').getAttribute('data-state'), 'Attract');
      await page.mouse.move(1125, 520);
      await state('Idle', 1200);
    } else if (mode === 'reduce') {
      await page.waitForTimeout(23500);
      assert.ok(await page.evaluate(() => ochreWindow.calm && !titleProof.states.some(([, s]) => s === 'Attract')));
    }
    await page.locator('#wander').click();
    await state('TransitionOut');
    await state('Wander');
    await focus('cv');
    await page.keyboard.down('d');
    await page.waitForTimeout(1200);
    await page.keyboard.up('d');
    await capture('street');
    Object.assign(result, await page.evaluate(() => ({ ...titleProof, marks: ochreBootReport().marks })));
    const { marks, hits } = result;
    result.transitionMs = marks.playable - marks.wander;
    assert.ok(marks['first-frame'] <= marks['menu-ready'] && marks['folio-ready'] < marks.wander);
    assert.deepEqual(result.sizes.filter(([t]) => t >= marks.wander), [], 'Canvas reallocated during the zoom');
    assert.ok(result.transitionMs >= 1200 && result.transitionMs <= 1800);
    if (mode === 'mute' || mode === 'off') assert.equal(hits.length, 0);
    else {
      assert.ok(hits.filter(h => h.duration > .1).length >= 3);
      assert.equal(result.decodeErrors, 0);
      assert.ok(hits.every(h => h.recorded && h.lengthMatches), "unexpected cue or fallback");
      for (const offset of [.04, 1.2, 1.72, 2.82, 4.34])
        assert.ok(hits.some(h => h.offset === offset), "missing recorded cue " + offset);
      const taps = hits.filter(h => h.duration < .1);
      assert.ok(new Set(taps.map(h => h.rate)).size >= 4);
      assert.ok(new Set(taps.map(h => h.hz)).size >= 4);
      assert.ok(taps.every(h => h.hz >= 2550 && h.hz <= 2910));
      for (const hit of hits) {
        assert.ok(hit.rate >= .97 && hit.rate <= 1.03);
        assert.ok(Math.abs(hit.db - (hit.duration > .1 ? -14 : -16)) < .01);
      }
    }
    // Chromium cancels a local range read when a Unity video player changes loops.
    // Account for every event. A transport failure or an unanswered range fails the run.
    for (const { url: src, type, status, reason } of result.interruptedReads) {
      assert.deepEqual([new URL(src).protocol, new URL(src).origin, type, status, reason],
        ['blob:', url.origin, 'media', 206, 'net::ERR_ABORTED'], src);
    }
    assert.deepEqual(result.errors, []);
    assert.deepEqual(result.csp, []);
    result.passed = true;
    console.log(mode, result.transitionMs + ' ms', hits.length + ' contacts');
  } catch (e) {
    result.error = e.message;
    throw e;
  } finally {
    fs.writeFileSync(path.join(out, 'title-check.json'), JSON.stringify(result, null, 2));
    await browser.close();
  }
}
check().catch(e => { console.error(e.message); process.exitCode = 1; });
