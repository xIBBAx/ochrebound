// The page side of WebBridge.cs: what the browser itself knows that the engine can miss.
//  * which play keys the browser says are down (a key-up lost to a browser shortcut, a dialog or a focus change would
//    otherwise leave the engine holding the key: the stuck crouch of the audit, OB-01);
//  * focus and visibility changes (the game releases every key and pauses its sound while the tab is hidden);
//  * the save flush to IndexedDB with an honest result the game can show (OB-02): pending, done, or failed. Since 29 Nov
//    2026 the page starts the engine with autoSyncPersistentDataPath (Unity 6: every file written under
//    persistentDataPath is persisted by the engine itself, batched per frame, one sync at a time; the manual
//    JS_FileSystem_Sync/FS.syncfs path is deprecated and warned about). A flush asked for here joins that same queue
//    (IDBFS.queuePersist), and its outcome is read from IDBFS's own syncs (observed once, below);
//  * "the first frame is on screen" for the host page, so its loader never hides over a black canvas (OB-21).
mergeInto(LibraryManager.library, {
  // Numeric reads only. Unity owns the rendered timeline. The page supplies intent and modal focus.
  OchreWindowRead: function (field) {
    var w = window.ochreWindow;
    if (!w || !w.active) return -1;
    switch (field) {
      case 0: return w.intent;
      case 1:
        if (w.prime) w.prime();
        return w.last && !w.keyed && !w.asleep ? (performance.now() - w.last) / 1000 : 0;
      case 2: return (performance.now() - w.entry) / 1000;
      case 3: return w.x;
      case 4: return w.y;
      case 6: return w.lookX || 0;
      case 7: return w.lookY || 0;
      default: return w.calm ? 1 : 0;
    }
  },
  OchreWindowPose: function (offset, rise, beat) {
    var w = window.ochreWindow;
    if (w && w.active && w.pose) w.pose(offset, rise, beat);
  },
  OchreWindowFrame: function (seconds, offset, rise) {
    var w = window.ochreWindow;
    if (w && w.active && w.draw) w.draw(seconds, offset, rise);
  },
  // The turning camera (tools/web/turn.js). The page says which view it wants, or -1 until it wants the world at all; 16
  // more while its film lies over the whole picture, and 32 more while its own paper does and waits for the world.
  // The game answers after each draw with where the picture stands. The heap itself is passed, never a new view of it.
  OchreTurnWanted: function () {
    var w = window.ochreWindow, t = window.ochreTurn;
    return !w || !w.active || !t ? -1 : t.wanted < 0 ? -1 : t.wanted + (t.covered && t.wanted > 0 ? 16 : 0) + (t.waiting ? 32 : 0);
  },
  OchreTurnFrame: function (ptr, count) {
    var t = window.ochreTurn;
    if (t) t.frame(HEAPF32, ptr >> 2, count);
  },
  OchreTurnWorld: function (state) {
    var t = window.ochreTurn;
    if (t) t.world(state);
  },
  OchreWindowState: function (state) {
    var w = window.ochreWindow;
    if (w && w.active) w.changed(state);
  },
  OchreWebInit__deps: ["OchreQueuePersist"],
  OchreWebInit: function () {
    if (window.__ochre) return;
    var o = window.__ochre = { keys: 0, focusLost: 0, hidden: document.hidden ? 1 : 0, pending: 0, done: 0, failed: 0, lastError: "" };
    var bit = { KeyA: 1, KeyD: 2, ArrowLeft: 4, ArrowRight: 8, Space: 16, KeyW: 32, ArrowUp: 64, KeyS: 128, ArrowDown: 256,
                ControlLeft: 512, KeyE: 1024, Escape: 2048, ControlRight: 4096, Enter: 8192 };
    o.bit = bit;
    window.addEventListener("keydown", function (e) { var b = bit[e.code]; if (b) o.keys |= b; }, true);
    window.addEventListener("keyup", function (e) { var b = bit[e.code]; if (b) o.keys &= ~b; }, true);
    var lost = function () { o.keys = 0; o.focusLost++; };
    // The living page forwards loss to Unity synchronously. Give it one operation
    // to update both counters before PageBlur. Standalone players own their events.
    if (window.ochreOwnsBlur) o.lost = lost;
    else window.addEventListener("blur", lost);
    document.addEventListener("visibilitychange", function () {
      o.hidden = document.hidden ? 1 : 0;
      if (document.hidden && !window.ochreOwnsBlur) lost();
    });
    // every persist IndexedDB runs (the engine's automatic ones and ours) is counted, so the game can say honestly
    // whether its last write reached the browser's storage
    if (typeof IDBFS !== "undefined" && IDBFS.syncfs && !IDBFS.__ochreWatched) {
      var sync = IDBFS.syncfs;
      IDBFS.syncfs = function (mount, populate, cb) {
        if (populate) return sync.call(IDBFS, mount, populate, cb);
        o.pending++;
        return sync.call(IDBFS, mount, populate, function (err) {
          o.pending = Math.max(0, o.pending - 1);
          if (err) { o.failed++; o.lastOk = false; o.lastError = String(err && (err.message || err.name || err)); console.warn("Ochrebound: save sync failed: " + o.lastError); }
          else { o.done++; o.lastOk = true; }
          if (cb) cb(err);
        });
      };
      IDBFS.__ochreWatched = true;
    }
    // the last chance to keep progress when the tab closes or reloads mid-flush
    window.addEventListener("pagehide", function () { try { _OchreQueuePersist(); } catch (e) { console.warn("Ochrebound: last save flush on page hide failed: " + e); } });
  },
  // ask for a persist of Application.persistentDataPath: the engine's own queue when it auto-syncs (no duplicate sync in
  // flight, no deprecation warning); the plain IDBFS sync of the whole tree otherwise
  OchreQueuePersist: function () {
    if (typeof Module !== "undefined" && Module.__unityIdbfsMount && typeof IDBFS !== "undefined" && IDBFS.queuePersist) { IDBFS.queuePersist(Module.__unityIdbfsMount.mount); return 1; }
    if (typeof FS !== "undefined" && FS.syncfs) { FS.syncfs(false, function (err) { if (err) console.warn("Ochrebound: save sync failed: " + err); }); return 1; }
    return 0;
  },
  OchreBrowserKeys: function () { return window.__ochre ? window.__ochre.keys : -1; },
  OchreFocusLostCount: function () { return window.__ochre ? window.__ochre.focusLost : 0; },
  OchrePageHidden: function () { return document.hidden ? 1 : 0; },
  // flush Application.persistentDataPath (IDBFS) to IndexedDB now, and remember how it went
  OchreSyncFs__deps: ["OchreQueuePersist"],
  OchreSyncFs: function () {
    var o = window.__ochre; if (!o) return;
    if (!_OchreQueuePersist()) { o.failed++; o.lastOk = false; o.lastError = "no file system"; }
  },
  // 0 = nothing pending and the last flush succeeded, 1 = a flush is in flight, 2 = a flush failed (until the next success)
  OchreSyncState: function () {
    var o = window.__ochre; if (!o) return 0;
    var m = (typeof Module !== "undefined" && Module.__unityIdbfsMount) ? Module.__unityIdbfsMount.mount : null;
    if (o.pending > 0 || (m && m.idbPersistState)) return 1;     // a sync running, or queued for the end of this frame
    return o.lastOk === false ? 2 : 0;
  },
  OchreSyncCounts: function () { var o = window.__ochre; return o ? (o.done * 1000 + Math.min(999, o.failed)) : 0; },
  OchreFirstFrame: function () { try { if (typeof window.ochreFirstFrame === "function") window.ochreFirstFrame(); } catch (e) { console.warn("Ochrebound: first-frame callback failed: " + e); } },
  OchreRequestFullscreen: function () { try { if (typeof window.ochreFullscreen === "function") window.ochreFullscreen(); } catch (e) { console.warn("Ochrebound: fullscreen request failed: " + e); } },
  OchreIsFullscreen: function () { return document.fullscreenElement ? 1 : 0; },
  OchreLog: function (ptr) { console.log(UTF8ToString(ptr)); },
  // the page's in-memory copy of a giant's clip (a blob URL it fetched during the opening film), or "" (25 Nov 2026:
  // a player pointed at the network re-fetched and aborted on every swap)
  OchreGiantUrl: function (ptr) {
    var f = UTF8ToString(ptr), u = (window.ochreGiantUrls && window.ochreGiantUrls[f]) || "";
    var n = lengthBytesUTF8(u) + 1, b = _malloc(n); stringToUTF8(u, b, n); return b;
  }
});
