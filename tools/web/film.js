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

  Object.assign(window, { OchreIntro: Object.freeze({ KEY, COOLDOWN_MS, read, markSeen, shouldPlayArrival, remainingMs }) });
})();
