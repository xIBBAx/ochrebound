// The page side of HardwareProfiler and PerformanceGovernor (owner, 28 Nov 2026: low-end PCs and laptops run cool and
// never hang). The page (tools/web/webgl_living.html) probes the machine before the engine boots and leaves the result in
// window.ochreHardware; a page that did not (a bare build page) gets a quick probe here. The frame cap rides the
// browser's own refresh (requestAnimationFrame every n-th frame), never Unity's setTimeout timing, so pacing stays even.
mergeInto(LibraryManager.library, {
  OchreHardwareJson: function () {
    var h = window.ochreHardware;
    if (!h) {
      h = { cores: navigator.hardwareConcurrency || 0, memory: navigator.deviceMemory || 0, dpr: window.devicePixelRatio || 1,
            gpu: "", vendor: "", tier: -1, hz: 60, w: (window.screen && screen.width) || 0, h: (window.screen && screen.height) || 0,
            noBptc: false, smallMaxTex: false, maxTex: 0 };
      try {
        var c = document.createElement("canvas"), gl = c.getContext("webgl2");
        if (gl) {
          var ext = gl.getExtension("WEBGL_debug_renderer_info");
          h.gpu = String(ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER));
          h.vendor = String(ext ? gl.getParameter(ext.UNMASKED_VENDOR_WEBGL) : gl.getParameter(gl.VENDOR));
          h.noBptc = !gl.getExtension("EXT_texture_compression_bptc");
          h.maxTex = Number(gl.getParameter(gl.MAX_TEXTURE_SIZE)) || 0;
          h.smallMaxTex = h.maxTex > 0 && h.maxTex < 8192;
        }
      } catch (e) { console.warn("Ochrebound: the graphics card's name is not available (masked): " + e); }
    }
    var s = JSON.stringify(h), n = lengthBytesUTF8(s) + 1, b = _malloc(n);
    stringToUTF8(s, b, n);
    return b;
  },
  // the title page remembers the walk: a place walked is kept in ochre.walked, which the title draws as thumbprints
  OchreRememberWalked: function (idPtr) {
    var id = UTF8ToString(idPtr);
    try {
      var a = JSON.parse(localStorage.getItem("ochre.walked") || "[]");
      if (!Array.isArray(a)) a = [];
      if (a.indexOf(id) < 0) { a.push(id); localStorage.setItem("ochre.walked", JSON.stringify(a)); }
    } catch (e) { console.info("Ochrebound: the walk is not remembered in this browser (" + e + ")"); }
  },
  // the player's own clock, minutes after midnight ("As outside": the hour follows it)
  OchreLocalMinutes: function () {
    var d = new Date();
    return d.getHours() * 60 + d.getMinutes();
  },
  // and the day of the year on that clock (1..366), for the season's day length
  OchreLocalDay: function () {
    var d = new Date(), j = new Date(d.getFullYear(), 0, 1);
    return Math.floor((new Date(d.getFullYear(), d.getMonth(), d.getDate()) - j) / 86400000) + 1;
  },
  // render on every n-th display refresh (1 = every refresh)
  // (re-sent once a second by the governor: the engine resets the loop to every refresh when it starts its main loop or
  // applies a quality level; a call that finds the interval already in place does nothing, and ochreFrameIntervalRestored
  // counts the times it had been lost)
  OchreSetFrameInterval__deps: ["emscripten_set_main_loop_timing", "$MainLoop"],
  OchreSetFrameInterval: function (n) {
    n = Math.max(1, Math.min(30, n | 0));
    var had = window.ochreFrameInterval === n;
    var paced = n > 1 && n <= 8 && typeof MainLoop.currentFrameNumber === "number" &&
      typeof MainLoop.runner === "function" && typeof MainLoop.requestAnimationFrame === "function";
    if (had && MainLoop.timingMode === 1 && MainLoop.timingValue === n &&
        (!paced || MainLoop.scheduler === MainLoop.ochreScheduler)) return;
    _emscripten_set_main_loop_timing(1, n);
    if (paced) {
      // Emscripten counts delivered callbacks. On a 144 Hz display with n=2,
      // a skipped browser tick can otherwise turn a 14 ms draw into 28 ms.
      // Credit only the ticks missing before the next draw. Keep Unity's
      // runner, divisor and pause handling, with one rAF and no catch-up loop.
      var runner = MainLoop.runner, last = -1;
      function present(stamp) {
        var hz = window.ochreHardware && window.ochreHardware.hz;
        if (MainLoop.scheduler === schedule && !document.hidden && last >= 0 && hz > 0) {
          var missed = Math.floor((stamp - last) * hz / 1000 + 0.12) - 1;
          if (missed > 0) {
            var count = MainLoop.currentFrameNumber;
            var left = n - 1 - ((count % n + n) % n);
            MainLoop.currentFrameNumber = count + Math.min(left, missed) | 0;
          }
        }
        last = document.hidden ? -1 : stamp;
        runner();
      }
      function schedule() { MainLoop.requestAnimationFrame(present); }
      MainLoop.scheduler = MainLoop.ochreScheduler = schedule;
    }
    if (had) window.ochreFrameIntervalRestored = (window.ochreFrameIntervalRestored | 0) + 1;
    window.ochreFrameInterval = n;
  },
  // the canvas's backing-store scale: the screen's own pixel ratio, never above the tier's limit (a 4K or Retina laptop
  // would otherwise render up to four times the pixels); with a supersample width (a chosen Painterly High: the editor's
  // 3840), at least that many pixels across, at most twice the screen's, and the browser scales it down (tiers.js canvasRatio)
  OchreSetMaxDpr: function (x, ss) {
    var dev = window.devicePixelRatio || 1, d = Math.min(dev, x);
    if (ss > 0) {
      var cv = Module.canvas, cssW = (cv && cv.clientWidth) || window.innerWidth || 1920;
      d = Math.max(d, Math.min(2 * dev, ss / Math.max(1, cssW)));
      d = Math.min(d, Math.max(x, dev));
    }
    d = Math.max(0.5, d);
    Module.devicePixelRatio = d;
    window.ochreCanvasDpr = d;
    if (window.ochreSizeCanvas) window.ochreSizeCanvas(d);
  },
  // the canvas's backing pixels per screen pixel (1: none; 2: a chosen Painterly High in a 1920 wide window), read after
  // OchreSetMaxDpr: at 2 or more MSAA adds nothing (TierResolver.MsaaUnder, PerformanceGovernor.ApplyMsaa)
  // QA (GcProbe -ochre-gc-profile, 13 Dec 2026): a file the player wrote in its own file system, offered as a download
  OchreDownloadFile__deps: ["$FS"],
  OchreDownloadFile: function (pathPtr, namePtr) {
    try {
      var data = FS.readFile(UTF8ToString(pathPtr));
      var url = URL.createObjectURL(new Blob([data], { type: "application/octet-stream" }));
      var a = document.createElement("a"); a.href = url; a.download = UTF8ToString(namePtr);
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(function () { URL.revokeObjectURL(url); }, 60000);
      console.info("Ochrebound: offered " + UTF8ToString(namePtr) + " (" + data.length + " bytes)");
    } catch (e) { console.warn("Ochrebound: could not offer the file: " + e); }
  },
  OchreCanvasScale: function () { var dev = window.devicePixelRatio || 1; return (Module.devicePixelRatio || dev) / dev; },
  // 1 while the page is visible and its window has the focus (alt-tab, minimise or another tab -> 0)
  OchrePageActive: function () { return (!document.hidden && document.hasFocus()) ? 1 : 0; },
  // 1 when the browser tab is completely hidden behind another tab or minimised (deep idle rest -> 2 fps)
  OchrePageHidden: function () { return document.hidden ? 1 : 0; },
  // the Options, kept by the page in localStorage ("ochre.options", JSON); "" when none or unavailable
  OchrePageOptionsGet: function () {
    var s = "";
    try { s = window.localStorage.getItem("ochre.options") || ""; } catch (e) { console.warn("Ochrebound: page options unreadable: " + e); }
    var n = lengthBytesUTF8(s) + 1, b = _malloc(n); stringToUTF8(s, b, n); return b;
  },
  // the game saved its Options: the page applies only what changed and keeps them by its own rule (a heavier picture is
  // written only once it has drawn for two seconds without the graphics device being lost: 4 Dec 2026, amended 12 Dec)
  OchrePageOptionsSet: function (ptr) {
    var s = UTF8ToString(ptr);
    if (typeof window.ochreOptionsFromGame === "function") { window.ochreOptionsFromGame(s); return; }
    try { window.localStorage.setItem("ochre.options", s); } catch (e) { console.warn("Ochrebound: page options not kept: " + e); }
    if (typeof window.ochreOptionsChanged === "function") window.ochreOptionsChanged(s);
  },
  // how many chronicle notes have been read (the page offers CONTINUE STORY when there are some)
  OchreStoryProgress: function (n) {
    try { window.localStorage.setItem("ochre.story.notes", String(n | 0)); } catch (e) { console.warn("Ochrebound: story progress not kept for the page: " + e); }
  },
  // the page's own main menu over the paused game ("Return to main menu" on the web)
  OchreShowMenu: function () {
    if (typeof window.ochreShowMenu === "function") window.ochreShowMenu();
    else console.warn("Ochrebound: this page has no main menu to return to");
  },
  // canonical menu theme URL used by the web shell so Unity Sound Folio reuses the exact cached URL
  // Unity owns the requests, their cache keys, and the finished textures.
  // Only the compressed bytes cross here. A ticket owns at most one bitmap.
  $OchreSleeves: { next: 0, jobs: {} },
  OchreSleeveStart__deps: ["$OchreSleeves"],
  OchreSleeveStart: function (data, length) {
    if (typeof createImageBitmap !== "function" || !data || !length) return 0;
    var id = ++OchreSleeves.next, job = { size: 0, bitmap: null };
    var copy = new Blob([HEAPU8.subarray(data, data + length)]);
    OchreSleeves.jobs[id] = job;
    createImageBitmap(copy, { imageOrientation: "flipY", premultiplyAlpha: "none", colorSpaceConversion: "none" })
      .then(function (image) {
        if (OchreSleeves.jobs[id] !== job) { image.close(); return; }
        job.bitmap = image;
        job.size = image.width > 8192 || image.height > 8192 ? -1 : image.width * 65536 + image.height;
      }, function () { job.size = -1; }); // unsupported formats take Unity's existing decoder
    return id;
  },
  OchreSleeveSize__deps: ["$OchreSleeves"],
  OchreSleeveSize: function (id) {
    var job = OchreSleeves.jobs[id];
    return job ? job.size : -1;
  },
  OchreSleeveUpload__deps: ["$OchreSleeves", "$GL"],
  OchreSleeveUpload: function (id, handle) {
    var job = OchreSleeves.jobs[id], tex = GL.textures[handle], gl = GL.currentContext && GL.currentContext.GLctx;
    if (!job || !job.bitmap || !tex || !gl || gl.isContextLost()) return 0;
    var old = gl.getParameter(gl.TEXTURE_BINDING_2D);
    var unpack = gl.getParameter(gl.PIXEL_UNPACK_BUFFER_BINDING);
    try {
      if (unpack) gl.bindBuffer(gl.PIXEL_UNPACK_BUFFER, null);
      gl.bindTexture(gl.TEXTURE_2D, tex);
      gl.texSubImage2D(gl.TEXTURE_2D, 0, 0, 0, gl.RGBA, gl.UNSIGNED_BYTE, job.bitmap);
      gl.generateMipmap(gl.TEXTURE_2D);
      return 1;
    } catch (error) {
      console.warn("Ochrebound: using the built-in cover decoder", error);
      return 0;
    } finally {
      gl.bindTexture(gl.TEXTURE_2D, old);
      if (unpack) gl.bindBuffer(gl.PIXEL_UNPACK_BUFFER, unpack);
    }
  },
  OchreSleeveEnd__deps: ["$OchreSleeves"],
  OchreSleeveEnd: function (id) {
    var job = OchreSleeves.jobs[id];
    if (job && job.bitmap) job.bitmap.close();
    delete OchreSleeves.jobs[id];
  },

  OchreMenuMusicUrl: function () {
    var s = typeof window.ochreMenuMusicUrl === "string" ? window.ochreMenuMusicUrl : "";
    var n = lengthBytesUTF8(s) + 1, b = _malloc(n); stringToUTF8(s, b, n); return b;
  }
});
