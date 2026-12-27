/* Ochrebound, the phone edition (19 Dec 2026). Desktop never loads this file.

   One open page (the Basin) and two companion pages reached by ordinary links: #sound-folio and #films-and-art. Back,
   reload and a shared link all land on the same page; focus and scroll come back to where the visitor left them.

   Nothing on a phone follows the finger. The soundtrack jackets are still pictures: no tilt, glow, depth shader or
   drag-to-change-track (owner, 19 Dec: holding and nudging a cover smeared a burnt-looking patch across it). Tracks change
   with Previous, Next and the named list; a jacket opens full size from its "View cover" button. Nothing plays until
   it is asked for, and a film pauses the music and the street sounds rather than playing over them. */
(() => {
  "use strict";
  const doc = document, root = doc.documentElement;
  if (!root.hasAttribute("data-mobile")) return;
  const gate = doc.getElementById("mobile-gate");
  if (!gate || doc.getElementById("mx-folio")) return;

  const $ = (id) => doc.getElementById(id);
  const ART = window.__mxArt || {};                       // the build's content-hashed names: { "menu/m/x.webp": "menu/m/x.webp?v=..." }
  const art = (name) => ART[`menu/m/${name}`] || `menu/m/${name}`;
  const filmArt = (name) => ART[`film/${name}`] || `film/${name}`;
  const SA = "StreamingAssets/";
  const reduced = () => !!(window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches);
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
  const fmt = (s) => {
    if (!Number.isFinite(s) || s < 0) return "0:00";
    const m = Math.floor(s / 60), sec = Math.floor(s % 60);
    return `${m}:${sec < 10 ? "0" : ""}${sec}`;
  };
  const canonical = (() => {
    const c = doc.querySelector('link[rel="canonical"]');
    const href = c && c.href && /^https?:/.test(c.href) && !c.href.includes("SITEURL") ? c.href : location.origin + "/";
    return href.split("#")[0].split("?")[0];
  })();
  const say = (text) => { const s = $("mx-status"); if (s) { s.textContent = ""; setTimeout(() => { s.textContent = text; }, 30); } };

  // ---- The archive: the five recordings plus the whole-score jacket, as the desktop Sound Folio lists them ----
  const TRACKS = [
    { id: "master", cat: "OCHRE-00", num: "00", title: "Ochrebound", role: "All five recordings, in order", place: "The whole quarter",
      hour: "Morning to curfew", key: "Seven pressings", bpm: 72, length: 0, turnsPerBar: 0.125, mech: "The Bound Train", part: "gear.png",
      epigraph: "Seven pressings, in the order they were made. Whatever you hear here, lend.", audio: null, art: "ochre_00" },
    { id: "menu", cat: "OCHRE-01", num: "01", title: "The Colossus Rests", role: "The title page", place: "The Old Quarter, from above",
      hour: "First light", key: "E major", bpm: 72, length: 157.8, turnsPerBar: 0.0625, mech: "The Proof-Seal Astrolabe", part: "seal.png",
      epigraph: "Orom-Bael has slept on that ridge so long that the town reads the weather off his shoulder.",
      audio: SA + "soundtrack/music/menu.m4a", art: "ochre_01" },
    { id: "night", cat: "OCHRE-03", num: "03", title: "Night of the Basin", role: "The street by night", place: "The street, after curfew",
      hour: "Night", key: "E flat minor", bpm: 90, length: 149.33, turnsPerBar: 0.125, mech: "The Curfew Escapement", part: "escape.png",
      epigraph: "The listening-bell goes by at nine. Keep the lamp low, and write small.",
      audio: SA + "soundtrack/music/night.m4a", art: "ochre_03" },
    { id: "citadel", cat: "OCHRE-04", num: "04", title: "Beyond the Cloud Citadel", role: "The opening film", place: "The far ridge",
      hour: "Before dawn", key: "D minor", bpm: 124, length: 62.56, turnsPerBar: 0.0625, mech: "The Stone Compass", part: "compass.png",
      epigraph: "Past the last ridge their father drew nothing on the map, and wrote in the space: go and look.",
      audio: SA + "soundtrack/music/citadel.m4a", art: "ochre_04" },
    { id: "arch", cat: "OCHRE-05", num: "05", title: "Beneath the Ochre Arch", role: "The first opening score", place: "The Presshouse",
      hour: "Early morning", key: "D Dorian", bpm: 74, length: 147.15, turnsPerBar: 0.25, mech: "The Ink Roller", part: "roller.png",
      epigraph: "Written for the way in, and set aside for another. Orrin pulled one proof and kept the type standing.",
      audio: SA + "soundtrack/music/arch.m4a", art: "ochre_05" },
    { id: "guide", cat: "OCHRE-06", num: "06", title: "Ochre and Stone", role: "The Field Guide", place: "The binder's bench",
      hour: "Silver overcast", key: "F major", bpm: 60, length: 176.0, turnsPerBar: 0.125, mech: "The Thread-Wheel", part: "thread.png",
      epigraph: "Music for reading by. Noor sewed the Atlas to a tune this slow, one stitch to the bar.",
      audio: SA + "soundtrack/music/guide.m4a", art: "ochre_06" }
  ];
  const DESKTOP_ONLY = [
    { cat: "OCHRE-02", title: "The Old Quarter", sub: "Plays in the desktop edition", art: "ochre_02",
      epigraph: "Every turn of the wheel is a bucket the giants have taken. Kai keeps count. He has not told Ishia the total." },
    { cat: "OCHRE-07", title: "Lofi Again", sub: "Plays in the desktop edition", art: "ochre_07", epigraph: "Comma keeps the time. Nobody asked her to." }
  ];
  const BEDS = [
    { id: "breeze", label: "Parapet breeze", src: SA + "ambience/breeze.m4a" },
    { id: "fire", label: "Presshouse fire", src: SA + "ambience/fire.m4a" },
    { id: "water", label: "Well water", src: SA + "ambience/water.m4a" }
  ];
  const MODES = [["all", "Repeat: all tracks"], ["one", "Repeat: this track"], ["off", "Repeat: off"]];
  const jacket = (a, w) => art(`${a}-${w}.webp`);

  // the transport's glyphs, the ones the first phone Sound Folio drew
  const ICON = {
    prev: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M19 20L9 12l10-8v16zM5 19V5"/></svg>',
    next: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 4l10 8-10 8V4zM19 5v14"/></svg>',
    play: '<svg viewBox="0 0 24 24" aria-hidden="true"><polygon points="7,4 20,12 7,20"/></svg>',
    pause: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="6" y="4" width="4" height="16"/><rect x="14" y="4" width="4" height="16"/></svg>',
    close: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 5l14 14M19 5L5 19"/></svg>'
  };

  // =====================================================================================================================
  // The Basin: copy, share, light
  // =====================================================================================================================
  const copyBtn = $("mx-copy");
  let copyTimer = 0;
  const copyText = async (text) => {
    if (navigator.clipboard && typeof navigator.clipboard.writeText === "function") {
      try { await navigator.clipboard.writeText(text); return true; } catch (e) { /* try the older route below */ }
    }
    const ta = doc.createElement("textarea");
    ta.value = text; ta.setAttribute("readonly", ""); ta.style.cssText = "position:fixed;top:0;left:0;opacity:0;";
    doc.body.appendChild(ta); ta.select(); ta.setSelectionRange(0, text.length);
    let ok = false;
    try { ok = doc.execCommand("copy"); } catch (e) { ok = false; } finally { ta.remove(); }
    return ok;
  };
  copyBtn?.addEventListener("click", async () => {
    const ok = await copyText(canonical);
    clearTimeout(copyTimer);
    if (ok) {
      $("mx-fallback").hidden = true;
      copyBtn.textContent = "Link copied";               // same button, same size: only its words and mark change
      copyBtn.dataset.print = "check";
      say("Link copied. Open it on your computer.");
      copyTimer = setTimeout(() => { copyBtn.textContent = "Copy desktop link"; copyBtn.dataset.print = "link"; }, 3200);
    } else {
      const fb = $("mx-fallback"), url = $("mx-url");
      url.textContent = canonical.replace(/^https?:\/\//, "").replace(/\/$/, "");
      fb.hidden = false;
      say("This browser blocked copying. The address is shown below the button.");
      try { const r = doc.createRange(); r.selectNodeContents(url); const sel = getSelection(); sel.removeAllRanges(); sel.addRange(r); } catch (e) { /* selection optional */ }
    }
  });
  const shareBtn = $("mx-share");
  if (shareBtn && typeof navigator.share === "function") {
    shareBtn.hidden = false;
    shareBtn.addEventListener("click", async () => {
      try { await navigator.share({ title: "Ochrebound", text: "Ochrebound plays in a desktop browser.", url: canonical }); }
      catch (e) { /* the visitor closed the share sheet: nothing to say */ }
    });
  }

  const lightBtn = $("mx-light");
  const plate = $("mx-plate");
  const themeMeta = doc.querySelector('meta[name="theme-color"]');
  const paintLight = () => {
    const night = root.dataset.mxLight === "night";
    lightBtn?.setAttribute("aria-checked", String(night));
    const st = $("mx-light-state"); if (st) st.textContent = night ? "On" : "Off";
    if (themeMeta) themeMeta.content = night ? "#101522" : "#f3e9dc";
  };
  lightBtn?.addEventListener("click", () => {
    const next = root.dataset.mxLight === "night" ? "day" : "night";
    root.dataset.mxLight = next;
    try { localStorage.setItem("ochre.mg.theme", next); } catch (e) { /* the light holds for this visit only */ }
    if (plate) { plate.srcset = plate.getAttribute(`data-${next}-srcset`); plate.src = plate.getAttribute(`data-${next}-src`); }
    paintLight();
    drawWave();
  });
  paintLight();

  // Defer companion-row thumbnails on the Basin until near the viewport so first paint stays lean.
  const lazyThumbs = doc.querySelectorAll(".mx-place-thumb[data-src]");
  const loadThumb = (img) => {
    const src = img.getAttribute("data-src");
    if (!src || img.getAttribute("src")) return;
    img.addEventListener("load", () => img.classList.add("loaded"), { once: true });
    img.src = src;
    if (img.complete && img.naturalWidth > 0) img.classList.add("loaded");
  };
  if (lazyThumbs.length) {
    if ("IntersectionObserver" in window) {
      const io = new IntersectionObserver((entries) => {
        entries.forEach((en) => { if (en.isIntersecting) { loadThumb(en.target); io.unobserve(en.target); } });
      }, { rootMargin: "0px 0px" });
      lazyThumbs.forEach((img) => io.observe(img));
    } else {
      lazyThumbs.forEach(loadThumb);
    }
  }

  // =====================================================================================================================
  // The router: three pages, ordinary history
  // =====================================================================================================================
  const ROUTES = { "": "basin", "sound-folio": "folio", "films-and-art": "films" };
  const HASH = { basin: "", folio: "#sound-folio", films: "#films-and-art" };
  const TITLES = { basin: "Ochrebound", folio: "Sound Folio, Ochrebound", films: "Films & Art, Ochrebound" };
  const views = { basin: $("mx-basin"), folio: null, films: null };
  const openers = { folio: $("mx-go-folio"), films: $("mx-go-films") };
  let current = "basin", basinY = 0, booted = false;
  if ("scrollRestoration" in history) history.scrollRestoration = "manual";
  const routeOf = () => ROUTES[location.hash.slice(1)] || "basin";
  const cssReady = new Promise((resolve) => {
    const l = $("mx-css");
    if (!l || l.sheet) { resolve(); return; }
    l.addEventListener("load", resolve, { once: true });
    l.addEventListener("error", resolve, { once: true });
    setTimeout(resolve, 4000);
  });

  async function show(view) {
    if (view !== "basin") await cssReady;
    if (!views[view]) views[view] = view === "folio" ? buildFolio() : buildFilms();
    const from = current;
    if (from === view && booted) return;
    if (from === "basin" && booted) basinY = scrollY;
    if (from === "films" && view !== "films") stopPrints();
    Object.entries(views).forEach(([k, v]) => { if (v) v.hidden = k !== view; });
    root.removeAttribute("data-mx-route");
    current = view;
    doc.title = TITLES[view];
    if (view === "basin") {
      scrollTo(0, basinY);
      if (booted && openers[from]) openers[from].focus({ preventScroll: true });
    } else {
      scrollTo(0, 0);
      if (booted) views[view].querySelector("h1").focus({ preventScroll: true });
      if (view === "folio") folioShown();
    }
    booted = true;
    paintFolioDesc();
  }
  // a place link from the Basin is a step forward in history; from one companion page to the other it replaces the step,
  // so the browser's Back and the page's own "Ochrebound" link both return to the Basin
  doc.addEventListener("click", (e) => {
    const a = e.target.closest && e.target.closest("a[href]");
    if (!a || e.defaultPrevented || e.button > 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
    const href = a.getAttribute("href");
    if (a.classList.contains("mx-back")) {
      e.preventDefault();
      if (history.state && history.state.mxFrom === "basin") history.back();
      else { history.replaceState(null, "", location.pathname + location.search); show("basin"); }
      return;
    }
    const target = href && href.startsWith("#") ? ROUTES[href.slice(1)] : null;
    if (!target) return;
    e.preventDefault();
    if (target === current) return;
    if (current === "basin") history.pushState({ mxFrom: "basin" }, "", href);
    else history.replaceState(history.state, "", href);
    show(target);
  });
  window.addEventListener("popstate", () => {
    if (closeTopDialog(true)) return;           // Back closes an open dialog first, and only that
    show(routeOf());
  });
  window.addEventListener("hashchange", () => show(routeOf()));

  // =====================================================================================================================
  // Dialogs: the full-size still and the film. Native <dialog>: focus stays inside, Escape closes, Back closes.
  // =====================================================================================================================
  const dialogs = [];
  function makeDialog(id, label, inner) {
    const d = doc.createElement("dialog");
    d.id = id; d.className = "mx-dialog"; d.setAttribute("aria-label", label);
    d.innerHTML = `<div class="mx-dbar"><button type="button" class="mx-ctl mx-close" data-sfx="back" aria-label="Close">${ICON.close}</button></div>${inner}`;
    d.querySelector(".mx-close").addEventListener("click", () => closeDialog(d));
    d.addEventListener("cancel", (e) => { e.preventDefault(); closeDialog(d); });
    gate.appendChild(d);
    return d;
  }
  function openDialog(d, opener, onClose) {
    d._opener = opener; d._onClose = onClose;
    d.showModal();
    dialogs.push(d);
    history.pushState(Object.assign({}, history.state, { mxDialog: d.id }), "", location.href);
    d.querySelector(".mx-close").focus();
  }
  function closeDialog(d, fromHistory) {
    if (!d.open) return;
    d.close();
    const i = dialogs.indexOf(d); if (i >= 0) dialogs.splice(i, 1);
    d._onClose && d._onClose();
    if (!fromHistory && history.state && history.state.mxDialog === d.id) history.back();
    d._opener && d._opener.isConnected && d._opener.focus({ preventScroll: true });
  }
  function closeTopDialog(fromHistory) {
    const d = dialogs[dialogs.length - 1];
    if (!d) return false;
    closeDialog(d, fromHistory);
    return true;
  }

  let viewer = null;
  function openStill(opener, item) {
    if (!viewer) {
      viewer = makeDialog("mx-viewer", "Full-size picture", `
        <figure class="mx-full">
          <img id="mx-viewer-img" alt="" draggable="false">
          <figcaption><h2 class="mx-h2" id="mx-viewer-title"></h2><p class="mx-sub" id="mx-viewer-sub"></p><p class="mx-epi" id="mx-viewer-epi"></p></figcaption>
        </figure>`);
    }
    const img = $("mx-viewer-img");
    img.removeAttribute("src");
    img.width = item.w; img.height = item.h;
    img.style.backgroundImage = item.placeholder ? `url("${item.placeholder}")` : "";
    img.src = item.src;
    img.alt = item.alt;
    $("mx-viewer-title").textContent = item.title;
    $("mx-viewer-sub").textContent = item.sub;
    $("mx-viewer-epi").textContent = item.epigraph || "";
    viewer.setAttribute("aria-label", item.title);
    openDialog(viewer, opener);
  }

  let cinema = null;
  function openFilm(opener, f) {
    if (!cinema) {
      cinema = makeDialog("mx-cinema", "Film", `
        <div class="mx-cinema"><h2 class="mx-h2" id="mx-cinema-title"></h2>
        <video id="mx-video" controls playsinline preload="none"></video><p class="mx-sub" id="mx-cinema-sub"></p></div>`);
    }
    pauseAllSound();
    const v = $("mx-video");
    $("mx-cinema-title").textContent = f.title;
    $("mx-cinema-sub").textContent = f.sub;
    cinema.setAttribute("aria-label", f.title);
    v.poster = f.poster;
    v.src = f.src;
    openDialog(cinema, opener, () => { v.pause(); v.removeAttribute("src"); v.load(); });
    v.play().catch(() => { /* the controls are there: the visitor presses play */ });
  }

  // =====================================================================================================================
  // Sound Folio
  // =====================================================================================================================
  const audio = new Audio();
  audio.preload = "none";
  let idx = 1, mode = 0, folioBuilt = false;

  function buildFolio() {
    const v = doc.createElement("main");
    v.className = "mx-view mx-page"; v.id = "mx-folio"; v.hidden = true;
    v.setAttribute("aria-labelledby", "mx-folio-h");
    v.innerHTML = `
      <div class="mx-folio-stage">
        <div class="mx-folio-wash" aria-hidden="true"><img id="mx-wash-img" alt="" decoding="async" draggable="false"></div>
        <div class="mx-bar"><a class="mx-back" href="./" data-print="home" data-sfx="back">Back to Ochrebound</a></div>
        <h1 class="mx-h1" id="mx-folio-h" tabindex="-1">Sound Folio</h1>
        <div class="mx-player">
          <div class="mx-cover" id="mx-cover"><img id="mx-cover-img" width="720" height="720" alt="" decoding="async" draggable="false"></div>
          <div class="mx-folio-pane mx-glass">
            <div class="mx-now">
              <div class="mx-now-text">
                <h2 class="mx-track" id="mx-track"></h2>
                <p class="mx-sub" id="mx-sub"></p>
              </div>
              <button type="button" class="mx-ctl mx-icon mx-view-cover" id="mx-view-cover" data-print="frame" data-sfx="open" aria-label="View cover" title="View cover"></button>
            </div>
            <div class="mx-seek">
              <span class="mx-time" id="mx-pos">0:00</span>
              <div class="mx-wave" id="mx-wave" role="slider" tabindex="0" aria-label="Position in the track" aria-valuemin="0" aria-valuemax="0" aria-valuenow="0" aria-valuetext="0:00"><canvas id="mx-wave-c" aria-hidden="true"></canvas></div>
              <span class="mx-time" id="mx-len">0:00</span>
            </div>
            <div class="mx-controls">
              <div class="mx-transport">
                <button type="button" class="mx-ctl" id="mx-prev" aria-label="Previous track">${ICON.prev}</button>
                <button type="button" class="mx-ctl mx-play" id="mx-play" data-sfx="none" aria-label="Play">${ICON.play}</button>
                <button type="button" class="mx-ctl" id="mx-next" aria-label="Next track">${ICON.next}</button>
              </div>
              <button type="button" class="mx-mode" id="mx-mode" data-mode="${MODES[0][0]}">${MODES[0][1]}</button>
            </div>
            <p class="mx-msg" id="mx-msg" role="status"></p>
          </div>
        </div>
      </div>
      <section class="mx-section" aria-labelledby="mx-list-h">
        <h2 class="mx-h2" id="mx-list-h">All tracks</h2>
        <ol class="mx-tracks" id="mx-tracks"></ol>
      </section>
      <section class="mx-section mx-lore" aria-labelledby="mx-lore-h">
        <div class="mx-lore-head">
          <h2 class="mx-h2" id="mx-lore-h">About this piece</h2>
          <img class="mx-part" id="mx-part" alt="" width="56" height="56" draggable="false">
        </div>
        <p class="mx-epi" id="mx-epi"></p>
        <dl class="mx-facts" id="mx-facts"></dl>
      </section>
      <nav class="mx-section mx-onward" aria-label="Elsewhere">
        <a href="#films-and-art" data-print="display" data-sfx="open">Films &amp; Art</a>
        <a class="mx-back" href="./" data-print="home" data-sfx="back">Back to Ochrebound</a>
      </nav>`;
    gate.appendChild(v);
    const list = v.querySelector("#mx-tracks");
    TRACKS.forEach((t, i) => {
      const li = doc.createElement("li");
      li.innerHTML = `<button type="button" class="mx-trk" data-i="${i}"><img src="${jacket(t.art, 160)}" width="56" height="56" alt="" loading="lazy" draggable="false">`
        + `<span class="mx-trk-t"><span class="mx-trk-name">${esc(t.title)}</span><span class="mx-trk-meta">${t.num} · ${t.length ? fmt(t.length) : "five recordings"}</span></span></button>`;
      li.firstChild.addEventListener("click", () => {
        const wasPlaying = !audio.paused && !audio.ended;
        select(i);
        if (wasPlaying && t.audio) start();
      });
      list.appendChild(li);
    });
    $("mx-play").addEventListener("click", () => { if (audio.paused || audio.ended) start(); else audio.pause(); });
    $("mx-prev").addEventListener("click", () => step(-1));
    $("mx-next").addEventListener("click", () => step(1));
    $("mx-mode").addEventListener("click", (e) => {
      mode = (mode + 1) % MODES.length;
      e.currentTarget.textContent = MODES[mode][1];
      e.currentTarget.dataset.mode = MODES[mode][0];
    });
    $("mx-view-cover").addEventListener("click", (e) => {
      const t = TRACKS[idx];
      openStill(e.currentTarget, { src: jacket(t.art, 1254), placeholder: jacket(t.art, 720), w: 1254, h: 1254, title: t.title,
        sub: `${t.cat} · ${t.role}`, epigraph: t.epigraph, alt: `The ${t.title} jacket, ${t.cat}` });
    });
    wireSeek();
    folioBuilt = true;
    select(idx);
    return v;
  }

  let coverSeq = 0;
  function select(i) {
    idx = (i + TRACKS.length) % TRACKS.length;
    const t = TRACKS[idx];
    $("mx-track").textContent = t.title;
    $("mx-sub").textContent = `${t.cat} · ${t.role}`;
    $("mx-len").textContent = t.length ? fmt(t.length) : "0:00";
    $("mx-epi").textContent = t.epigraph;
    $("mx-facts").innerHTML = [["Place", t.place], ["Hour", t.hour], ["Key", t.key], ["Tempo", `${t.bpm} beats a minute`],
      ["Mechanism", t.mech]].map(([k, val]) => `<div><dt>${k}</dt><dd>${esc(val)}</dd></div>`).join("");
    const part = $("mx-part");
    if (part) {
      part.src = `${SA}soundtrack/parts/${t.part}`;
      part.style.setProperty("--turn", `${((60 * 4 / t.bpm) / t.turnsPerBar).toFixed(2)}s`);
    }
    // the cover: its small print shows at once (already on the list), the full print replaces it once decoded
    const cover = $("mx-cover"), img = $("mx-cover-img"), wash = $("mx-wash-img"), seq = ++coverSeq;
    const thumb = jacket(t.art, 160);
    cover.style.backgroundImage = `url("${thumb}")`;
    if (wash) wash.src = thumb;
    img.alt = `The ${t.title} jacket, ${t.cat}`;
    const next = new Image();
    next.src = jacket(t.art, 720);
    (next.decode ? next.decode() : Promise.resolve()).catch(() => {}).then(() => { if (seq === coverSeq) img.src = next.src; });
    doc.querySelectorAll("#mx-tracks .mx-trk").forEach((b, k) => { if (k === idx) b.setAttribute("aria-current", "true"); else b.removeAttribute("aria-current"); });
    $("mx-msg").textContent = t.audio ? "" : "Play starts at OCHRE-01 and runs through all five recordings.";
    // the recording is only fetched when Play or a seek asks for it; until then the page shows the new track at its start
    if (audio.dataset.id && audio.dataset.id !== t.id) audio.pause();
    if (audio.dataset.id !== t.id) $("mx-pos").textContent = "0:00";
    syncMediaSession();
    paintTransport();
    drawWave();
  }
  function start() {
    if (!TRACKS[idx].audio) select(1);
    const t = TRACKS[idx];
    if (audio.dataset.id !== t.id) { audio.src = t.audio; audio.dataset.id = t.id; }
    $("mx-msg").textContent = "Loading the recording.";
    audio.play().then(() => { $("mx-msg").textContent = ""; }).catch((err) => {
      $("mx-msg").textContent = err && err.name === "NotAllowedError" ? "Press Play again to start the sound." : "This recording did not load. Check the connection and press Play again.";
    });
  }
  function step(d) {
    const wasPlaying = !audio.paused && !audio.ended;
    let n = (idx + d + TRACKS.length) % TRACKS.length;
    if (!TRACKS[n].audio) n = (n + d + TRACKS.length) % TRACKS.length;
    select(n);
    if (wasPlaying) start();
  }
  audio.addEventListener("ended", () => {
    if (MODES[mode][0] === "one") { audio.currentTime = 0; audio.play().catch(() => {}); return; }
    if (MODES[mode][0] === "all") { select(idx === TRACKS.length - 1 ? 1 : idx + 1); start(); return; }
    paintTransport();
  });
  ["play", "pause", "playing"].forEach((ev) => audio.addEventListener(ev, () => { paintTransport(); paintFolioDesc(); }));
  audio.addEventListener("timeupdate", () => {
    if (!folioBuilt || audio.dataset.id !== TRACKS[idx].id) return;
    $("mx-pos").textContent = fmt(audio.currentTime);
    if (audio.duration) $("mx-len").textContent = fmt(audio.duration);
    const w = $("mx-wave"), dur = duration();
    w.setAttribute("aria-valuemax", String(Math.round(dur)));
    w.setAttribute("aria-valuenow", String(Math.round(audio.currentTime)));
    w.setAttribute("aria-valuetext", `${fmt(audio.currentTime)} of ${fmt(dur)}`);
    drawWave();
  });
  function paintTransport() {
    if (!folioBuilt) return;
    const playing = !audio.paused && !audio.ended;
    const b = $("mx-play");
    b.querySelector("svg").outerHTML = playing ? ICON.pause : ICON.play;
    b.setAttribute("aria-label", playing ? "Pause" : "Play");
    $("mx-part")?.classList.toggle("turning", playing && !reduced());
  }
  function paintFolioDesc() {
    const d = $("mx-folio-desc");
    if (!d) return;
    const playing = !audio.paused && !audio.ended && audio.dataset.id;
    const t = TRACKS.find((x) => x.id === audio.dataset.id);
    d.textContent = playing && t ? `Now playing: ${t.title}.` : "Five recordings from the score, each with its painted jacket.";
  }
  function folioShown() { drawWave(); }
  function syncMediaSession() {
    if (!("mediaSession" in navigator)) return;
    const t = TRACKS[idx];
    try {
      navigator.mediaSession.metadata = new MediaMetadata({ title: t.title, artist: "Ibrahim Sultan", album: "Ochrebound, Original Soundtrack",
        artwork: [{ src: new URL(jacket(t.art, 720), location.href).href, sizes: "720x720", type: "image/webp" }] });
      navigator.mediaSession.setActionHandler("play", () => start());
      navigator.mediaSession.setActionHandler("pause", () => audio.pause());
      navigator.mediaSession.setActionHandler("previoustrack", () => step(-1));
      navigator.mediaSession.setActionHandler("nexttrack", () => step(1));
    } catch (e) { /* the lock screen controls are optional */ }
  }

  // ---- the waveform: each track's printed bars, the played part in the action colour. It is also the seek bar: a tap or
  // a sideways drag seeks, an up-or-down drag scrolls the page (touch-action: pan-y), arrow keys step five seconds ----
  const loaded = () => audio.dataset.id === TRACKS[idx].id;
  const duration = () => (loaded() && audio.duration) || TRACKS[idx].length || 0;
  function bars(i) {
    const out = [];
    for (let k = 0; k < 56; k++) out.push(Math.max(0.16, Math.min(0.96, Math.sin(k * 0.24 + i * 1.9) * 0.34 + Math.cos(k * 0.58 - i * 0.8) * 0.22 + 0.44)));
    return out;
  }
  function drawWave() {
    const c = $("mx-wave-c");
    if (!c || current !== "folio") return;
    const dpr = Math.min(window.devicePixelRatio || 1, 2), w = c.clientWidth, h = c.clientHeight;
    if (!w || !h) return;
    if (c.width !== Math.round(w * dpr)) { c.width = Math.round(w * dpr); c.height = Math.round(h * dpr); }
    const ctx = c.getContext("2d");
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);
    const cs = getComputedStyle(root);
    const done = cs.getPropertyValue("--mx-accent").trim(), rest = cs.getPropertyValue("--mx-line").trim();
    const b = bars(idx), n = b.length, stepW = w / n, prog = loaded() && duration() ? audio.currentTime / duration() : 0;
    const barW = Math.max(1.5, Math.min(2.2, stepW * 0.34));
    for (let k = 0; k < n; k++) {
      const bh = Math.max(3, b[k] * (h - 10));
      ctx.fillStyle = (k + 0.5) / n <= prog ? done : rest;
      ctx.fillRect(k * stepW + (stepW - barW) / 2, (h - bh) / 2, barW, bh);
    }
  }
  window.addEventListener("resize", drawWave, { passive: true });
  function seekTo(frac) {
    const t = TRACKS[idx];
    if (!t.audio) return;
    if (audio.dataset.id !== t.id) { audio.src = t.audio; audio.dataset.id = t.id; }
    const apply = () => { const d = duration(); if (d) { audio.currentTime = Math.max(0, Math.min(d - 0.05, frac * d)); drawWave(); } };
    if (audio.readyState >= 1) apply();
    else { audio.preload = "metadata"; audio.addEventListener("loadedmetadata", apply, { once: true }); audio.load(); }
  }
  function wireSeek() {
    const w = $("mx-wave");
    let start = null, dragging = false;
    const frac = (e) => { const r = w.getBoundingClientRect(); return Math.max(0, Math.min(1, (e.clientX - r.left) / Math.max(1, r.width))); };
    w.addEventListener("pointerdown", (e) => {
      start = { x: e.clientX, y: e.clientY, id: e.pointerId, touch: e.pointerType === "touch" };
      dragging = !start.touch;
      if (dragging) { w.setPointerCapture(e.pointerId); seekTo(frac(e)); }
    });
    w.addEventListener("pointermove", (e) => {
      if (!start || e.pointerId !== start.id) return;
      if (!dragging) {
        const dx = Math.abs(e.clientX - start.x), dy = Math.abs(e.clientY - start.y);
        if (dx > 8 && dx > dy) { dragging = true; try { w.setPointerCapture(e.pointerId); } catch (err) { /* already released */ } }
        else return;
      }
      seekTo(frac(e));
    });
    w.addEventListener("pointerup", (e) => {
      if (start && !dragging && Math.abs(e.clientX - start.x) < 8 && Math.abs(e.clientY - start.y) < 8) seekTo(frac(e));
      start = null; dragging = false;
    });
    const reset = () => { start = null; dragging = false; };
    w.addEventListener("pointercancel", reset);
    w.addEventListener("lostpointercapture", reset);
    w.addEventListener("keydown", (e) => {
      const d = duration(); if (!d) return;
      const by = { ArrowLeft: -5, ArrowDown: -5, ArrowRight: 5, ArrowUp: 5, PageDown: -15, PageUp: 15 }[e.key];
      if (by != null) { e.preventDefault(); seekTo(((loaded() ? audio.currentTime : 0) + by) / d); }
      else if (e.key === "Home") { e.preventDefault(); seekTo(0); }
      else if (e.key === "End") { e.preventDefault(); seekTo(0.999); }
    });
  }

  // =====================================================================================================================
  // Films & Art
  // =====================================================================================================================
  const FILMS = [
    { id: "teaser", title: "Arrival teaser", len: "5 sec", sub: "Five seconds over the aqueduct.", src: "film/teaser.mp4", poster: "teaser-poster-640.webp" },
    { id: "opening", title: "Opening film", len: "62 sec", sub: "Sixty-two seconds across the Ochre Basin.", src: "film/opening.mp4", poster: "poster-640.webp" }
  ];
  const PRINTS = [
    { id: "day", title: "First light", still: "print-day.webp", src: "menu/print-day.mp4" },
    { id: "night", title: "After curfew", still: "print-night.webp", src: "menu/print-night.mp4" }
  ];
  const bedPlayers = {};

  function buildFilms() {
    const v = doc.createElement("main");
    v.className = "mx-view mx-page"; v.id = "mx-films"; v.hidden = true;
    v.setAttribute("aria-labelledby", "mx-films-h");
    const plates = [
      ...TRACKS.map((t) => ({ title: t.title, sub: `${t.cat} · ${t.role}`, epigraph: t.epigraph, art: t.art })),
      ...DESKTOP_ONLY.map((t) => ({ title: t.title, sub: `${t.cat} · ${t.sub}`, epigraph: t.epigraph, art: t.art }))
    ].sort((a, b) => a.art.localeCompare(b.art));
    v.innerHTML = `
      <div class="mx-bar"><a class="mx-back" href="./" data-print="home" data-sfx="back">Back to Ochrebound</a></div>
      <h1 class="mx-h1" id="mx-films-h" tabindex="-1">Films &amp; Art</h1>
      <section class="mx-section" aria-labelledby="mx-films-h2">
        <h2 class="mx-h2" id="mx-films-h2">Films</h2>
        <ul class="mx-films">${FILMS.map((f) => `
          <li><button type="button" class="mx-film" data-film="${f.id}" data-sfx="open">
            <img src="${filmArt(f.poster)}" width="640" height="360" alt="" loading="lazy" draggable="false">
            <span class="mx-film-label" data-print="play"><span class="mx-film-name">${f.title}</span><span class="mx-meta">${f.len}</span></span>
          </button></li>`).join("")}
        </ul>
      </section>
      <section class="mx-section" aria-labelledby="mx-prints-h">
        <h2 class="mx-h2" id="mx-prints-h">Painted prints</h2>
        <p>The title plate printing itself, by first light and after curfew. Each print moves only when you play it.</p>
        <ul class="mx-prints">${PRINTS.map((p) => `
          <li class="mx-print"><div class="mx-print-frame">
            <img src="${art(p.still)}" width="640" height="360" alt="The title plate, ${p.title.toLowerCase()}" loading="lazy" draggable="false">
            <video muted loop playsinline preload="none" data-src="${p.src}" hidden></video></div>
            <button type="button" class="mx-btn" aria-pressed="false">${ICON.play.replace("<svg ", '<svg class="mx-print-ico" ')}<span>Play ${p.title}</span></button></li>`).join("")}
        </ul>
      </section>
      <section class="mx-section" aria-labelledby="mx-plates-h">
        <h2 class="mx-h2" id="mx-plates-h">Plates</h2>
        <p>Every soundtrack jacket and the Old Quarter itself. Choose one to see it full size.</p>
        <ul class="mx-plates">${plates.map((p, i) => `
          <li><button type="button" class="mx-plate-btn" data-plate="${i}" data-sfx="open">
            <img src="${jacket(p.art, 720)}" width="720" height="720" alt="" loading="lazy" draggable="false"><span>${esc(p.title)}</span></button></li>`).join("")}
          <li class="mx-wide"><button type="button" class="mx-plate-btn" data-wide="colour" data-sfx="open"><img src="${art("plate-colour-640.webp")}" width="640" height="360" alt="" loading="lazy" draggable="false"><span>The Old Quarter, in colour</span></button></li>
          <li class="mx-wide"><button type="button" class="mx-plate-btn" data-wide="ink" data-sfx="open"><img src="${art("plate-ink-640.webp")}" width="640" height="360" alt="" loading="lazy" draggable="false"><span>The Old Quarter, in first ink</span></button></li>
        </ul>
      </section>
      <section class="mx-section" aria-labelledby="mx-beds-h">
        <h2 class="mx-h2" id="mx-beds-h">Street sounds</h2>
        <p>Three recordings from the street. Each loops until you turn it off, alone or under the Sound Folio.</p>
        <ul class="mx-beds">${BEDS.map((b) => `
          <li class="mx-bed" data-on="false"><button type="button" class="mx-bed-btn" id="mx-bed-${b.id}" aria-pressed="false"><span>${b.label}</span><span class="mx-bed-state">Off</span></button>
            <label class="vh" for="mx-vol-${b.id}">${b.label} volume</label>
            <input type="range" id="mx-vol-${b.id}" min="0" max="100" value="55" style="--vol:55%" hidden></li>`).join("")}
        </ul>
      </section>
      <nav class="mx-section mx-onward" aria-label="Elsewhere">
        <a href="#sound-folio" data-print="listen" data-sfx="open">Sound Folio</a>
        <a class="mx-back" href="./" data-print="home" data-sfx="back">Back to Ochrebound</a>
      </nav>`;
    gate.appendChild(v);
    v.querySelectorAll("[data-film]").forEach((b) => b.addEventListener("click", () => {
      const f = FILMS.find((x) => x.id === b.dataset.film);
      openFilm(b, { title: f.title, sub: f.sub, src: f.src, poster: filmArt(f.poster) });
    }));
    const setPrintBtn = (btn, title, playing) => {
      btn.setAttribute("aria-pressed", String(playing));
      const ico = btn.querySelector("svg"), lbl = btn.querySelector("span");
      if (ico) ico.outerHTML = (playing ? ICON.pause : ICON.play).replace("<svg ", '<svg class="mx-print-ico" ');
      if (lbl) lbl.textContent = `${playing ? "Pause" : "Play"} ${title}`;
    };
    v.querySelectorAll(".mx-print").forEach((li, i) => {
      const btn = li.querySelector("button"), vid = li.querySelector("video"), img = li.querySelector("img");
      btn.addEventListener("click", () => {
        const on = btn.getAttribute("aria-pressed") !== "true";
        if (on) {
          if (!vid.getAttribute("src")) { vid.poster = img.currentSrc || img.src; vid.src = vid.dataset.src; }
          vid.hidden = false; img.hidden = true;
          vid.play().catch(() => { vid.hidden = true; img.hidden = false; setPrintBtn(btn, PRINTS[i].title, false); });
        } else { vid.pause(); }
        setPrintBtn(btn, PRINTS[i].title, on);
      });
    });
    v.querySelectorAll("[data-plate]").forEach((b) => b.addEventListener("click", () => {
      const p = plates[Number(b.dataset.plate)];
      openStill(b, { src: jacket(p.art, 1254), placeholder: jacket(p.art, 720), w: 1254, h: 1254, title: p.title, sub: p.sub, epigraph: p.epigraph, alt: `The ${p.title} jacket` });
    }));
    v.querySelectorAll("[data-wide]").forEach((b) => b.addEventListener("click", () => {
      const colour = b.dataset.wide === "colour";
      openStill(b, { src: art(colour ? "plate-colour-1600.webp" : "plate-ink-1600.webp"), placeholder: art(colour ? "plate-colour-640.webp" : "plate-ink-640.webp"),
        w: 1600, h: 900, title: colour ? "The Old Quarter, in colour" : "The Old Quarter, in first ink", sub: "The title plate",
        epigraph: "Sunlit roofs under Orom-Bael and the great aqueduct.", alt: colour ? "The Old Quarter under the sleeping giant, in colour" : "The Old Quarter under the sleeping giant, in ink" });
    }));
    BEDS.forEach((b) => {
      const el = new Audio(); el.loop = true; el.preload = "none"; el.volume = 0.55;
      bedPlayers[b.id] = el;
      const btn = $(`mx-bed-${b.id}`), rng = $(`mx-vol-${b.id}`), li = btn.parentElement, st = btn.querySelector(".mx-bed-state");
      const paint = () => {
        const on = !el.paused;
        btn.setAttribute("aria-pressed", String(on));
        li.dataset.on = String(on);
        st.textContent = on ? `On, ${rng.value}%` : "Off";
        rng.hidden = !on;
        rng.disabled = !on;
        rng.style.setProperty("--vol", `${rng.value}%`);
      };
      btn.addEventListener("click", () => {
        if (el.paused) {
          if (!el.getAttribute("src")) el.src = b.src;
          st.textContent = "Starting";
          el.play().then(paint).catch(() => { st.textContent = "Did not start"; });
        } else { el.pause(); }
      });
      el.addEventListener("pause", paint);
      el.addEventListener("playing", paint);
      rng.addEventListener("input", () => { el.volume = Number(rng.value) / 100; paint(); });
    });
    return v;
  }
  function stopPrints() {
    doc.querySelectorAll(".mx-print").forEach((li, i) => {
      const vid = li.querySelector("video"), btn = li.querySelector("button");
      if (!vid.paused) vid.pause();
      btn.setAttribute("aria-pressed", "false");
      const ico = btn.querySelector("svg"), lbl = btn.querySelector("span");
      if (ico) ico.outerHTML = ICON.play.replace("<svg ", '<svg class="mx-print-ico" ');
      if (lbl) lbl.textContent = `Play ${PRINTS[i].title}`;
    });
  }
  function pauseAllSound() {
    audio.pause();
    Object.values(bedPlayers).forEach((el) => el.pause());
    stopPrints();
  }

  // ---- first route: a reload or a shared link opens the page it names ----
  show(routeOf());
})();
