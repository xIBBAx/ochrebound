  // One DOM lockup across the paper and the Unity camera. The lens samples numbers, never JSON per frame.
  const title = $("title"), cv = $("cv"), nib = $("nib");
  const phases = ["Boot", "Idle", "Hover", "Attract", "Options", "Folio", "TransitionOut", "Wander"];
  const pane = window.ochreWindow = {
    active: false, intent: 0, x: .5, y: .5, last: 0, entry: 0, calm: false, keyed: false, asleep: document.hidden,
    changed(state) { title.dataset.state = phases[state]; },
    draw: drawEntry, pose: drawJamb, beat:-1
  };
  const filmSkipped = () => lsGet("ochre.film") !== "play";
  function titleSettings() {
    const tier = activeTier();
    const light = window.ochreFolio.tint(opt);
    pane.calm = calmNow() || tier === 0;
    title.classList.toggle("quiet", pane.calm);
    title.classList.toggle("cool", tier === 1);
    $("hour").textContent = opt.hour_clock ? "Local time" :
      ["Golden afternoon", "Early morning", "Amber dusk", "Silver overcast", "Night of the Basin"][light];
    $("machine").title = T.LABEL[tier] + " · Build " + M.build.slice(0, 7);
  }

  // Grid is computed only at layout boundaries. Never round a transformed element on every frame.
  // The browser's bounding rectangle includes the compositor cover. Unity must size its
  // framebuffer from the untransformed layout box, including after an Options or DPR change.
  let fill = 1, canvasDpr = 0, logicalWidth = 0, logicalHeight = 0;
  function sizeCanvas(dpr) {
    canvasDpr = dpr;
    if (!logicalWidth || !logicalHeight || !canvasDpr) return;
    const width = Math.round(logicalWidth * dpr), height = Math.round(logicalHeight * dpr);
    if (cv.width !== width) cv.width = width;
    if (cv.height !== height) cv.height = height;
  }
  window.ochreSizeCanvas = sizeCanvas;
  function canvasBox() {
    logicalWidth = cv.clientWidth;
    logicalHeight = cv.clientHeight;
    sizeCanvas(canvasDpr);
  }
  if (window.ResizeObserver) new ResizeObserver(canvasBox).observe(cv);
  else window.addEventListener("resize", canvasBox);
  const marginal = $("marginal"), jamb = $("jamb");
  const rowsOnPaper = Array.from($("menu").querySelectorAll(".word"));
  let choice = 0, rowStep = 0, pos = 0, targetY = 0, velocity = 0, spring = 0, lastTick = 0;
  function positionMargin() {
    marginal.style.transform = "translate3d(0," + pos + "px,0)";
  }
  function springStep(now) {
    const dt = Math.max(0, Math.min(.033333, (now - lastTick) / 1000));
    const omega = 2 * Math.PI * 2.4, fall = Math.exp(-omega * dt);
    const rest = pos - targetY, gain = velocity + omega * rest;
    pos = targetY + (rest + gain * dt) * fall;
    velocity = (velocity - omega * gain * dt) * fall;
    lastTick = now;
    if (pane.calm || (Math.abs(pos - targetY) < .025 && Math.abs(velocity) < .25)) {
      spring = velocity = 0;
      pos = targetY;
    } else spring = requestAnimationFrame(springStep);
    positionMargin();
  }
  function selectMargin(button) {
    const row = rowsOnPaper.indexOf(button);
    if (row < 0) return;
    choice = row;
    targetY = choice * rowStep;
    if (pane.calm || !pane.active) {
      pos = targetY; velocity = 0; positionMargin();
    } else if (!spring && targetY !== pos) {
      lastTick = performance.now();
      spring = requestAnimationFrame(springStep);
    }
  }
  function composeTitle() {
    const w = innerWidth, h = innerHeight;
    const tokens = window.ochreFolio.place(opt);
    rowStep = tokens.step;
    pos = targetY = choice * rowStep;
    positionMargin();
    fill = Math.max(1, h * 16 / (w * 9), w * 9 / (h * 21));
    $("game").style.setProperty("--fill", String(fill));
  }
  window.addEventListener("resize", composeTitle, { passive:true });
  composeTitle();

  let starting = false;
  async function startTitle() {
    if (starting || busy || leaving || deviceInfo.isMobile) return;
    starting = pane.active = true;
    pane.last = 0;
    mark("menu-boot");
    $("game").classList.add("framed");
    try {
      bench();
      prefetch();
      // Prepare the short sounds under the paper. No playback or resume until a gesture.
      prepareWood();
      await bootGame(true);
      await nextFrames();
      loadAt(1, 250);
      push(opt);
      titleSettings();
      title.classList.add("light");
      // The first visible draw can precede deferred URP attachments. After applying
      // the selected settings, require three complete street renders (a fourth
      // Update), even when the browser refreshes faster than the engine.
      await new Promise((resolve, reject) => {
        let ticks = 0;
        const deadline = setTimeout(() => {
          pane.prime = null;
          reject(new Error("Street did not finish preparing"));
        }, 45000);
        pane.prime = () => {
          if (++ticks < 4) return;
          pane.prime = null;
          clearTimeout(deadline);
          resolve();
        };
      });
      // An early press must never contend with the first-light compositor.
      // A hidden tab will settle its animations on resume.
      await Promise.all($("underdrawing").getAnimations().map(a => a.finished.catch(() => {})));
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
    title.classList.add("light");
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
    if (e.pointerType === "touch") { title.classList.remove("pointing"); return; }
    if (!pane.active || busy || page !== "title") return;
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
    // TitleExposure follows the pointer with a 12/s spring. Bound the travel in
    // CSS pixels so a flick cannot carry a wider camera a whole pixel against
    // the cut in one step. The nib still follows the physical point exactly.
    const w = innerWidth, h = innerHeight;
    pane.x = .5 + (e.clientX / w - .5) * Math.min(1, 4.5 / (.013 * w));
    pane.y = .5 + (e.clientY / h - .5) * Math.min(1, 3 / (.004 * h));
    nib.style.transform = "translate3d(" + Math.round(e.clientX) + "px," + Math.round(e.clientY) + "px,0)";
    if (!title.classList.contains("pointing")) title.classList.add("pointing");
  }
  // Unity listens for mouse motion and releases on window, even under PageHold.
  // Keep the title's events here. The initial press still reaches the engine's
  // audio unlock listener, and the canvas receives its own input during play.
  function titleMouse(e) { e.stopPropagation(); }
  title.addEventListener("mousemove", titleMouse);
  title.addEventListener("mouseup", titleMouse);
  title.addEventListener("pointermove", moveNib, { passive:true });
  title.addEventListener("pointerleave", () => {
    if (busy) return;
    title.classList.remove("pointing"); pane.x = pane.y = .5;
  });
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
  let wood, stamp, tap, pointed, touchedWood = false;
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
  function prepareWood() {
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
  }
  function unlockWood() {
    if (opt.master <= 0 || opt.soundtrack === 2) return;
    if (!wood) prepareWood();
    if (!wood) return;
    touchedWood = true;
    if (wood.state === "suspended") wood.resume().catch(() => { /* Wait for another user gesture. */ });
  }
  function strike(confirm) {
    if (opt.master <= 0 || opt.soundtrack === 2 || document.hidden) return;
    if (!touchedWood || !wood || (!confirm && wood.state === "suspended")) return;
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

  // Unity advances the ink, the cover crop and the street together. These are all compositor
  // properties. The normal 16:9 canvas never scales. Wider/taller windows shed only the crop.
  const paper = $("scrim"), words = $("words"), foot = $("foot-l"), air = $("air");
  let resolveEntry;
  function easeEntry(t) {
    if (t <= 0) return 0;
    if (t >= 1) return 1;
    return t * t * t * (10 + t * (-15 + 6 * t));
  }
  const lead = $("wander");
  const supporting = [$("mark"), $("creed"), $("epigraph"), $("printer"), $("thread"),
    $("chapter"), $("sound"), $("opts"), $("note"), foot, air];
  let archX = 0, archY = 0, width = 0, height = 0;
  function placeJamb(dx, dy) {
    // Quantise only the near edge, below a twentieth of a CSS pixel.
    dx = Math.round(dx * 32) / 32;
    dy = Math.round(dy * 32) / 32;
    if (dx === archX && dy === archY) return;
    archX = dx; archY = dy;
    jamb.style.transform = "translate3d(" + dx + "px," + dy + "px,0)";
  }
  function drawJamb(offset, rise, beat) {
    pane.beat = beat;
    if (busy || pane.calm) return;
    placeJamb(-1.22 * (offset + .158) * innerWidth, .61 * rise * innerHeight);
  }
  function drawEntry(seconds, offset, rise) {
    if (!resolveEntry) return;
    const muted = 1 - easeEntry(seconds / .26);
    if (seconds < .31) for (const node of supporting) node.style.opacity = muted;
    lead.style.opacity = marginal.style.opacity = 1 - easeEntry((seconds - .16) / .26);
    paper.style.opacity = 1 - easeEntry((seconds - .42) / .73);
    if (!pane.calm) {
      const part = easeEntry((seconds - .12) / 1.14);
      const near = -1.22 * (offset + .158) - .04724 * part;
      placeJamb(width * near, height * .61 * rise);
    } else jamb.style.opacity = paper.style.opacity;
    if (fill > 1 || cv.style.transform)
      cv.style.transform = "translate3d(0,0,0) scale(" + (1 + (fill - 1) * (1 - easeEntry(seconds / 1.5))) + ")";
    if (seconds >= 1.5) resolveEntry();
  }

  async function enterStreet(mode) {
    if (!engineUp || busy) return;
    busy = leaving = true;
    const wander = mode === "wander";
    mark(mode);
    pane.entry = performance.now(); pane.intent = wander ? 4 : 3;
    pendingMode = mode; menuTheme(false, wander ? 1900 : 450); clearLockedNote();
    width = innerWidth; height = innerHeight;
    if (spring) { cancelAnimationFrame(spring); spring = velocity = 0; }
    title.classList.add("departing");
    words.inert = foot.inert = true;
    if (wander) {
      // PageMode runs inside the last Unity tick. A suspended tab cannot outrun its camera.
      await new Promise(resolve => { resolveEntry = resolve; });
      resolveEntry = null;
    } else {
      // The Sound Folio opens under PageHold. Its short fade keeps the stall guard active.
      pauseEnable(true);
      await title.animate([{opacity:1}, {opacity:0}], {duration:350, easing:"cubic-bezier(.22,.06,.39,1)"}).finished;
      sendMode(mode);
    }
    title.hidden = true;
    $("game").classList.remove("framed");
    cv.style.transform = "";
    for (const node of supporting) node.style.opacity = "";
    lead.style.opacity = marginal.style.opacity = paper.style.opacity = jamb.style.opacity = "";
    placeJamb(0, 0);
    pane.active = false;
    pane.changed(wander ? 7 : 5);
    mark(wander ? "playable" : "folio-ready");
    arrived(mode);
    focusGame();
    if (wander) pauseEnable(true);
  }
