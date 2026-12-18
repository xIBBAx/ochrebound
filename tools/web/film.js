// @ts-check
// Arrival-stinger policy (pre-game). Pure and typed: the page owns the DOM and playback.
(() => {
  "use strict";
  const KEY = "ochrebound_teaser_last_seen_v1";
  const COOLDOWN_MS = 14 * 24 * 60 * 60 * 1000;

  /**
   * @typedef {{ version: 1, lastSeenAt: number }} ArrivalRecord
   * @typedef {Pick<Storage, "getItem" | "setItem">} Store
   * @typedef {{ available?: boolean, force?: boolean, calm?: boolean, now?: number, storage?: Store | null }} ArrivalQuery
   */

  /** @returns {Store | null} */
  function localStore() {
    try { return typeof localStorage === "undefined" ? null : localStorage; } catch (e) { return null; }
  }

  /** @param {Store | null | undefined} [store] @returns {ArrivalRecord | null} */
  function read(store) {
    try {
      const raw = (store === undefined ? localStore() : store)?.getItem(KEY);
      if (!raw) return null;
      let value;
      try { value = JSON.parse(raw); } catch (e) { value = Number(raw); }
      const lastSeenAt = typeof value === "number" ? value : value && typeof value === "object" ? value.lastSeenAt : NaN;
      return Number.isFinite(lastSeenAt) && lastSeenAt > 0 ? { version: 1, lastSeenAt } : null;
    } catch (e) { return null; }
  }

  /** @param {number} [now] @param {Store | null | undefined} [store] @returns {ArrivalRecord} */
  function markSeen(now = Date.now(), store) {
    const record = { version: /** @type {1} */ (1), lastSeenAt: Math.trunc(now) };
    try { (store === undefined ? localStore() : store)?.setItem(KEY, JSON.stringify(record)); } catch (e) { /* private mode: the visit still plays once */ }
    return record;
  }

  /** @param {ArrivalQuery} [query] */
  function shouldPlayArrival(query = {}) {
    if (!query.available) return false;
    if (query.force) return true;
    if (query.calm) return false;
    const record = read(query.storage);
    const now = query.now == null ? Date.now() : query.now;
    return !record || now - record.lastSeenAt >= COOLDOWN_MS;
  }

  /** @param {number} [now] @param {Store | null | undefined} [store] */
  function remainingMs(now = Date.now(), store) {
    const record = read(store);
    return record ? Math.max(0, record.lastSeenAt + COOLDOWN_MS - now) : 0;
  }

  /** @param {HTMLVideoElement} video @param {(mediaTime: number) => void} sample */
  function watchFrames(video, sample) {
    const presented = typeof video.requestVideoFrameCallback === "function";
    let watching = true, ticket = 0;
    /** @param {number} _now @param {VideoFrameCallbackMetadata} [frame] */
    function next(_now, frame) {
      if (!watching) return;
      if (!video.paused && !video.seeking && video.readyState >= HTMLMediaElement.HAVE_CURRENT_DATA) {
        // Both prints are 24 fps. The fallback uses the last frame's timestamp, too.
        sample(frame?.mediaTime ?? Math.floor(video.currentTime * 24 + 0.0001) / 24);
      }
      if (watching) schedule();
    }
    function schedule() {
      ticket = presented ? video.requestVideoFrameCallback(next) : requestAnimationFrame(next);
    }
    schedule();
    return () => {
      watching = false;
      if (presented) video.cancelVideoFrameCallback(ticket);
      else cancelAnimationFrame(ticket);
    };
  }

  /** @param {HTMLElement} overlay @param {number} ms @param {() => void} finish */
  function fadeOverlay(overlay, ms, finish) {
    const duration = !document.hidden && overlay.classList.contains("on") ? ms : 0;
    overlay.style.setProperty("--cinema-fade", duration + "ms");
    overlay.inert = true;
    overlay.classList.remove("on");
    if (!duration) { finish(); return; }
    const timer = setTimeout(done, duration + 64);
    /** @param {TransitionEvent} [event] */
    function done(event) {
      if (event && (event.target !== overlay || event.propertyName !== "opacity")) return;
      clearTimeout(timer);
      overlay.removeEventListener("transitionend", done);
      finish();
    }
    overlay.addEventListener("transitionend", done);
  }

  /** @param {() => void} cleanup */
  function afterPaint(cleanup) {
    if (typeof window.requestIdleCallback === "function") window.requestIdleCallback(cleanup, {timeout: 350});
    else setTimeout(cleanup, 120);
  }

  /** @param {HTMLVideoElement} video @param {number} ms */
  function softenClip(video, ms) {
    if (video.muted || video.paused || video.ended) return;
    const from = video.volume, start = performance.now();
    /** @param {number} now */
    function lower(now) {
      if (!video.isConnected) return;
      const remaining = Math.min(1, Math.max(0, 1 - (now - start) / ms));
      video.volume = from * remaining * remaining;
      if (remaining) requestAnimationFrame(lower);
    }
    requestAnimationFrame(lower);
  }

  /** @param {HTMLVideoElement} video @param {() => void} release @param {boolean} [playTail] */
  function retireClip(video, release, playTail = false) {
    /** @type {ReturnType<typeof setTimeout> | undefined} */
    let deadline;
    function retire() {
      clearTimeout(deadline);
      video.removeEventListener("ended", retire);
      afterPaint(() => {
        video.pause();
        video.removeAttribute("src");
        video.load();
        video.remove();
        release();
      });
    }
    if (playTail && !video.paused && !video.ended) {
      deadline = setTimeout(retire, 450);
      video.addEventListener("ended", retire, {once: true});
    } else retire();
  }

  /** @param {AudioParam} param @param {number} now @param {number} target @param {number} ms @param {number} [from] */
  function rampGain(param, now, target, ms, from) {
    if (from !== undefined) {
      param.cancelScheduledValues(now);
      param.setValueAtTime(from, now);
    } else if (typeof param.cancelAndHoldAtTime === "function") param.cancelAndHoldAtTime(now);
    else {
      const value = param.value;
      param.cancelScheduledValues(now);
      param.setValueAtTime(value, now);
    }
    if (ms > 0) param.linearRampToValueAtTime(target, now + ms / 1000);
    else param.setValueAtTime(target, now);
  }

  Object.assign(window, { OchreIntro: Object.freeze({
    KEY, COOLDOWN_MS, read, markSeen, shouldPlayArrival, remainingMs, watchFrames, fadeOverlay, softenClip, retireClip, rampGain
  }) });
})();
