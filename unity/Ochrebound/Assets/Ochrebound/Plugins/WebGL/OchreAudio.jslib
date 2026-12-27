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
  // Real-time reactive Basin Wind, Hour-of-Day atmosphere & subtle surface-aware footstep foley (Dec 2026).
  // Runs natively on the Web Audio thread (zero extra audio files, zero main-thread cost, gated smoothly on user gesture).
  OchreSoundscapeUpdate: function (windLevel, hourIndex, intimacy, hearthNear, masterGain, paused) {
    try {
      if (typeof WEBAudio === "undefined" || !WEBAudio.audioContext) return;
      var ctx = WEBAudio.audioContext;
      if (ctx.state !== "running") return;
      var s = ctx.__ochreScape;
      if (!s) {
        var sr = ctx.sampleRate || 48000, len = Math.floor(sr * 4);
        var buf = ctx.createBuffer(1, len, sr), data = buf.getChannelData(0);
        // Seamless warm pink noise buffer (Voss-McCartney 3-pole approximation)
        var b0 = 0, b1 = 0, b2 = 0, seed = 20261201;
        for (var i = 0; i < len; i++) {
          seed = (seed * 1664525 + 1013904223) >>> 0;
          var w = (seed / 4294967296) * 2 - 1;
          b0 = 0.99765 * b0 + w * 0.0990460;
          b1 = 0.96300 * b1 + w * 0.2965164;
          b2 = 0.57000 * b2 + w * 1.0526913;
          data[i] = (b0 + b1 + b2 + w * 0.1848) * 0.18;
        }
        // Crossfade ends for zero click at loop wrap
        var fade = Math.min(2048, len >> 3);
        for (var j = 0; j < fade; j++) {
          var k = j / fade;
          data[j] = data[j] * k + data[len - fade + j] * (1 - k);
        }
        var dest = ctx.__ochreMuffle ? ctx.__ochreMuffle.lp : ctx.destination;
        var windSrc = ctx.createBufferSource(); windSrc.buffer = buf; windSrc.loop = true;
        var windBp = ctx.createBiquadFilter(); windBp.type = "bandpass"; windBp.frequency.value = 340; windBp.Q.value = 0.65;
        var windGain = ctx.createGain(); windGain.gain.value = 0;
        var rustleBp = ctx.createBiquadFilter(); rustleBp.type = "bandpass"; rustleBp.frequency.value = 1850; rustleBp.Q.value = 1.2;
        var rustleGain = ctx.createGain(); rustleGain.gain.value = 0;
        var hearthLp = ctx.createBiquadFilter(); hearthLp.type = "lowpass"; hearthLp.frequency.value = 190; hearthLp.Q.value = 0.8;
        var hearthGain = ctx.createGain(); hearthGain.gain.value = 0;
        // Soft night rain bed (band-passed crisp patter + high mist hiss, silent by day, swells gently at Night)
        var rainBp = ctx.createBiquadFilter(); rainBp.type = "bandpass"; rainBp.frequency.value = 1450; rainBp.Q.value = 0.55;
        var rainHp = ctx.createBiquadFilter(); rainHp.type = "highpass"; rainHp.frequency.value = 720; rainHp.Q.value = 0.7;
        var rainGain = ctx.createGain(); rainGain.gain.value = 0;
        windSrc.connect(windBp); windBp.connect(windGain); windGain.connect(dest);
        windSrc.connect(rustleBp); rustleBp.connect(rustleGain); rustleGain.connect(dest);
        windSrc.connect(hearthLp); hearthLp.connect(hearthGain); hearthGain.connect(dest);
        windSrc.connect(rainHp); rainHp.connect(rainBp); rainBp.connect(rainGain); rainGain.connect(dest);
        windSrc.start();
        s = ctx.__ochreScape = {
          buf: buf, dest: dest, windBp: windBp, windGain: windGain,
          rustleBp: rustleBp, rustleGain: rustleGain, hearthGain: hearthGain,
          rainBp: rainBp, rainGain: rainGain, nextBird: ctx.currentTime + 6
        };
      }
      var now = ctx.currentTime, active = paused ? 0 : Math.max(0, Math.min(1, masterGain));
      var w = Math.max(0, Math.min(2.2, windLevel));
      var intimate = Math.max(0, Math.min(1, intimacy));
      // Hour acoustic contour: Morning crisp (+110 Hz), Afternoon balanced, Dusk warm (-110 Hz), Overcast hushed (-160 Hz),
      // Night low and quiet (-210 Hz, 0.6 of the air: the night's own bed of crickets and far water carries the hour)
      var hourShift = hourIndex === 1 ? 110 : hourIndex === 2 ? -110 : hourIndex === 3 ? -160 : hourIndex === 4 ? -210 : 0;
      var baseHz = (240 + w * 180 + hourShift) * (1 - 0.34 * intimate);
      var wGain = active * Math.min(0.085, w * 0.036) * (1 - 0.35 * intimate) * (hourIndex === 3 ? 0.85 : hourIndex === 4 ? 0.6 : 1.0);
      var rGain = active * Math.max(0, (w - 0.85) * 0.014) * (1 - 0.55 * intimate);
      var hGain = active * Math.max(0, Math.min(1, hearthNear)) * (hourIndex === 2 ? 0.026 : hourIndex === 4 ? 0.024 : 0.015) * (1 - 0.25 * intimate);
      var rainLvl = 0;
      s.windBp.frequency.setTargetAtTime(Math.max(120, Math.min(1400, baseHz)), now, 0.22);
      s.windGain.gain.setTargetAtTime(wGain, now, 0.22);
      s.rustleGain.gain.setTargetAtTime(rGain, now, 0.25);
      s.hearthGain.gain.setTargetAtTime(hGain, now, 0.25);
      if (s.rainGain) {
        s.rainBp.frequency.setTargetAtTime(1350 + w * 220 - intimate * 360, now, 0.30);
        s.rainGain.gain.setTargetAtTime(rainLvl, now, 0.45);
      }
      // Distant morning birdsong shimmer (Early Morning only, gentle far-valley 2-note phrase every 10-16 s)
      if (!paused && active > 0.05 && hourIndex === 1 && now >= s.nextBird) {
        s.nextBird = now + 10 + Math.random() * 7;
        var osc = ctx.createOscillator(), g = ctx.createGain(), f = ctx.createBiquadFilter();
        var f0 = 2350 + Math.random() * 480;
        osc.type = "sine";
        osc.frequency.setValueAtTime(f0, now);
        osc.frequency.exponentialRampToValueAtTime(f0 * 1.18, now + 0.09);
        osc.frequency.exponentialRampToValueAtTime(f0 * 0.94, now + 0.21);
        f.type = "lowpass"; f.frequency.value = 3400;
        var amp = active * 0.0075 * (1 - 0.3 * intimate);
        g.gain.setValueAtTime(0.0001, now);
        g.gain.linearRampToValueAtTime(amp, now + 0.03);
        g.gain.exponentialRampToValueAtTime(0.0001, now + 0.26);
        osc.connect(f); f.connect(g); g.connect(s.dest);
        osc.start(now); osc.stop(now + 0.28);
      }
    } catch (e) { /* audio context unavailable */ }
  },
  // The street's place beds (9 Dec 2026): real CC0 field recordings looped seamlessly (tools/audio/ambience_loops.py), each
  // heard only near its place, well under the score: water at the well in Old Kiln Square, fire at the forge and the two
  // ovens (banked and quieter at night), the open breeze on the High Parapet. A side-scroller hears by distance along the
  // street; every change is a smooth gain target, so nothing pops. Beds are fetched the first time they are wanted.
  OchreZoneBeds: function (listenerX, onParapet, hourIndex, masterGain, paused) {
    try {
      if (typeof WEBAudio === "undefined" || !WEBAudio.audioContext) return;
      var ctx = WEBAudio.audioContext;
      if (ctx.state !== "running") return;
      var z = ctx.__ochreZones;
      if (!z) {
        var urls = (typeof window !== "undefined" && window.ochreAmbience) || null;
        if (!urls) return;
        var dest = ctx.__ochreMuffle ? ctx.__ochreMuffle.lp : ctx.destination;
        z = ctx.__ochreZones = { beds: {} };
        Object.keys(urls).forEach(function (k) {
          var g = ctx.createGain(); g.gain.value = 0; g.connect(dest);
          var bed = z.beds[k] = { gain: g, src: null };
          fetch(urls[k]).then(function (r) { if (!r.ok) throw new Error("HTTP " + r.status); return r.arrayBuffer(); })
            .then(function (b) { return ctx.decodeAudioData(b); })
            .then(function (buf) {
              var src = ctx.createBufferSource(); src.buffer = buf; src.loop = true; src.connect(g);
              src.start(0, Math.random() * buf.duration); bed.src = src;
            })
            .catch(function (e) { console.info("Ochrebound: the " + k + " bed is not playing (" + e + ")"); });
        });
      }
      var now = ctx.currentTime, m = paused ? 0 : Math.max(0, Math.min(1, masterGain));
      var night = hourIndex === 4, up = onParapet !== 0;
      var near = function (cx, r) { var d = Math.abs(listenerX - cx) / r; return d >= 1 ? 0 : (1 - d) * (1 - d); };
      var want = {
        water: up ? 0 : near(35.0, 8.0) * (night ? 0.75 : 1) * 0.40,
        fire: up ? 0 : Math.max(near(20.3, 5.5), near(29.1, 5.0), near(45.9, 4.5)) * (night ? 0.55 : 1) * 0.42,
        breeze: up ? 0.40 : 0
      };
      for (var k in z.beds) {
        var v = (want[k] || 0) * m;
        z.beds[k].gain.gain.setTargetAtTime(v, now, 0.6);
      }
    } catch (e) { console.info("Ochrebound: place beds unavailable (" + e + ")"); }
  },
  // The same three beds while the title's camera is turned (TurnMix.cs): each has a second way out with its own level and
  // side, so the street's own mix above never hears of it. Nothing is fetched here: a bed that is not up yet stays silent.
  OchreTurnBeds: function (water, waterPan, fire, firePan, breeze) {
    try {
      var ctx = typeof WEBAudio !== "undefined" && WEBAudio.audioContext, z = ctx && ctx.__ochreZones;
      if (!z || ctx.state !== "running") return;
      var now = ctx.currentTime, turn = function (k, level, pan) {
        var b = z.beds[k]; if (!b) return;
        if (!b.turn) {
          if (!b.src || level <= 0) return;
          b.turn = ctx.createGain(); b.turn.gain.value = 0; b.side = ctx.createStereoPanner ? ctx.createStereoPanner() : null;
          b.src.connect(b.turn); var dest = ctx.__ochreMuffle ? ctx.__ochreMuffle.lp : ctx.destination;
          if (b.side) { b.turn.connect(b.side); b.side.connect(dest); } else b.turn.connect(dest);
        }
        b.turn.gain.setTargetAtTime(Math.max(0, Math.min(.5, level)), now, .35);
        if (b.side) b.side.pan.setTargetAtTime(Math.max(-.8, Math.min(.8, pan)), now, .12);
      };
      turn("water", water, waterPan); turn("fire", fire, firePan); turn("breeze", breeze, 0);
    } catch (e) { console.info("Ochrebound: the turned beds are unavailable (" + e + ")"); }
  },
  OchreFoleyStep: function (surfaceId, strength, gain) {
    try {
      if (typeof WEBAudio === "undefined" || !WEBAudio.audioContext) return;
      var ctx = WEBAudio.audioContext;
      if (ctx.state !== "running" || !ctx.__ochreScape || gain <= 0.001) return;
      var s = ctx.__ochreScape, now = ctx.currentTime;
      var src = ctx.createBufferSource(); src.buffer = s.buf;
      var flt = ctx.createBiquadFilter(), g = ctx.createGain();
      // 0 stone, 1 stairs, 2 grass, 3 hollow wood, 4 damp/puddle, 5 chalk
      var hz = surfaceId === 1 ? 1150 : surfaceId === 2 ? 1550 : surfaceId === 3 ? 310 : surfaceId === 4 ? 1850 : surfaceId === 5 ? 940 : 680;
      var q  = surfaceId === 3 ? 2.4 : surfaceId === 4 ? 1.1 : 1.4;
      var dur = surfaceId === 4 ? 0.075 : surfaceId === 2 ? 0.065 : 0.048;
      var lvl = (surfaceId === 3 ? 0.030 : surfaceId === 4 ? 0.028 : surfaceId === 2 ? 0.016 : 0.022) * Math.max(0.3, Math.min(1.2, strength)) * gain;
      flt.type = surfaceId === 2 ? "highpass" : "bandpass";
      flt.frequency.value = hz * (0.93 + Math.random() * 0.14);
      flt.Q.value = q;
      g.gain.setValueAtTime(0.0001, now);
      g.gain.linearRampToValueAtTime(lvl, now + 0.006);
      g.gain.exponentialRampToValueAtTime(0.0001, now + dur);
      src.connect(flt); flt.connect(g); g.connect(s.dest);
      src.start(now, Math.random() * 3.5, dur + 0.02);
    } catch (e) { /* audio context unavailable */ }
  },
  // Distant rolling mountain-basin thunder (NightStorm): deep sub-bass rumble + echoing canyon tail, panned gently
  // toward the storm cell behind the aqueduct. Zero external audio downloads, strictly obeys master/ambience gain & pause muffle.
  OchreThunderRoll: function (strength, pan, gain) {
    try {
      if (typeof WEBAudio === "undefined" || !WEBAudio.audioContext) return;
      var ctx = WEBAudio.audioContext;
      if (ctx.state !== "running" || !ctx.__ochreScape || gain <= 0.002) return;
      var s = ctx.__ochreScape, now = ctx.currentTime;
      var amp = Math.max(0, Math.min(1, strength)) * Math.max(0, Math.min(1, gain)) * 0.26;
      if (amp <= 0.001) return;
      var out = s.dest;
      if (typeof ctx.createStereoPanner === "function") {
        var pn = ctx.createStereoPanner();
        pn.pan.value = Math.max(-0.8, Math.min(0.8, pan));
        pn.connect(s.dest);
        out = pn;
      }
      // Primary low canyon roll (46-110 Hz) + distant rolling echo 0.9 s later
      var layers = [
        { delay: 0.00, dur: 4.4, hzStart: 135, hzEnd: 52, q: 1.3, vol: amp },
        { delay: 0.78, dur: 3.9, hzStart: 92,  hzEnd: 42, q: 1.1, vol: amp * 0.62 }
      ];
      for (var k = 0; k < layers.length; k++) {
        var L = layers[k];
        var src = ctx.createBufferSource(); src.buffer = s.buf; src.loop = true;
        var lp = ctx.createBiquadFilter(); lp.type = "lowpass"; lp.Q.value = L.q;
        lp.frequency.setValueAtTime(L.hzStart, now + L.delay);
        lp.frequency.exponentialRampToValueAtTime(L.hzEnd, now + L.delay + L.dur);
        var g = ctx.createGain();
        g.gain.setValueAtTime(0.0001, now + L.delay);
        g.gain.linearRampToValueAtTime(L.vol, now + L.delay + 0.42);
        g.gain.exponentialRampToValueAtTime(L.vol * 0.48, now + L.delay + 1.65);
        g.gain.exponentialRampToValueAtTime(0.0001, now + L.delay + L.dur);
        src.connect(lp); lp.connect(g); g.connect(out);
        src.start(now + L.delay, Math.random() * 2.5, L.dur + 0.08);
      }
    } catch (e) { /* audio context unavailable */ }
  },
});
