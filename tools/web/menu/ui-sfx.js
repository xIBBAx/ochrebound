(() => {
  "use strict";
  if (window.ochreUiSfx) return;

  const CUES = ["hover", "focus", "click", "step", "tab", "toggle_on", "toggle_off", "open", "back", "save"];
  const COOLDOWN = { hover: 80, focus: 65, step: 75, click: 35, tab: 45, toggle_on: 45, toggle_off: 45, open: 60, back: 50, save: 80 };
  const PITCH_JITTER = { hover: 0.018, step: 0.022, click: 0.012 };
  const CUE_GAIN = { hover: 0.56, focus: 0.62, step: 0.65, click: 0.78, tab: 0.76, toggle_on: 0.8, toggle_off: 0.76, open: 0.78, back: 0.74, save: 0.84 };
  const MASTER_TRIM = 0.82;
  const MAX_VOICES = 4;
  const UI_SEL = "button, a[href], [role='tab'], [role='switch'], [role='slider'], #rows .row:not(.static), .mf-tile, .mp-film-card, .mp-plate, #mf-stage";

  let ctx = null;
  let bus = null;
  let loading = false;
  let loaded = false;
  let unlocked = false;
  let pendingPlay = null;
  let lastVolume = -1;
  let lastHovered = null;
  let lastStepAt = 0;
  const buffers = new Map();
  const lastAt = Object.create(null);
  const voices = [];
  const stats = { unlocked: false, loaded: 0, played: 0, skipped: 0, byCue: Object.create(null), lastCue: "" };

  function readState() {
    if (typeof window.__ochreUiSfxState === "function") {
      try { return window.__ochreUiSfxState(); } catch (e) { /* fall through */ }
    }
    try {
      const raw = JSON.parse(localStorage.getItem("ochre.options") || "null");
      if (!raw || typeof raw !== "object") return { on: true, vol: 1 };
      const v = raw.master == null ? 1 : Number(raw.master);
      return { on: raw.effects_off !== 1 && v > 0, vol: Math.max(0, Math.min(1, isFinite(v) ? v : 1)) };
    } catch (e) {
      return { on: true, vol: 1 };
    }
  }

  function cueUrl(name) {
    const map = window.__ochreUiSfxUrls;
    if (map && typeof map[name] === "string") return map[name];
    return "menu/ui-sfx/" + name + ".m4a";
  }

  function targetGain() {
    if (document.hidden) return 0;
    const st = readState();
    if (!st || !st.on || !(st.vol > 0)) return 0;
    return st.vol * MASTER_TRIM;
  }

  function sync(ms) {
    if (!ctx || !bus) return;
    const g = targetGain();
    if (Math.abs(g - lastVolume) < 0.0005) return;
    lastVolume = g;
    const now = ctx.currentTime;
    const ramp = (ms == null ? (g === 0 ? 0.06 : 0.09) : ms / 1000);
    if (typeof bus.gain.cancelAndHoldAtTime === "function") bus.gain.cancelAndHoldAtTime(now);
    else {
      const cur = bus.gain.value;
      bus.gain.cancelScheduledValues(now);
      bus.gain.setValueAtTime(cur, now);
    }
    if (ctx.state !== "running" || ramp <= 0.001) bus.gain.setValueAtTime(g, now);
    else bus.gain.linearRampToValueAtTime(g, now + ramp);
  }

  function stopVoicesSmooth() {
    if (!ctx) return;
    const now = ctx.currentTime;
    while (voices.length) {
      const v = voices.pop();
      try {
        if (ctx.state === "running") {
          if (v.g.gain.cancelAndHoldAtTime) v.g.gain.cancelAndHoldAtTime(now);
          else { v.g.gain.cancelScheduledValues(now); v.g.gain.setValueAtTime(v.g.gain.value, now); }
          v.g.gain.linearRampToValueAtTime(0, now + 0.04);
          v.s.stop(now + 0.045);
        } else {
          v.s.stop();
          v.s.disconnect();
          v.g.disconnect();
        }
      } catch (e) { /* already stopped */ }
    }
  }

  function ensureContext() {
    if (ctx) return ctx;
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return null;
    try {
      ctx = new AC();
      bus = ctx.createGain();
      bus.gain.value = targetGain();
      lastVolume = bus.gain.value;
      bus.connect(ctx.destination);
      return ctx;
    } catch (e) {
      ctx = null;
      return null;
    }
  }

  function loadAll() {
    if (loading || loaded || !ctx || document.hidden) return;
    loading = true;
    let idx = 0;
    const pump = () => {
      if (idx >= CUES.length) {
        loaded = true;
        loading = false;
        if (pendingPlay && !document.hidden) {
          const p = pendingPlay;
          pendingPlay = null;
          if (performance.now() - p.t < 240) play(p.name, p.opts);
        }
        return;
      }
      const name = CUES[idx++];
      if (buffers.has(name)) { pump(); return; }
      fetch(cueUrl(name))
        .then((r) => {
          if (!r.ok) throw new Error("cue missing");
          return r.arrayBuffer();
        })
        .then((ab) => ctx.decodeAudioData(ab))
        .then((buf) => {
          buffers.set(name, buf);
          stats.loaded = buffers.size;
          if (pendingPlay && pendingPlay.name === name && !document.hidden) {
            const p = pendingPlay;
            pendingPlay = null;
            if (performance.now() - p.t < 240) play(p.name, p.opts);
          }
        })
        .catch(() => { /* stay quiet on unavailable cue */ })
        .finally(pump);
    };
    pump();
    pump();
  }

  function unlock() {
    if (document.hidden) return;
    const c = ensureContext();
    if (!c) return;
    unlocked = true;
    stats.unlocked = true;
    if (c.state === "suspended") c.resume().catch(() => { /* retry next gesture */ });
    sync(60);
    if (!loaded && !loading) loadAll();
  }

  function play(name, opts) {
    if (!CUES.includes(name)) return false;
    if (document.hidden) { stats.skipped++; return false; }
    const st = readState();
    if (!st || !st.on || !(st.vol > 0)) { stats.skipped++; sync(60); return false; }
    if (!unlocked) unlock();
    if (!ctx || ctx.state === "closed") { stats.skipped++; return false; }
    const nowMs = performance.now();
    const cd = COOLDOWN[name] || 40;
    if (lastAt[name] && nowMs - lastAt[name] < cd) { stats.skipped++; return false; }
    const buf = buffers.get(name);
    if (!buf) {
      if (name !== "hover" && name !== "focus") pendingPlay = { name, opts, t: nowMs };
      if (!loading) loadAll();
      stats.skipped++;
      return false;
    }
    if (ctx.state !== "running") {
      if (name !== "hover" && name !== "focus") pendingPlay = { name, opts, t: nowMs };
      ctx.resume().catch(() => { /* wait for gesture */ });
      stats.skipped++;
      return false;
    }
    lastAt[name] = nowMs;
    sync(60);
    while (voices.length >= MAX_VOICES) {
      const old = voices.shift();
      try {
        const t = ctx.currentTime;
        if (old.g.gain.cancelAndHoldAtTime) old.g.gain.cancelAndHoldAtTime(t);
        else { old.g.gain.cancelScheduledValues(t); old.g.gain.setValueAtTime(old.g.gain.value, t); }
        old.g.gain.linearRampToValueAtTime(0, t + 0.025);
        old.s.stop(t + 0.03);
      } catch (e) { /* already stopped */ }
    }
    const s = ctx.createBufferSource();
    const g = ctx.createGain();
    s.buffer = buf;
    const jit = PITCH_JITTER[name] || 0;
    s.playbackRate.value = jit ? 1 + (Math.random() * 2 - 1) * jit : 1;
    const mul = opts && typeof opts.gain === "number" ? Math.max(0.1, Math.min(1.2, opts.gain)) : 1;
    g.gain.value = (CUE_GAIN[name] || 0.72) * mul;
    s.connect(g);
    g.connect(bus);
    const entry = { s, g };
    voices.push(entry);
    s.onended = () => {
      const i = voices.indexOf(entry);
      if (i >= 0) voices.splice(i, 1);
      try { s.disconnect(); g.disconnect(); } catch (e) { /* noop */ }
    };
    s.start();
    stats.played++;
    stats.lastCue = name;
    stats.byCue[name] = (stats.byCue[name] || 0) + 1;
    return true;
  }

  function isUiControl(el) {
    if (!el || !el.closest) return null;
    if (el.closest("canvas#unity-canvas, #unity-container")) return null;
    const hit = el.closest(UI_SEL);
    if (!hit || hit.disabled || hit.hidden || hit.getAttribute("aria-disabled") === "true") return null;
    return hit;
  }

  function classifyClick(el) {
    const id = el.id || "";
    if (el.matches("[role='tab']") || el.closest("#leaves, #m-dock")) return "tab";
    if (id === "acts" || el.closest("#acts")) {
      const act = el.getAttribute("data-act");
      if (act === "0") return "save";
      return "back";
    }
    if (id === "film-close" || id === "skip" || id === "stinger-skip" || id === "m-poster-close" || id === "m-cinema-close") return "back";
    if (id === "opts" || id === "opening" || id === "sound" || id === "mg-open-folio" || id === "mf-stage" || el.matches(".mp-film-card[data-film], .mp-plate")) return "open";
    if (el.matches("[role='switch']")) return null;
    if (id === "mg-mood" || el.classList.contains("mp-bed-btn")) return null;
    if (el.closest("#rows")) return null;
    return "click";
  }

  function bindGlobal() {
    const wakeOnce = () => { unlock(); };
    document.addEventListener("pointerdown", wakeOnce, { capture: true, passive: true });
    document.addEventListener("keydown", wakeOnce, { capture: true, passive: true });

    document.addEventListener("pointerover", (e) => {
      if (e.pointerType === "touch") return;
      const hit = isUiControl(e.target);
      if (!hit || hit === lastHovered) { if (!hit) lastHovered = null; return; }
      lastHovered = hit;
      if (unlocked) play("hover");
    }, { capture: true, passive: true });

    document.addEventListener("pointerleave", () => { lastHovered = null; }, { passive: true });

    document.addEventListener("focusin", (e) => {
      const hit = isUiControl(e.target);
      if (!hit || !unlocked) return;
      try { if (!hit.matches(":focus-visible")) return; } catch (err) { return; }
      play("focus");
    }, { capture: true, passive: true });

    document.addEventListener("click", (e) => {
      const hit = isUiControl(e.target);
      if (!hit) return;
      unlock();
      if (hit.getAttribute("data-sfx-skip") === "1" || hit.closest("#rows")) return;
      const id = hit.id || "";
      if (hit.matches("[role='switch']")) {
        const before = hit.getAttribute("aria-checked");
        setTimeout(() => {
          const after = hit.getAttribute("aria-checked");
          if (after !== before) play(after === "true" ? "toggle_on" : "toggle_off");
          else play("step");
        }, 0);
        return;
      }
      if (id === "mg-mood") {
        setTimeout(() => {
          const night = document.documentElement.dataset.mgTheme === "night";
          play(night ? "toggle_off" : "toggle_on");
        }, 0);
        return;
      }
      if (hit.classList.contains("mp-bed-btn")) {
        setTimeout(() => {
          play(hit.classList.contains("on") ? "toggle_on" : "toggle_off");
        }, 0);
        return;
      }
      const cue = classifyClick(hit);
      if (cue) play(cue);
    }, { capture: true, passive: true });

    document.addEventListener("input", (e) => {
      const el = e.target;
      if (!el || el.tagName !== "INPUT" || el.type !== "range") return;
      const now = performance.now();
      if (now - lastStepAt < 75) return;
      lastStepAt = now;
      unlock();
      play("step");
    }, { capture: true, passive: true });

    document.addEventListener("visibilitychange", () => {
      pendingPlay = null;
      if (document.hidden) {
        stopVoicesSmooth();
        sync(0);
      } else {
        sync(120);
      }
    });
  }

  bindGlobal();
  window.ochreUiSfx = {
    play,
    unlock,
    sync,
    handled: true,
    stats: () => ({
      unlocked: stats.unlocked,
      loaded: stats.loaded,
      total: CUES.length,
      played: stats.played,
      skipped: stats.skipped,
      lastCue: stats.lastCue,
      byCue: Object.assign({}, stats.byCue),
      state: ctx ? ctx.state : "idle",
      gain: bus ? Number(bus.gain.value.toFixed(4)) : 0,
      voices: voices.length
    })
  };
})();
