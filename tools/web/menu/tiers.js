// The quality tiers, for the page (28 Nov 2026): the same rules as Runtime/Core/Performance/QualityTiers.cs
// (HardwareClassifier.Classify + Settings + TierResolver for the canvas), so the page sizes the canvas before the engine
// starts exactly as the engine will. Checked against the C# test machines by tools/web/tier_check.mjs.
(function (root) {
  "use strict";
  const LABEL = ["Eco", "Laptop Cool", "Balanced", "Painterly High"];
  const MAX_DPR = [1.0, 1.25, 1.5, 2.0];
  const FPS = [30, 45, 60, 60];
  const SCALE = [0.65, 0.80, 0.90, 1.0];
  const PRINT = ["Off", "Still grain", "Full", "Full"];
  const MOTION = ["Minimal", "Standard", "Full", "Full"];

  // p: { cores, memMB, gpu, webTier (-1 unknown) } as the browser reports them
  function classify(p) {
    const g = String(p.gpu || "").toLowerCase(), has = (k) => g.indexOf(k) >= 0;
    if (has("swiftshader") || has("llvmpipe") || has("softpipe") || has("basic render") || has("software adapter") || has("mesa offscreen") || has("microsoft basic"))
      return { tier: 0, why: "software renderer" };
    const arc = has("intel arc") || has("intel(r) arc") || has(" arc(tm)");
    const integrated = !arc && ((has("intel") && (has("hd graphics") || has("uhd") || has("iris") || has("xe graphics") || has("(r) graphics")))
      || has("radeon(tm) graphics") || has("radeon graphics") || has("vega 3") || has("vega 6") || has("vega 8") || has("vega 10") || has("vega 11") || has("radeon(tm) r"));
    const dedicated = has("geforce") || has("rtx") || has("gtx") || has("quadro") || has("radeon rx") || has("radeon pro") || arc || (has("nvidia") && !has("tegra"));
    let tier, why;
    if (integrated) {
      const weak = (p.cores > 0 && p.cores <= 4) || (p.memMB > 0 && p.memMB <= 4096);
      tier = weak ? 0 : 1; why = weak ? "integrated graphics, few threads or little memory" : "integrated graphics";
    } else if (dedicated) {
      if (p.cores >= 8 && p.memMB >= 8192) { tier = 3; why = "dedicated graphics, plenty of memory and threads"; }
      else { tier = 2; why = "dedicated graphics"; }
    } else {
      tier = p.cores >= 8 && p.memMB >= 8192 ? 2 : 1; why = "graphics not identified";
    }
    if (p.webTier >= 0) {
      const cap = Math.max(0, Math.min(3, p.webTier));
      if (cap < tier) { tier = cap; why += ", browser benchmark tier " + p.webTier; }
    }
    return { tier, why };
  }

  // the tier actually played: a fixed preset wins; Auto = the machine's
  function active(quality, detected) { return quality >= 0 && quality <= 3 ? quality : detected; }

  // the canvas's pixel-ratio ceiling for the chosen options (Cool laptop mode holds it at 1.25)
  function maxDpr(opt, detected) {
    let d = MAX_DPR[active(opt.quality, detected)];
    if (opt.cool_laptop) d = Math.min(d, 1.25);
    return d;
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
    return { tier, fps, scale, dpr };
  }

  root.OchreTiers = { LABEL, MAX_DPR, FPS, SCALE, PRINT, MOTION, classify, active, maxDpr, resolve };
})(typeof window !== "undefined" ? window : globalThis);
