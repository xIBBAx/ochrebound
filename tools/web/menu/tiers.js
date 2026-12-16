// The quality tiers, for the page (28 Nov 2026): the same rules as Runtime/Core/Performance/QualityTiers.cs
// (HardwareClassifier.Classify + Settings + TierResolver for the canvas), so the page sizes the canvas before the engine
// starts exactly as the engine will. Checked against the C# test machines by tools/web/tier_check.mjs.
(function (root) {
  "use strict";
  const LABEL = ["Eco", "Laptop Cool", "Balanced", "Painterly High"];
  const MAX_DPR = [1.0, 1.25, 1.5, 4.0];   // Painterly High: the display's native pixels (QualityTiers.cs NativeDpr), the editor's image
  const FPS = [30, 45, 60, 60];
  const SCALE = [0.65, 0.80, 0.90, 1.0];
  const PRINT = ["Off", "Still grain", "Full", "Full"];
  const MOTION = ["Minimal", "Standard", "Full", "Full"];
  // a CHOSEN Painterly High renders at least as wide as the editor's Game view (4K UHD) and the browser scales it down:
  // the web shows the image the owner sees in Unity (QualityTiers.cs EditorReferenceWidth; Auto never supersamples)
  const EDITOR_WIDTH = 3840, MAX_SUPERSAMPLE = 2;

  // p: { cores, memMB, gpu, webTier (-1 unknown), noBptc, smallMaxTex } as the browser reports them
  function classify(p) {
    const g = String(p.gpu || "").toLowerCase(), has = (k) => g.indexOf(k) >= 0;
    if (has("swiftshader") || has("llvmpipe") || has("softpipe") || has("basic render") || has("software adapter") || has("mesa offscreen") || has("microsoft basic"))
      return { tier: 0, why: "software renderer" };
    const arc = has("intel arc") || has("intel(r) arc") || has(" arc(tm)");
    const apple = has("apple m1") || has("apple m2") || has("apple m3") || has("apple m4") || has("apple m5") || has("apple gpu");
    const integrated = !arc && !apple && ((has("intel") && (has("hd graphics") || has("uhd") || has("iris") || has("xe graphics") || has("(r) graphics")))
      || has("radeon(tm) graphics") || has("radeon graphics") || has("vega 3") || has("vega 6") || has("vega 8") || has("vega 10") || has("vega 11") || has("radeon(tm) r"));
    const dedicated = has("geforce") || has("rtx") || has("gtx") || has("quadro") || has("radeon rx") || has("radeon pro") || arc || (has("nvidia") && !has("tegra"));
    const roomyMem = p.memMB === 0 || p.memMB >= 8192;   // Firefox & Safari omit navigator.deviceMemory (0 = unknown, not < 8 GB)
    let tier, why;
    if (integrated) {
      const weak = (p.cores > 0 && p.cores <= 4) || (p.memMB > 0 && p.memMB <= 4096);
      tier = weak ? 0 : 1; why = weak ? "integrated graphics, few threads or little memory" : "integrated graphics";
    } else if (apple) {
      const pro = has("pro") || has("max") || has("ultra") || p.cores >= 10;
      if (pro && roomyMem) { tier = 3; why = "Apple Silicon graphics"; }
      else if (p.cores >= 8 || p.cores === 0) { tier = 2; why = "Apple Silicon graphics"; }
      else { tier = 1; why = "Apple Silicon graphics"; }
    } else if (dedicated) {
      if (p.cores >= 8 && roomyMem) { tier = 3; why = "dedicated graphics, plenty of memory and threads"; }
      else { tier = 2; why = "dedicated graphics"; }
    } else {
      tier = p.cores >= 8 && roomyMem ? 2 : 1; why = "graphics not identified";
    }
    if (p.webTier >= 0) {
      const cap = Math.max(0, Math.min(3, p.webTier));
      if (cap < tier) { tier = cap; why += ", browser benchmark tier " + p.webTier; }
    }
    return applyEnvironment(tier, why, p);
  }

  // Live battery, open-tab, Compute Pressure / LoAF contention, heap pressure, GPU texture capability & context-recovery caps
  // (lockstep parity with Runtime/Core/Performance/QualityTiers.cs HardwareClassifier.ApplyEnvironment).
  function applyEnvironment(tier, why, p) {
    let t = tier, r = why || "";
    if (p.noBptc && t > 1) { t = 1; r += ", no BC7 hardware compression"; }
    if (p.smallMaxTex && t > 1) { t = 1; r += ", 4K texture size limit"; }
    if (p.batteryKnown && p.lowBattery && t > 0) { t = 0; r += ", low battery"; }
    else if (p.batteryKnown && p.onBattery && t > 1) { t = 1; r += ", on battery"; }
    const tabs = p.tabs | 0;
    if (tabs >= 3 && t > 0) { t = 0; r += ", " + tabs + " game tabs open"; }
    else if (tabs === 2 && t > 1) { t = 1; r += ", 2 game tabs open"; }
    const pr = p.pressure | 0;
    if (pr >= 3 && t > 0) { t = 0; r += ", critical system load"; }
    else if (pr === 2 && t > 1) { t = 1; r += ", heavy browser load"; }
    else if (pr === 1 && t > 2) { t = 2; r += ", browser load"; }
    if (p.memPressure) {
      const cap = t <= 1 ? 0 : 1;
      if (cap < t) { t = cap; r += ", memory pressure"; }
    }
    if (p.ctxLost) {
      const cap = t <= 1 ? 0 : 1;
      if (cap < t) { t = cap; r += ", graphics recovery"; }
    }
    return { tier: t, why: r };
  }

  // the tier actually played: a fixed preset wins; Auto = the machine's
  function active(quality, detected) { return quality >= 0 && quality <= 3 ? quality : detected; }

  // Cool laptop display state: explicit On wins, otherwise Eco and Laptop Cool already enforce the thermal envelope
  function coolLaptopLabel(opt, detected) {
    if (opt && opt.cool_laptop) return "On";
    return active(opt ? opt.quality : -1, detected) <= 1 ? "On (from preset)" : "Off";
  }

  // the canvas's pixel-ratio ceiling for the chosen options (Cool laptop mode holds it at 1.25)
  function maxDpr(opt, detected) {
    let d = MAX_DPR[active(opt.quality, detected)];
    if (opt.cool_laptop) d = Math.min(d, 1.25);
    return d;
  }

  // the canvas's backing-store ratio at boot, as HardwareProbe.jslib OchreSetMaxDpr sets it in play
  function canvasRatio(opt, detected, deviceDpr, cssW) {
    const dev = deviceDpr || 1, ceiling = maxDpr(opt, detected);
    let d = Math.min(dev, ceiling);
    if (opt.quality === 3 && !opt.cool_laptop) d = Math.min(Math.max(d, Math.min(MAX_SUPERSAMPLE * dev, EDITOR_WIDTH / Math.max(1, cssW || 1920))), Math.max(ceiling, dev));
    return Math.max(0.5, d);
  }

  // resolved effective settings matching Runtime/Core/Performance/QualityTiers.TierResolver.Resolve
  function resolve(opt, detected) {
    const tier = active(opt.quality, detected);
    let fps = opt.fps_cap === 0 || opt.fps_cap === 30 || opt.fps_cap === 45 || opt.fps_cap === 60 ? opt.fps_cap : FPS[tier];
    let scale = opt.render_scale > 0 ? Math.max(0.5, Math.min(1, opt.render_scale)) : SCALE[tier];
    let dpr = MAX_DPR[tier];
    if (opt.cool_laptop) {
      fps = fps === 0 ? 45 : Math.min(fps, 45);
      scale = Math.min(scale, 0.8);
      dpr = Math.min(dpr, 1.25);
    }
    const ss = opt.quality === 3 && !opt.cool_laptop ? EDITOR_WIDTH : 0;
    return { tier, fps, scale, dpr, ss };
  }

  // A cold WebGL start can miss several paints at a time. Fit the intervals
  // to whole display ticks. Require four actual single ticks, so a short
  // outlier cannot double the rate. Ignore long loader or tab suspensions.
  function refreshRate(timestamps) {
    const gaps = [];
    for (let i = 1; i < timestamps.length; i++) {
      const gap = timestamps[i] - timestamps[i - 1];
      if (gap > 1.75 && gap < 68) gaps.push(gap);
    }
    if (gaps.length < 10) return 0;
    let best = 0, rate = 0;
    for (const period of gaps) {
      const tolerance = Math.max(.32, period * .05);
      let singles = 0, count = 0, ticks = 0, time = 0;
      for (const gap of gaps) {
        const n = Math.round(gap / period);
        if (n < 1 || n > 10 || Math.abs(gap - period * n) > tolerance) continue;
        if (n === 1) singles++;
        count++; ticks += n; time += gap;
      }
      if (singles >= 4 && count > best) {
        best = count;
        rate = Math.round(1000 * ticks / time);
      }
    }
    if (best < gaps.length * .6) return 0;
    // Average complete refreshes again around the consensus. Rounding a
    // single 6.9 ms gap to 145 Hz would select the wrong frame divisor.
    let ticks = 0, time = 0;
    for (const gap of gaps) {
      const steps = Math.round(gap * rate / 1000);
      if (steps && Math.abs(steps - gap * rate / 1000) < .20) {
        ticks += steps;
        time += gap;
      }
    }
    return time ? Math.round(1000 * ticks / time) : 0;
  }

  root.OchreTiers = { refreshRate, LABEL, MAX_DPR, FPS, SCALE, PRINT, MOTION, EDITOR_WIDTH, classify, applyEnvironment, active, coolLaptopLabel, maxDpr, canvasRatio, resolve };
})(typeof window !== "undefined" ? window : globalThis);
