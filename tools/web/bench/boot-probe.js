// Paste this entire file into Safari's Web Inspector console before clicking Wander.
// Also loaded by boot-bench.cjs. Requires the page's existing public boot marks.
(() => {
  'use strict';
  if (window.obBench) throw Error('Probe already installed; use a fresh document');
  const now = () => performance.now();
  const p = { installedAt: now(), visibility: [], film: [], gaps: [], raf: 0 };
  const opt = () => {
    try { return JSON.parse(localStorage.getItem('ochre.options') || 'null'); }
    catch { return null; }
  };
  const filmPref = () => {
    try { return localStorage.getItem('ochre.film'); } catch { return null; }
  };
  const report = () => typeof window.ochreBootReport === 'function' ? window.ochreBootReport() : null;
  const marks = () => Object.fromEntries(performance.getEntriesByType('mark')
    .filter(e => e.name.startsWith('ochre:')).map(e => [e.name.slice(6), e.startTime]));
  const cacheSnapshot = async () => {
    try {
      if (!('caches' in window)) return { available: false, entries: null };
      const names = (await caches.keys()).filter(x => x.startsWith('ochrebound-build-'));
      const entries = {};
      // Open only caches already listed; never open/create the current build just to measure it.
      for (const name of names) entries[name] = (await (await caches.open(name)).keys()).map(r => r.url).sort();
      return { available: true, entries };
    } catch (e) { return { available: false, entries: null, error: String(e) }; }
  };
  const snapshot = async () => {
    const r = report();
    return { at: new Date().toISOString(), build: r?.build ?? null,
      cache: await cacheSnapshot(), options: opt(), filmPreference: filmPref() };
  };
  const support = window.PerformanceObserver?.supportedEntryTypes || [];
  const observedTasks = [];
  let observer, taskSupported = false;
  if (support.includes('longtask')) {
    try {
      observer = new PerformanceObserver(list => observedTasks.push(...list.getEntries().map(e => [e.startTime, e.duration])));
      observer.observe({ type: 'longtask', buffered: true });
      taskSupported = true;
    } catch { /* unavailable is not zero */ }
  }
  performance.setResourceTimingBufferSize?.(5000);
  document.addEventListener('visibilitychange', () => p.visibility.push([now(), document.visibilityState]));
  const filmEvents = ['playing', 'waiting', 'stalled', 'ended', 'error', 'pause'];
  for (const type of filmEvents) document.addEventListener(type, e => {
    const v = e.target;
    if (v.id !== 'vid') return;
    p.film.push({ type, at: now(), currentTime: v.currentTime,
      duration: Number.isFinite(v.duration) ? v.duration : null,
      source: v.currentSrc.startsWith('blob:') ? 'blob/MSE' : v.currentSrc,
      error: v.error?.code ?? null });
  }, true);
  let last = null;
  const frame = t => {
    if (last !== null) p.gaps.push([last, t]);
    last = t;
    if (!performance.getEntriesByName('ochre:playable').length) p.raf = requestAnimationFrame(frame);
  };
  // Start immediately before the app's Wander click listener, not during idle title time.
  document.addEventListener('click', e => {
    if (p.clickAt == null && e.target.closest?.('#wander')) {
      p.clickAt = now();
      p.initialVisibility = document.visibilityState;
      p.raf = requestAnimationFrame(frame);
    }
  }, true);
  let before;
  async function arm() {
    if (before) throw Error('Already armed');
    if (marks().wander != null || p.clickAt != null) throw Error('Arm before clicking Wander');
    if (!report()) throw Error('ochreBootReport() missing: verify deployed build');
    before = await snapshot();
    return before;
  }
  async function finish() {
    if (!before) throw Error('Run await obBench.arm() before clicking');
    cancelAnimationFrame(p.raf);
    if (observer) {
      observedTasks.push(...observer.takeRecords().map(e => [e.startTime, e.duration]));
      observer.disconnect();
    }
    const r = report(), m = marks();
    const a = m.wander, b = m['film-end'], z = m.playable;
    const validMarks = [a,b,z].every(Number.isFinite) && a <= b && b <= z;
    const natural = p.film.find(e => e.type === 'ended' && e.at >= a && e.at <= b + 100 &&
      Number.isFinite(e.duration) && e.duration > 0 && e.currentTime >= e.duration - 0.5);
    const hidden = p.initialVisibility !== 'visible' ||
      p.visibility.some(([t,s]) => t >= a && t <= (z ?? now()) && s !== 'visible');
    const tasks = taskSupported && validMarks ? observedTasks.filter(([t]) => t >= a && t <= z) : null;
    const postTasks = tasks?.filter(([t]) => t >= b) ?? null;
    const longest = ts => ts === null ? null : Math.max(0, ...ts.map(([,d]) => d));
    const raf = validMarks ? p.gaps.filter(([s,e]) => s >= a && e <= z) : [];
    const after = await snapshot();
    const resources = performance.getEntriesByType('resource').filter(e => {
      try { return new URL(e.name).origin === location.origin && e.startTime <= (z ?? now()); } catch { return false; }
    }).map(e => ({
      url: e.name, initiator: e.initiatorType, startMs: e.startTime, endMs: e.responseEnd,
      transferBytes: e.transferSize, encodedBytes: e.encodedBodySize, decodedBytes: e.decodedBodySize,
      deliveryType: e.deliveryType ?? null, responseStatus: e.responseStatus ?? null
    }));
    const qualityOK = before.options?.quality === 3 && after.options?.quality === 3;
    const valid = Boolean(validMarks && natural && !hidden && qualityOK && before.build && before.build === after.build);
    const waitMs = validMarks ? z - b : null;
    const stallMs = longest(tasks);
    return {
      valid, invalidReasons: [
        !validMarks && 'missing/unordered boot marks',
        !natural && 'no full natural video ended event (skip, media failure or probe installed late)',
        hidden && 'document hidden during measurement',
        !qualityOK && 'Painterly High (quality=3) not confirmed in stored settings',
        (!before.build || before.build !== after.build) && 'missing/changed build identity'
      ].filter(Boolean),
      url: location.origin + location.pathname, capturedAt: new Date().toISOString(),
      userAgent: navigator.userAgent, platform: navigator.platform,
      viewport: { width: innerWidth, height: innerHeight, dpr: devicePixelRatio },
      visible: !hidden, hardware: window.ochreHardware ? { ...window.ochreHardware } : null,
      features: { longtask: taskSupported, mse: !!window.MediaSource, gzip: typeof DecompressionStream === 'function',
        wasmStreaming: typeof WebAssembly.compileStreaming === 'function' },
      before, after, marks: m, rawBootReport: r,
      filmEvents: p.film, fullFilm: !!natural, filmSource: natural?.source ?? null,
      metrics: {
        postFilmWaitMs: waitMs, clickToPlayableMs: validMarks ? z-a : null,
        longestLongTaskMs: stallMs, postFilmLongestLongTaskMs: longest(postTasks),
        rafMaxGapMs: raf.length ? Math.max(...raf.map(([s,e]) => e-s)) : null,
        rafSampleCount: raf.length,
        waitDeltaFromChromeColdMs: valid ? waitMs - 2760 : null,
        stallDeltaFromChromeColdMs: valid && stallMs !== null ? stallMs - 180 : null
      },
      tasks, resources
    };
  }
  window.obBench = { inspect: snapshot, arm, finish };
  return 'Installed. Run await obBench.arm() before clicking Wander.';
})()
