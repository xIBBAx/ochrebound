  // One DOM lockup across the paper and the Unity camera. The lens samples numbers, never JSON per frame.
  const title = $("title"), cv = $("cv"), nib = $("nib");
  const phases = ["Boot", "Idle", "Hover", "Attract", "Options", "Folio", "TransitionOut", "Wander", "Turned"];
  const pane = window.ochreWindow = {
    active: false, intent: 0, x: .5, y: .5, last: 0, entry: 0, calm: false, keyed: false, asleep: document.hidden,
    lookX: 0, lookY: 0, muted: 1, paper: 1,                             // the turned head, and how far an entry has faded the page
    changed(state) { title.dataset.state = phases[state]; },
    draw: drawEntry, pose: drawJamb, beat:-1
  };
  function titleSettings() {
    const tier = activeTier();
    const light = window.ochreFolio.tint(opt);
    pane.calm = calmNow() || tier === 0;
    if (pane.calm) liftPrint();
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
    if (Spinner.showing("f0")) {
      const runner = $("f0"), scale = Math.max(.9, Math.min(2, h / 860));
      runner.style.left = tokens.left + "px";
      const span = Math.max(62, (tokens.measure - 48) / scale);
      runner.style.width = span + "px";
      runner.style.setProperty("--span", (span - 62) + "px");
      runner.style.setProperty("--print-scale", scale);
    }
    rowStep = tokens.step;
    pos = targetY = choice * rowStep;
    positionMargin();
    fill = Math.max(1, h * 16 / (w * 9), w * 9 / (h * 21));
    $("game").style.setProperty("--fill", String(fill));
  }
  window.addEventListener("resize", composeTitle, { passive:true });
  composeTitle();

  // The drawing is complete at first paint. A short moving print can occupy
  // the same sheet during the download, with no say in when the street opens.
  let printFilm;
  function liftPrint() {
    if (!printFilm) return;
    const film = printFilm;
    printFilm = null;
    film.onplaying = film.onerror = null;
    film.pause();
    film.remove();
    film.removeAttribute("src");
    film.load();
  }
  function printWhileLoading() {
    const net = navigator.connection;
    if (document.hidden || calmNow() || activeTier() < 2 || (net &&
        (net.saveData || ["slow-2g", "2g", "3g"].includes(net.effectiveType)))) return;
    const film = document.createElement("video");
    if (!film.canPlayType('video/mp4; codecs="avc1.64001f"')) return;
    printFilm = film;
    film.muted = film.playsInline = film.disablePictureInPicture = true;
    film.disableRemotePlayback = true;
    film.onerror = liftPrint;
    film.onplaying = () => {
      if (title.classList.contains("light") || calmNow()) return liftPrint();
      film.classList.add("developed");
    };
    $("underdrawing").append(film);
    film.src = title.classList.contains("night") ? "menu/print-night.mp4" : "menu/print-day.mp4";
    film.play().catch(liftPrint);
  }
  document.addEventListener("visibilitychange", () => { if (document.hidden) liftPrint(); });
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
      printWhileLoading();
      await bootGame(true);
      await nextFrames();
      push(opt);
      titleSettings();
      // The world the menu turns to is unpacked under the paper too, so that the first line anyone moves to turns the head.
      turn.prepare();
      if (turn.wanted >= 0) {
        loadAt(.985, 9000, "cubic-bezier(.2,.6,.3,1)");
        push({ ...opt, fps_cap:0 }, true);                              // a piece of it is unpacked on every frame: as many as the display has
        await turn.here(26000);
        push(opt);
      }
      loadAt(1, 250);
      if (printFilm) printFilm.pause();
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
      Spinner.fadePrint();
      // The first paint of the stall cover can block a press for two frames.
      // Give it the existing first-light interval and keep the same guard into play.
      pauseEnable(true);
      const lifting = [...$("underdrawing").getAnimations(), ...$("f0").getAnimations()];
      await Promise.all(lifting.map(a => a.finished.catch(() => {})));
      Spinner.hide("f0");
      liftPrint();
      title.classList.add("ready");
      touchTitle();
      title.setAttribute("aria-busy", "false");
      $("menu").inert = $("foot-l").inert = false;
      mark("menu-ready");
      if (typeof window.ochreMenuReady === "function") window.ochreMenuReady();
      padStart();
    } catch (e) {
      liftPrint();
      if (!$("lost").hidden) return;
      $("l-title").textContent = "THE STREET COULD NOT OPEN";
      $("l-say").textContent = "Check the connection and reload to try again.";
      showLost();
      console.error("Ochrebound: street unavailable", e);
    }
  }
  let lensPending = false;
  function restoreLens() {
    if (!lensPending) return;
    lensPending = false;
    $("game").classList.add("framed");
    sendTo("Ochrebound Menu", "PageHold", "");
    sendTo("Ochrebound Governor", "PageBackdrop", "0");
  }
  function returnTitle() {
    title.getAnimations({subtree:true}).forEach(a => a.cancel());
    cv.getAnimations().forEach(a => a.cancel());
    clearFolio();
    title.classList.remove("departing", "pointing");
    title.classList.add("light");
    $("menu").inert = $("foot-l").inert = false;
    lensPending = true;
    pane.active = true; pane.intent = 0; pane.x = pane.y = .5;
    touchTitle();
    titleSettings();
    if (pendingMode !== "soundtrack" || turn.turned) restoreLens();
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

  // Original Presshouse session, one stereo bank. Offsets and lengths in
  // seconds, then the peak in dB relative to full scale, before Master.
  const impressions = {
    wander:  [.040, 1.080, -14],
    chapter: [1.20, .430, -14],
    sound:   [1.72, 1.02, -14],
    opts:    [2.82, .340, -14],
    opening: [3.24, .720, -14],
    leaf:    [4.04, .215, -14],
    brush:   [4.34, .089, -16]
  };
  // The browser may resample the bank. Measure once at the actual rate,
  // well before the first action. Reject an empty or incomplete download.
  function prepareImpressions(buffer) {
    if (buffer.numberOfChannels !== 2 || buffer.duration < 4.43) return;
    const levels = {};
    const channels = [buffer.getChannelData(0), buffer.getChannelData(1)];
    for (const [name, [offset, length, db]] of Object.entries(impressions)) {
      const first = Math.round(offset * buffer.sampleRate);
      const end = first + Math.round(length * buffer.sampleRate);
      let peak = 0;
      for (const samples of channels)
        for (let i = first; i < end; i++) peak = Math.max(peak, Math.abs(samples[i]));
      if (!(peak > .1 && peak <= 1)) return;
      levels[name] = Math.pow(10, db / 20) / peak;
    }
    recording = { buffer, levels };
  }
  const voices = new Set();
  let wood, woodMix, recording, stamp, tap, pointed, touchedWood = false, brushed = -1, contactVolume = -1;
  // Keep a quiet contact available offline or while a slow decoder is busy.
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
    if (!AC || opt.master <= 0 || !effectsEnabled()) return;
    if (!wood) {
      try {
        wood = new AC();
        woodMix = wood.createGain();
        woodMix.gain.value = Math.max(0, Math.min(1, opt.master));
        contactVolume = woodMix.gain.value;
        woodMix.connect(wood.destination);
        tap = contact(wood, false); stamp = contact(wood, true);
        fetch("menu/impressions.ogg").then(r => {
          if (!r.ok) throw new Error("Menu recording unavailable");
          return r.arrayBuffer();
        }).then(bytes => wood.decodeAudioData(bytes)).then(prepareImpressions)
          .catch(() => { /* Use the contact buffers. Never replay a late click. */ });
      } catch (e) {
        wood = null;
        console.warn("Ochrebound: sound is unavailable", e);
        return;
      }
    }
  }
  function unlockWood() {
    if (opt.master <= 0 || !effectsEnabled()) return;
    if (!wood) prepareWood();
    if (!wood) return;
    touchedWood = true;
    if (wood.state === "suspended") wood.resume().catch(() => { /* Wait for another user gesture. */ });
  }
  function setContactLevel() {
    if (!woodMix) return;
    const volume = !effectsEnabled() || document.hidden ? 0 : Math.max(0, Math.min(1, opt.master));
    if (contactVolume === volume) return;
    contactVolume = volume;
    const gain = woodMix.gain, now = wood.currentTime;
    if (gain.cancelAndHoldAtTime) gain.cancelAndHoldAtTime(now);
    else { const previous = gain.value; gain.cancelScheduledValues(now); gain.setValueAtTime(previous, now); }
    gain.linearRampToValueAtTime(volume, now + .25);
  }
  document.addEventListener("visibilitychange", setContactLevel);
  function strike(name) {
    if (window.ochreUiSfx && window.ochreUiSfx.handled) return;
    if (opt.master <= 0 || !effectsEnabled() || document.hidden) return;
    const hover = name === "brush";
    if (!touchedWood || !wood || (hover && wood.state !== "running")) return;
    const now = wood.currentTime;
    if (hover && now - brushed < .085) return;
    brushed = now;
    setContactLevel();
    if (voices.size >= 3) {
      const oldest = voices.values().next().value;
      oldest.stop();
      voices.delete(oldest);
    }
    const hit = wood.createBufferSource(), level = wood.createGain();
    const [offset, length, db] = impressions[name];
    hit.buffer = recording ? recording.buffer : (hover ? tap : stamp);
    // Keep the old brush response and leave the pitched Folio chord in tune.
    const spread = hover ? .03 : .017;
    hit.playbackRate.value = name === "sound" ? 1 : 1 + (Math.random() * 2 - 1) * spread;
    level.gain.value = recording ? recording.levels[name] : Math.pow(10, db / 20);
    hit.connect(level);
    let body;
    if (hover || !recording) {
      body = wood.createBiquadFilter();
      body.type = "lowpass";
      body.frequency.value = (hover ? 2550 : 1750) + Math.random() * 360;
      body.Q.value = -3;
      level.connect(body); body.connect(woodMix);
    } else level.connect(woodMix);
    voices.add(hit);
    hit.onended = () => {
      voices.delete(hit); hit.disconnect(); level.disconnect();
      if (body) body.disconnect();
    };
    if (recording) hit.start(0, offset, length);
    else hit.start();
  }
  // One small printing gesture per material. Prepare the paths and curves
  // once, off the click path. No layout reads or per-frame callbacks.
  const cuts = new Map();
  const motions = {
    wander:  ["scale(.12,.65)", "scale(1.04,1.08)", "translate(5px,1px) scale(1,.8)"],
    chapter: ["scale(1.18,.65)", "scale(.92,1.1)", "scale(1,.93)"],
    sound:   ["scale(.9,.65) rotate(28deg)", "rotate(-5deg)", "translate(3px,-3px) rotate(10deg)"],
    opts:    ["translate(6px,-5px) rotate(16deg)", "rotate(-8deg)", "rotate(-4deg)"],
    opening: ["translate(-6px,5px) rotate(5deg)", "translate(6px,-3px)", "translate(32px,-17px) rotate(-12deg)"]
  };
  for (const svg of title.querySelectorAll(".imprint")) {
    const button = svg.parentElement;
    const poses = motions[button.id];
    const ms = button.id === "wander" ? 430 : button.id === "chapter" ? 470 : 285;
    const tracks = Array.from(svg.children, (shape, i) => {
      const [from, middle, to] = i === 2 && button.id !== "sound"
        ? ["translate(-10px,9px) scale(.7)", "translate(0,0)", "translate(12px,7px)"]
        : poses;
      return new Animation(new KeyframeEffect(shape, [
        { transform:from, opacity:.72, easing:"cubic-bezier(.12,.75,.21,1)" },
        { transform:middle, opacity:1, offset:.23, easing:"ease-out" },
        { transform:to, opacity:0 }
      ], {duration:ms, delay:button.id === "sound" ? 32 * i : i === 1 ? 41 : 0}));
    });
    // Set the type twice before the first frame. The upper impression can then
    // expose the arch in the same place without measuring or moving the label.
    const label = button.querySelector(".w, .film-name");
    const ink = document.createElement("span");
    ink.className = "rubbing";
    ink.setAttribute("aria-hidden", "true");
    ink.dataset.word = label.textContent;
    label.append(ink);
    tracks.push(new Animation(new KeyframeEffect(ink, [
      { opacity:.84 }, { opacity:1, offset:.13 }, { opacity:1, offset:.40 }, { opacity:0 }
    ], ms)));
    const thread = button.querySelector(".binding");
    if (thread) {
      label.prepend(thread);
      tracks.push(new Animation(new KeyframeEffect(thread, [
        { transform:"scale(.66,.59)", opacity:.48, easing:"cubic-bezier(.16,.8,.32,1)" },
        { transform:"scale(1,1)", opacity:1, offset:.21 },
        { transform:"translate(3px,-1px) scale(1.06,.94)", opacity:0 }
      ], ms)));
    }
    const still = new Animation(new KeyframeEffect(svg.firstElementChild, [{opacity:1}, {opacity:1}], 170));
    cuts.set(button, { tracks, still });
  }
  let lastLink, dry, entryPrint;
  function impress(button) {
    const cut = cuts.get(button);
    if (!cut) {
      if (lastLink) lastLink.classList.remove("printed");
      lastLink = button;
      button.classList.add("printed");
      clearTimeout(dry);
      dry = setTimeout(() => button.classList.remove("printed"), 210);
      return;
    }
    cut.still.cancel();
    for (const track of cut.tracks) {
      track.cancel();
      if (pane.calm) continue;
      track.play();
      // Keep the impression and the street on one clock, even after tab suspension.
      if (button === lead) {
        track.pause();
        track.currentTime = 0;
        entryPrint = cut.tracks;
      }
    }
    if (pane.calm) cut.still.play();
  }
  // One activation path for pointer, keyboard and controller. Play before
  // opening a sheet, so the first contact lands on the selected word.
  title.addEventListener("click", e => {
    const button = e.target.closest("#menu button, #foot-l button, #foot-l a");
    if (!button || busy || page !== "title" || !pane.active || !title.classList.contains("ready")) return;
    const name = button.id || "leaf";
    unlockWood();
    strike(name);
    impress(button);
  }, true);
  function hoverStrike(target) {
    if (busy || page !== "title" || pointed === target) return;
    pointed = target; if (pane.intent < 2) pane.intent = 1; touchTitle(); strike("brush");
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
  // The five drifting flecks belong to the daylight plate. Sample them during
  // the existing Unity pose, so they never request a separate 4K composite.
  const motes = Array.from(air.children, (el, i) => new Animation(new KeyframeEffect(el, [
    { opacity:0, transform:"translate3d(0,8px,0)", easing:"ease-in-out" },
    { opacity:.50, offset:.13, easing:"ease-in-out" },
    { opacity:0, transform:"translate3d(16px,-24px,0)", offset:.38 },
    { opacity:0, transform:"translate3d(16px,-24px,0)" }
  ], {duration:18000, iterations:Infinity, delay:-1000 * [4,12,8,14,2][i]})));
  let lastPose = 0, moteTime = 0;
  function floatMotes(time) {
    if (title.classList.contains("night") || title.classList.contains("cool")) return;
    for (const mote of motes) mote.currentTime = time;
  }
  let resolveEntry;
  function easeEntry(t) {
    if (t <= 0) return 0;
    if (t >= 1) return 1;
    return t * t * t * (10 + t * (-15 + 6 * t));
  }
  const lead = $("wander"), edge = $("binding-edge");
  const supporting = [$("mark"), $("creed"), $("epigraph"), $("printer"), $("thread"),
    $("chapter"), $("sound"), $("opts"), $("note"), foot, air];
  let archX = 0, archY = 0, width = 0, height = 0, held = 1;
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
    if (busy || pane.calm || pane.asleep) return;
    const now = performance.now();
    moteTime += Math.min(1000 / 30, now - lastPose);
    lastPose = now;
    floatMotes(moteTime);
    // The arch belongs to the paper: it stays while the head turns, and follows the street's own small sway again once the camera is home.
    held = turn.turned ? 0 : Math.min(1, held + .04);
    placeJamb(-1.22 * (offset + .158) * innerWidth * held * held, .61 * rise * innerHeight * held * held);
  }
  function drawEntry(seconds, offset, rise) {
    if (!resolveEntry) return;
    if (entryPrint) {
      const done = seconds >= .5;
      for (const track of entryPrint) {
        if (done) track.cancel();
        else track.currentTime = seconds * 1000;
      }
      if (done) entryPrint = null;
    }
    if (!pane.calm && seconds < .26) floatMotes(moteTime + seconds * 1000);
    const muted = 1 - easeEntry(seconds / .26);
    pane.muted = muted;
    if (seconds < .31) for (const node of supporting) node.style.opacity = muted;
    lead.style.opacity = marginal.style.opacity = 1 - easeEntry((seconds - .16) / .26);
    paper.style.opacity = pane.paper = 1 - easeEntry((seconds - .42) / .73);
    // The camera supplies its true displacement in viewport widths. Keep
    // 2% in reserve until the shop is fully in frame, then lift the feather.
    const stop = Math.min(.204, Math.max(.204 * (1 - easeEntry(seconds / 1.26)), .020 - offset));
    const left = stop - .204 - .118 * easeEntry((seconds - 1.18) / .31);
    edge.style.transform = "translate3d(" + (left * 100 / .30) + "%,0,0)";
    if (!pane.calm) {
      const part = easeEntry((seconds - .12) / 1.14);
      const near = -1.22 * (offset + .158) - .04724 * part;
      placeJamb(width * near, height * .61 * rise);
    } else jamb.style.opacity = paper.style.opacity;
    if (fill > 1 || cv.style.transform)
      cv.style.transform = "translate3d(0,0,0) scale(" + (1 + (fill - 1) * (1 - easeEntry(seconds / 1.5))) + ")";
    if (seconds >= 1.5) resolveEntry();
  }

  // Turn the menu back to its original pencil drawing while Unity changes
  // lenses. Neither the bare title camera nor two sets of type should show.
  let folioTurn = null;
  function clearFolio() {
    if (!folioTurn) return;
    restoreLens();
    for (const animation of folioTurn.clips) animation.cancel();
    folioTurn = null;
    title.classList.remove("filing");
  }
  function turnFolio() {
    title.classList.add("filing");
    const turn = folioTurn = {clips:[], reversing:false, handed:false};
    return (node, from, to, ms, delay = 0) => {
      const motion = node.animate([from == null ? {} : {opacity:from}, to == null ? {} : {opacity:to}], {
        duration:pane.calm ? ms * .55 : ms, delay, fill:"both", easing:"cubic-bezier(.33,0,.42,1)"
      });
      turn.clips.push(motion);
      return motion;
    };
  }
  function reverseFolio() {
    if (!busy || !folioTurn || folioTurn.handed) return false;
    if (!folioTurn.reversing) {
      folioTurn.reversing = true;
      for (const clip of folioTurn.clips) clip.reverse();
    }
    return true;
  }
  async function coverTitle() {
    const fade = turnFolio(), turn = folioTurn;
    for (const node of [words, foot, air, jamb, paper]) fade(node, undefined, 0, 210, 60);
    await Promise.allSettled([fade($("underdrawing"), 0, 1, 270).finished]);
    if (turn !== folioTurn) return false;
    if (turn.reversing) {
      clearFolio();
      title.classList.remove("departing");
      words.inert = foot.inert = false;
      busy = leaving = false;
      pane.intent = 0;
      touchTitle();
      $("sound").focus({preventScroll:true});
      menuTheme(true);
      return false;
    }
    turn.handed = true;
    sendMode("soundtrack");
    $("game").classList.remove("framed");
    await Promise.allSettled([fade(title, 1, 0, 310, 84).finished]);
    return turn === folioTurn;
  }
  function uncoverTitle(from) {
    const fade = turnFolio(), turn = folioTurn;
    // Restore the wide title lens only under opaque paper. A quick second
    // choice runs restoreLens synchronously through clearFolio.
    const cover = fade(title, from, 1, 205);
    cover.onfinish = () => { if (turn === folioTurn) restoreLens(); };
    const sheet = fade($("underdrawing"), 1, 0, 295, 250);
    for (const node of [words, foot, air, jamb, paper]) fade(node, 0, undefined, 260, 285);
    sheet.onfinish = () => { if (turn === folioTurn) clearFolio(); };
  }

  async function enterStreet(mode) {
    if (!engineUp || busy) return;
    clearFolio();
    busy = leaving = true;
    const wander = mode === "wander";
    mark(mode);
    pane.entry = performance.now(); pane.intent = wander ? 4 : 3;
    pendingMode = mode; menuTheme(false, wander ? 1900 : 450); clearLockedNote();
    width = innerWidth; height = innerHeight;
    if (spring) { cancelAnimationFrame(spring); spring = velocity = 0; }
    title.classList.add("departing");
    words.inert = foot.inert = true;
    // Arm the existing compositor watchdog before either route can block.
    pauseEnable(true);
    if (wander) {
      // PageMode runs inside the last Unity tick. A suspended tab cannot outrun its camera.
      await new Promise(resolve => { resolveEntry = resolve; });
      resolveEntry = null;
    } else if (!await (turn.turned ? turn.overWorld() : coverTitle())) return;
    title.hidden = true;
    clearFolio();
    edge.style.transform = "";
    $("game").classList.remove("framed");
    cv.style.transform = "";
    for (const node of supporting) node.style.opacity = "";
    lead.style.opacity = marginal.style.opacity = paper.style.opacity = jamb.style.opacity = "";
    placeJamb(0, 0);
    pane.muted = pane.paper = 1;
    pane.active = false;
    pane.changed(wander ? 7 : 5);
    mark(wander ? "playable" : "folio-ready");
    arrived(mode);
    focusGame();
  }
