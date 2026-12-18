// Unity's AudioSources and the scene SFX share the final stage. The music
// veil remains on Unity's channels; positional low-pass and reverb live on each SFX voice.
mergeInto(LibraryManager.library, {
  OchreMuffleInit: function () {
    try {
      if (typeof WEBAudio === "undefined" || !WEBAudio.audioContext) return 0;
      var ctx = WEBAudio.audioContext;
      if (ctx.__ochreMuffle) return 1;
      var real = ctx.destination, lp = ctx.createBiquadFilter(), trim = ctx.createGain();
      var picture = ctx.createGain(), limiter = ctx.createDynamicsCompressor();
      lp.type = "lowpass"; lp.frequency.value = 20000; lp.Q.value = 1.0;
      limiter.threshold.value = -2.5; limiter.knee.value = 4;
      limiter.ratio.value = 12; limiter.attack.value = .001; limiter.release.value = .14;
      lp.connect(trim); trim.connect(picture);
      if (typeof ctx.createWaveShaper === "function") {
        // Linear below -2.8 dBFS (0.72), softly cushioned below 0.92 so summed transients never clip on the DAC.
        var pre = ctx.createGain(), ceil = ctx.createWaveShaper(), n = 4097, c = new Float32Array(n), i;
        pre.gain.value = 0.25;
        for (i = 0; i < n; i++) {
          var x = ((i * 2) / (n - 1) - 1) * 4.0, ax = Math.abs(x);
          c[i] = ax <= 0.72 ? x : (x < 0 ? -1 : 1) * (0.72 + 0.20 * Math.tanh((ax - 0.72) / 0.20));
        }
        ceil.curve = c; ceil.oversample = "2x";
        picture.connect(pre); pre.connect(ceil); ceil.connect(limiter);
      } else {
        picture.connect(limiter);
      }
      limiter.connect(real);
      Object.defineProperty(ctx, "destination", { configurable: true, get: function () { return lp; } });
      ctx.__ochreMuffle = { lp: lp, trim: trim, real: real, picture: picture };
      window.__ochreMuffle = ctx.__ochreMuffle;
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
  $ochreVoiceGraph: { graph: null },
  OchreSfxInit__deps: ['$ochreVoiceGraph'],
  OchreSfxInit: function (root) {
    if (typeof WEBAudio === 'undefined' || !WEBAudio.audioContext || !window.ochreCreateSoundscape) return;
    if (ochreVoiceGraph.graph) ochreVoiceGraph.graph.close();
    var ctx = WEBAudio.audioContext;
    var output = ctx.__ochreMuffle ? ctx.__ochreMuffle.picture : ctx.destination;
    ochreVoiceGraph.graph = window.ochreCreateSoundscape(ctx, output, UTF8ToString(root));
  },
  OchreSfxReady__deps: ['$ochreVoiceGraph'],
  OchreSfxReady: function (file) {
    return ochreVoiceGraph.graph && ochreVoiceGraph.graph.ready(UTF8ToString(file)) ? 1 : 0;
  },
  OchreSfxWarm__deps: ['$ochreVoiceGraph'],
  OchreSfxWarm: function (file, urgent) {
    if (ochreVoiceGraph.graph) ochreVoiceGraph.graph.warm(UTF8ToString(file), urgent !== 0);
  },
  OchreSfxPlay__deps: ['$ochreVoiceGraph'],
  OchreSfxPlay: function (id, file, bus, rate, loop, gain, pan, hz, wet) {
    return ochreVoiceGraph.graph && ochreVoiceGraph.graph.play(id, UTF8ToString(file), bus, rate, loop !== 0, gain, pan, hz, wet) ? 1 : 0;
  },
  OchreSfxPlace__deps: ['$ochreVoiceGraph'],
  OchreSfxPlace: function (id, gain, pan, hz, wet) {
    if (ochreVoiceGraph.graph) ochreVoiceGraph.graph.place(id, gain, pan, hz, wet);
  },
  OchreSfxStop__deps: ['$ochreVoiceGraph'],
  OchreSfxStop: function (id) {
    if (ochreVoiceGraph.graph) ochreVoiceGraph.graph.stop(id);
  },
  OchreSfxGain__deps: ['$ochreVoiceGraph'],
  OchreSfxGain: function (gain, detail, world, ui, open) {
    if (ochreVoiceGraph.graph) ochreVoiceGraph.graph.gains(gain, detail, world, ui, open);
  },
  OchreSfxClose__deps: ['$ochreVoiceGraph'],
  OchreSfxClose: function () {
    if (!ochreVoiceGraph.graph) return;
    ochreVoiceGraph.graph.close(); ochreVoiceGraph.graph = null;
  }
});
