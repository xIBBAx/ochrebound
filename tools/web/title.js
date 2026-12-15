  // One DOM lockup across the paper and the Unity camera. The lens samples numbers, never JSON per frame.
  const title = $("title"), cv = $("cv"), nib = $("nib");
  const phases = ["Boot", "Idle", "Hover", "Attract", "Options", "Folio", "TransitionOut", "Wander"];
  const pane = window.ochreWindow = {
    active: false, intent: 0, x: .5, y: .5, last: 0, entry: 0, calm: false, keyed: false, asleep: document.hidden,
    changed(state) { title.dataset.state = phases[state]; }
  };
  const filmSkipped = () => lsGet("ochre.film") !== "play";
  const printInfo = document.createTextNode("");
  $("impression").prepend(printInfo);
  function titleSettings() {
    const tier = activeTier();
    title.classList.toggle("night", opt.sun_hour === 4);
    pane.calm = calmNow() || tier === 0;
    title.classList.toggle("quiet", pane.calm);
    title.classList.toggle("cool", tier === 1);
    $("hour").textContent = opt.hour_clock ? "Local time" :
      ["Golden afternoon", "Early morning", "Amber dusk", "Silver overcast", "Night"][opt.sun_hour || 0];
    printInfo.data = T.LABEL[tier] + "  ·  Build " + M.build.slice(0, 7);
  }

  // Grid is computed only at layout boundaries. Never round a transformed element on every frame.
  const grid = v => Math.round(v / 4) * 4;
  function composeTitle() {
    const w = innerWidth, h = innerHeight;
    const short = h < 704, narrow = w < 1050;
    const left = grid(w * .0715);
    const top = grid(h * (short ? .155 : h < 820 ? .208 : .214));
    const measure = grid(Math.min(w * (narrow ? .41 : h < 820 && !short ? .316 : .321), h * .64));
    const step = grid(Math.max(40, Math.min(88, h / 14, w / 20, h >= 1000 ? 72 : 64)));
    const list = grid(Math.min(h * (short ? .333 : h < 820 ? .396 : .392), h - step * 4 - (short ? 72 : 154)));
    const scale = Math.min(1.25, opt.ui_scale || 1);
    const small = Math.max(16, Math.min(24, grid(Math.min(h * .018, w * .014) * scale)));
    const tokens = { left, top, measure, cap:8 * Math.round(measure * .08723 / 8), list, step,
      hem:grid(short ? 12 : h * .0525), small, action:Math.max(20, grid(Math.min(step * .396, w * .018) * scale)),
      lead:Math.max(32, grid(Math.min(step * .79, w * .034) * scale)) };
    for (const name in tokens) title.style.setProperty("--" + name, tokens[name] + "px");
    $("game").style.setProperty("--fill", String(Math.max(1, h * 16 / (w * 9), w * 9 / (h * 21))));
  }
  window.addEventListener("resize", composeTitle, { passive:true });
  composeTitle();

  let starting = false;
  async function startTitle() {
    if (starting || busy || leaving || deviceInfo.isMobile) return;
    starting = pane.active = true;
    pane.last = 0;
    mark("menu-boot");
    const sketch = new Image();
    sketch.alt = "";
    sketch.fetchPriority = "high";
    sketch.src = "menu/folio-1280.webp";
    sketch.decode().then(() => {
      if (!engineUp) $("underdrawing").append(sketch);
    }).catch(e => console.warn("Ochrebound: the opening drawing was unavailable", e));
    $("game").classList.add("framed");
    try {
      bench();
      prefetch();
      await bootGame(true);
      await nextFrames();
      loadAt(1, 250);
      push(opt);
      titleSettings();
      title.classList.add("ready");
      touchTitle();
      title.setAttribute("aria-busy", "false");
      $("menu").inert = $("foot-l").inert = false;
      mark("menu-ready");
      padStart();
    } catch (e) {
      if (!$("lost").hidden) return;
      $("l-title").textContent = "THE STREET COULD NOT OPEN";
      $("l-say").textContent = "Check the connection and reload to try again.";
      showLost();
      console.error("Ochrebound: street unavailable", e);
    }
  }
  function returnTitle() {
    title.getAnimations({subtree:true}).forEach(a => a.cancel());
    cv.getAnimations().forEach(a => a.cancel());
    title.classList.remove("departing", "pointing");
    $("menu").inert = $("foot-l").inert = false;
    $("game").classList.add("framed");
    pane.active = true; pane.intent = 0; pane.x = pane.y = .5;
    touchTitle();
    titleSettings();
    sendTo("Ochrebound Menu", "PageHold", "");
    sendTo("Ochrebound Governor", "PageBackdrop", "0");
    title.classList.add("ready");
  }
  function touchTitle() {
    if (!title.classList.contains("ready")) return;
    pane.last = performance.now();
  }
  let anchorX = -10, anchorY = -10;
  function moveNib(e) {
    if (!pane.active || busy || page !== "title" || e.pointerType === "touch") return;
    // Keep the nib exact, but reject device noise before changing input mode or waking the street.
    const dx = e.clientX - anchorX, dy = e.clientY - anchorY;
    if (dx * dx + dy * dy > 9) {
      anchorX = e.clientX; anchorY = e.clientY;
      pane.keyed = false;
      if (pane.intent < 2) {
        const target = e.target.closest("#menu button, #foot-l button, #foot-l a");
        if (target) hoverStrike(target);
        else { pointed = null; pane.intent = 0; }
      }
      touchTitle();
    }
    if (pane.keyed) return;
    pane.x = e.clientX / innerWidth;
    pane.y = e.clientY / innerHeight;
    nib.style.transform = "translate3d(" + Math.round(e.clientX) + "px," + Math.round(e.clientY) + "px,0)";
    title.classList.add("pointing");
  }
  title.addEventListener("pointermove", moveNib, { passive:true });
  title.addEventListener("pointerleave", () => { title.classList.remove("pointing"); pane.x = pane.y = .5; });
  function titleFocus() {
    pane.asleep = document.hidden || !document.hasFocus();
    if (!pane.active) return;
    if (pane.asleep) title.classList.remove("pointing");
    touchTitle();
  }
  document.addEventListener("visibilitychange", titleFocus);
  window.addEventListener("blur", titleFocus);
  window.addEventListener("focus", titleFocus);
  function titleKeys() {
    if (!pane.active || busy) return;
    pane.keyed = true;
    title.classList.remove("pointing");
    pane.x = pane.y = .5;
    touchTitle();
  }
  window.addEventListener("keydown", e => {
    if (!pane.active || busy || e.metaKey || e.ctrlKey || e.altKey) return;
    titleKeys(); unlockWood();
  }, true);
  title.addEventListener("pointerdown", e => {
    if (!pane.active || busy) return;
    pane.keyed = false;
    if (e.pointerType === "touch") title.classList.remove("pointing");
    touchTitle(); unlockWood();
  }, true);

  // Short, rounded attacks. A damped wooden body and a trace of paper, normalised once per context.
  let wood, stamp, tap, pointed;
  function contact(ctx, confirm) {
    const sr = ctx.sampleRate, n = Math.ceil(sr * (confirm ? .32 : .075));
    const buffer = ctx.createBuffer(1, n, sr), data = buffer.getChannelData(0);
    let peak = 0, grain = 0, seed = 519;
    for (let i = 0; i < n; i++) {
      const t = i / sr, f = confirm ? 166 : 372;
      seed = (Math.imul(1664525, seed) + 1013904223) >>> 0;
      grain = grain * .86 + (seed / 2147483648 - 1) * .14;
      const a = Math.PI * 2 * f * t;
      const body = Math.sin(a) + .34 * Math.sin(a * 1.503) + .17 * Math.sin(a * 2.27);
      const attack = (1 - Math.exp(-t * 680)) * Math.exp(-t * (confirm ? 18 : 80));
      const second = confirm && t > .048 ? .3 * Math.sin((t - .048) * 1570) * Math.exp(-28 * (t - .048)) : 0;
      data[i] = (body + grain * .88) * attack + second;
      peak = Math.max(peak, Math.abs(data[i]));
    }
    for (let i = 0; i < n; i++) data[i] /= peak;
    return buffer;
  }
  function unlockWood() {
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC || opt.master <= 0 || opt.soundtrack === 2) return;
    if (!wood) {
      try {
        wood = new AC();
        tap = contact(wood, false); stamp = contact(wood, true);
      } catch (e) {
        wood = null;
        console.warn("Ochrebound: sound is unavailable", e);
        return;
      }
    }
    if (wood.state === "suspended") wood.resume().catch(() => { /* Wait for another user gesture. */ });
  }
  function strike(confirm) {
    if (opt.master <= 0 || opt.soundtrack === 2 || document.hidden) return;
    if (!wood || (!confirm && wood.state === "suspended")) return;
    const hit = wood.createBufferSource(), level = wood.createGain();
    hit.buffer = confirm ? stamp : tap;
    hit.playbackRate.value = .97 + Math.random() * .06;
    level.gain.value = Math.pow(10, (confirm ? -14 : -16) / 20) * Math.min(1, opt.master);
    const body = wood.createBiquadFilter();
    body.type = "lowpass";
    body.frequency.value = (confirm ? 1750 : 2550) + Math.random() * 360;
    body.Q.value = -3;
    hit.connect(level); level.connect(body); body.connect(wood.destination);
    hit.onended = () => { hit.disconnect(); level.disconnect(); body.disconnect(); };
    hit.start();
  }
  function hoverStrike(target) {
    if (busy || page !== "title" || pointed === target) return;
    pointed = target; pane.intent = 1; touchTitle(); strike(false);
  }
  for (const target of lists.title()) {
    target.addEventListener("pointerenter", e => {
      if (e.pointerType !== "touch" && hoverOk() && !pane.keyed) hoverStrike(target);
    });
    target.addEventListener("pointermove", () => {
      if (hoverOk() && !pane.keyed && pointed !== target) hoverStrike(target);
    });
    target.addEventListener("focus", () => hoverStrike(target));
    const out = () => {
      if (pointed !== target) return;
      pointed = null;
      if (pane.intent === 1) pane.intent = 0;
    };
    target.addEventListener("pointerleave", out);
    target.addEventListener("blur", out);
  }

  // The same live Unity draw goes from held to playable. Only the paper and its framing move in CSS.
  async function enterStreet(mode) {
    if (!engineUp || busy) return;
    busy = leaving = true;
    const wander = mode === "wander";
    mark(mode);
    pane.entry = performance.now(); pane.intent = wander ? 4 : 3;
    pendingMode = mode; menuTheme(false, wander ? 1900 : 450); clearLockedNote();
    if (!wander) pauseEnable(true);
    title.classList.add("departing");
    $("words").inert = $("foot-l").inert = true;
    const duration = wander ? 1500 : 350;
    // Unity sizes the backing store from the transformed canvas bounds. A compositor
    // zoom must not reallocate the render target on every frame of the move.
    const module = unity.Module;
    const matching = module.matchWebGLToCanvasSize;
    const animations = [];
    const animate = (node, frames, ms, delay, easing) => {
      const a = node.animate(frames, {duration:ms, delay, easing, fill:"forwards"});
      animations.push(a);
      return a;
    };
    const lift = "cubic-bezier(.22,.06,.39,1)";
    for (const node of title.querySelectorAll("#printer,#mark,#creed,.word,#foot-l,#note,#air")) {
      const chosen = node.id === mode || !wander && node.id === "sound";
      animate(node, [{opacity:getComputedStyle(node).opacity},{opacity:0}], wander && chosen ? 410 : 255, wander && chosen ? 215 : 0, lift);
    }
    if (wander && !pane.calm) {
      module.matchWebGLToCanvasSize = false;
      const fill = getComputedStyle($("game")).getPropertyValue("--fill") * 1;
      animate(cv, [{transform:"scale("+fill+")"}, {transform:"scale("+(fill * 1.045)+")",offset:.56},
        {transform:"scale(1)"}], duration, 0, "cubic-bezier(.33,0,.42,1)");
    }
    const exposure = animate($("scrim"), [{opacity:1}, {opacity:0}], wander ? 615 : duration, wander ? 885 : 0, lift);
    try {
      await exposure.finished;
      title.hidden = true;
    } finally {
      $("game").classList.remove("framed");
      for (const a of animations) a.cancel();
      module.matchWebGLToCanvasSize = matching;
    }
    sendMode(mode);
    pane.active = false;
    pane.changed(wander ? 7 : 5);
    mark(wander ? "playable" : "folio-ready");
    arrived(mode);
    focusGame();
    if (wander) pauseEnable(true);
    if (navigator.onLine === false) pauseHold(true, "Waiting for the connection…");
  }
