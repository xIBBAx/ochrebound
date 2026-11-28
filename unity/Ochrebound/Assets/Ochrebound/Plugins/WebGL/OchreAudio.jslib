// The pause muffle on the web (owner, 28 Nov 2026). Unity's WebGL player plays every AudioSource through its own Web Audio
// graph (each channel: source -> [panner] -> gain -> context.destination) and ignores AudioLowPassFilter, so the low-pass is
// placed here, in front of the page's real destination: gain -> BiquadFilterNode(lowpass) -> destination. The context's
// "destination" is shadowed on that one context instance before any channel is created (StreetMusic calls OchreMuffleInit
// BeforeSceneLoad), so every channel connects through the filter; nothing else in the page is touched. The filter sits open
// at 20 kHz until the pause asks for it; frequency moves with AudioParam.setTargetAtTime (no zipper noise, no clicks).
mergeInto(LibraryManager.library, {
  OchreMuffleInit: function () {
    try {
      if (typeof WEBAudio === "undefined" || !WEBAudio.audioContext) { console.warn("Ochrebound: no Web Audio context for the pause muffle"); return 0; }
      var ctx = WEBAudio.audioContext;
      if (ctx.__ochreMuffle) return 1;
      var real = ctx.destination;
      var lp = ctx.createBiquadFilter();
      lp.type = "lowpass"; lp.frequency.value = 20000; lp.Q.value = 1.0;
      var trim = ctx.createGain(); trim.gain.value = 1.0;
      lp.connect(trim); trim.connect(real);
      Object.defineProperty(ctx, "destination", { configurable: true, get: function () { return lp; } });
      ctx.__ochreMuffle = { lp: lp, trim: trim, real: real };
      window.__ochreMuffle = ctx.__ochreMuffle;           // QA reads the live cutoff (web_proof.js)
      return 1;
    } catch (e) { console.warn("Ochrebound: pause muffle unavailable", e); return 0; }
  },
  OchreMuffle: function (hz, q, gain, tau) {
    if (typeof WEBAudio === "undefined" || !WEBAudio.audioContext) return;
    var m = WEBAudio.audioContext.__ochreMuffle;
    if (!m) return;
    var now = WEBAudio.audioContext.currentTime;
    m.lp.frequency.setTargetAtTime(Math.max(40, Math.min(20000, hz)), now, tau);
    m.lp.Q.setTargetAtTime(q, now, tau);
    m.trim.gain.setTargetAtTime(gain, now, tau);
  },
});
