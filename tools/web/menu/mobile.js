(() => {
  "use strict";
  const doc = document;
  if (!doc.documentElement.hasAttribute("data-mobile")) return;
  const gate = doc.getElementById("mobile-gate");
  if (!gate || doc.getElementById("m-dock")) return;

  const REDUCE = !!(window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches);
  const SA = "StreamingAssets/";

  const ARCHIVE = [
    {
      id: "master", cat: "OCHRE-00", num: "00", title: "Ochrebound",
      role: "Original Soundtrack", place: "The whole quarter", hour: "Morning to curfew",
      key: "Seven Pressings", bpm: 72, length: 0, turnsPerBar: 0.125, spinUp: 1.6, coastDown: 2.4, dark: false,
      mech: "The Bound Train", part: "gear.png",
      epigraph: "Seven pressings, in the order they were made. Whatever you hear here, lend.",
      audio: null, art: "ochre_00"
    },
    {
      id: "menu", cat: "OCHRE-01", num: "01", title: "The Colossus Rests",
      role: "The title page", place: "The Old Quarter, from above", hour: "First light",
      key: "E major", bpm: 72, length: 157.8, turnsPerBar: 0.0625, spinUp: 1.4, coastDown: 2.6, dark: false,
      mech: "The Proof-Seal Astrolabe", part: "seal.png",
      epigraph: "Orom-Bael has slept on that ridge so long that the town reads the weather off his shoulder.",
      audio: SA + "soundtrack/music/menu.m4a", art: "ochre_01"
    },
    {
      id: "night", cat: "OCHRE-03", num: "03", title: "Night of the Basin",
      role: "The street by night", place: "The street, after curfew", hour: "Night",
      key: "E flat minor", bpm: 90, length: 149.33, turnsPerBar: 0.125, spinUp: 1.2, coastDown: 2.8, dark: true,
      mech: "The Curfew Escapement", part: "escape.png",
      epigraph: "The listening-bell goes by at nine. Keep the lamp low, and write small.",
      audio: SA + "soundtrack/music/night.m4a", art: "ochre_03"
    },
    {
      id: "citadel", cat: "OCHRE-04", num: "04", title: "Beyond the Cloud Citadel",
      role: "The opening film", place: "The far ridge", hour: "Before dawn",
      key: "D minor", bpm: 124, length: 62.56, turnsPerBar: 0.0625, spinUp: 1.8, coastDown: 3.2, dark: false,
      mech: "The Stone Compass", part: "compass.png",
      epigraph: "Past the last ridge their father drew nothing on the map, and wrote in the space: go and look.",
      audio: SA + "soundtrack/music/citadel.m4a", art: "ochre_04"
    },
    {
      id: "arch", cat: "OCHRE-05", num: "05", title: "Beneath the Ochre Arch",
      role: "The first opening score", place: "The Presshouse", hour: "Early Morning",
      key: "D Dorian", bpm: 74, length: 147.15, turnsPerBar: 0.25, spinUp: 0.9, coastDown: 1.8, dark: false,
      mech: "The Ink Roller", part: "roller.png",
      epigraph: "Written for the way in, and set aside for another. Orrin pulled one proof and kept the type standing.",
      audio: SA + "soundtrack/music/arch.m4a", art: "ochre_05"
    },
    {
      id: "guide", cat: "OCHRE-06", num: "06", title: "Ochre and Stone",
      role: "The Field Guide", place: "The binder's bench", hour: "Silver Overcast",
      key: "F major", bpm: 60, length: 176.0, turnsPerBar: 0.125, spinUp: 1.3, coastDown: 2.6, dark: false,
      mech: "The Thread-Wheel", part: "thread.png",
      epigraph: "Music for reading by. Noor sewed the Atlas to a tune this slow, one stitch to the bar.",
      audio: SA + "soundtrack/music/guide.m4a", art: "ochre_06"
    }
  ];

  const GALLERY_EXTRA = [
    {
      cat: "OCHRE-02", title: "The Old Quarter", place: "Under the aqueduct", hour: "Golden Afternoon",
      epigraph: "Every turn of the wheel is a bucket the giants have taken. Kai keeps count. He has not told Ishia the total.",
      note: "Plays in the desktop edition", art: "ochre_02"
    },
    {
      cat: "OCHRE-07", title: "Lofi Again", place: "The Presshouse counter", hour: "Any hour",
      epigraph: "Comma keeps the time. Nobody asked her to.",
      note: "Plays in the desktop edition", art: "ochre_07"
    }
  ];

  const BEDS = [
    { id: "breeze", label: "Parapet Breeze", src: SA + "ambience/breeze.m4a", icon: "M3 10h12a3 3 0 1 0-3-3M3 14h15a3 3 0 1 1-3 3M3 6h7" },
    { id: "fire", label: "Presshouse Fire", src: SA + "ambience/fire.m4a", icon: "M12 3s4 4 4 8a4 4 0 1 1-8 0c0-2 1-4 2-5 0 2 2 2 2 0 1-1 0-3 0-3z" },
    { id: "water", label: "Well Water", src: SA + "ambience/water.m4a", icon: "M12 3c-4 5-6 8-6 11a6 6 0 0 0 12 0c0-3-2-6-6-11z" }
  ];

  const fmt = (s) => {
    if (!Number.isFinite(s) || s < 0) return "0:00";
    const m = Math.floor(s / 60), sec = Math.floor(s % 60);
    return `${m}:${sec < 10 ? "0" : ""}${sec}`;
  };
  const vibe = (ms) => { try { navigator.vibrate?.(ms); } catch { /* optional */ } };
  const jacketUrl = (art, kind) => `${SA}soundtrack/jackets/${art}_${kind}.${kind === "depth" || kind === "type" ? "png" : "jpg"}`;

  // ---- Upgrade Basin Cover with dynamic sun/moon shafts, Day/Night toggle, and quick Sound Folio launcher ----
  const stageEl = doc.getElementById("mg-stage");
  try {
    const savedTheme = localStorage.getItem("ochre.mg.theme");
    if (savedTheme === "night" || savedTheme === "day") doc.documentElement.dataset.mgTheme = savedTheme;
  } catch { /* storage optional */ }

  if (stageEl) {
    const rays = doc.createElement("div");
    rays.className = "mg-rays";
    rays.setAttribute("aria-hidden", "true");
    stageEl.appendChild(rays);

    const moodBtn = doc.createElement("button");
    moodBtn.type = "button";
    moodBtn.className = "mg-mood";
    moodBtn.id = "mg-mood";
    const paintMoodIcon = () => {
      const night = doc.documentElement.dataset.mgTheme === "night";
      moodBtn.setAttribute("aria-label", night ? "Switch to First Light" : "Switch to After Curfew");
      moodBtn.innerHTML = night
        ? '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/></svg>'
        : '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20 14.5A8 8 0 1 1 9.5 4a6.5 6.5 0 0 0 10.5 10.5z"/></svg>';
    };
    paintMoodIcon();
    moodBtn.addEventListener("click", (e) => {
      e.preventDefault(); e.stopPropagation();
      const next = doc.documentElement.dataset.mgTheme === "night" ? "day" : "night";
      doc.documentElement.dataset.mgTheme = next;
      try { localStorage.setItem("ochre.mg.theme", next); } catch { /* ignore */ }
      paintMoodIcon();
      vibe(10);
    });
    stageEl.appendChild(moodBtn);

    const soundShortcut = doc.createElement("button");
    soundShortcut.type = "button";
    soundShortcut.className = "mg-stage-hit";
    soundShortcut.id = "mg-open-folio";
    soundShortcut.setAttribute("aria-label", "Open the Sound Folio");
    soundShortcut.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 18V6l11-2v12"/><circle cx="6.5" cy="18" r="2.5"/><circle cx="17.5" cy="16" r="2.5"/></svg>';
    soundShortcut.addEventListener("click", (e) => {
      e.preventDefault(); e.stopPropagation();
      vibe(10);
      setView("folio");
    });
    stageEl.appendChild(soundShortcut);
  }

  // ---- Real WebGL 2.5D depth-map living jacket renderer ----
  function createDepthShader(canvas) {
    const gl = canvas.getContext("webgl", { alpha: false, antialias: true, preserveDrawingBuffer: false });
    if (!gl) return null;
    const vs = "attribute vec2 p;varying vec2 v;void main(){v=p*0.5+0.5;v.y=1.0-v.y;gl_Position=vec4(p,0.0,1.0);}";
    const fs = [
      "precision mediump float;",
      "varying vec2 v;",
      "uniform sampler2D uArt,uDepth;",
      "uniform vec2 uTilt;",
      "uniform float uTime,uAmp;",
      "void main(){",
      "  float d=texture2D(uDepth,v).r;",
      "  float breath=1.0+0.012*sin(uTime*0.7)+uAmp*0.02;",
      "  vec2 uv=(v-0.5)/breath+0.5;",
      "  vec2 off=uTilt*(d-0.46)*0.042;",
      "  vec2 s=clamp(uv-off,0.002,0.998);",
      "  vec3 col=texture2D(uArt,s).rgb;",
      "  float rim=pow(clamp(1.0-abs(d-0.65)*1.8,0.0,1.0),2.0);",
      "  vec2 lg=vec2(0.5+uTilt.x*0.32,0.38+uTilt.y*0.24);",
      "  float spec=exp(-distance(v,lg)*3.2)*(0.09+uAmp*0.22);",
      "  col+=vec3(1.0,0.84,0.52)*(spec+rim*uAmp*0.14);",
      "  float vig=smoothstep(0.95,0.28,distance(v,vec2(0.5)));",
      "  col*=mix(0.84,1.03,vig);",
      "  gl_FragColor=vec4(col,1.0);",
      "}"
    ].join("\n");
    const compile = (type, src) => {
      const sh = gl.createShader(type);
      gl.shaderSource(sh, src);
      gl.compileShader(sh);
      return gl.getShaderParameter(sh, gl.COMPILE_STATUS) ? sh : null;
    };
    const vsh = compile(gl.VERTEX_SHADER, vs), fsh = compile(gl.FRAGMENT_SHADER, fs);
    if (!vsh || !fsh) return null;
    const prog = gl.createProgram();
    gl.attachShader(prog, vsh); gl.attachShader(prog, fsh); gl.linkProgram(prog);
    if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) return null;
    gl.useProgram(prog);
    const buf = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, buf);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 1, -1, -1, 1, 1, 1]), gl.STATIC_DRAW);
    const locP = gl.getAttribLocation(prog, "p");
    gl.enableVertexAttribArray(locP);
    gl.vertexAttribPointer(locP, 2, gl.FLOAT, false, 0, 0);
    const makeTex = (unit) => {
      const tex = gl.createTexture();
      gl.activeTexture(gl.TEXTURE0 + unit);
      gl.bindTexture(gl.TEXTURE_2D, tex);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([32, 24, 18, 255]));
      return tex;
    };
    const tArt = makeTex(0), tDepth = makeTex(1);
    gl.uniform1i(gl.getUniformLocation(prog, "uArt"), 0);
    gl.uniform1i(gl.getUniformLocation(prog, "uDepth"), 1);
    const uTilt = gl.getUniformLocation(prog, "uTilt");
    const uTime = gl.getUniformLocation(prog, "uTime");
    const uAmp = gl.getUniformLocation(prog, "uAmp");
    let seq = 0, ready = false;
    const upload = (unit, tex, src, cb) => {
      const my = seq;
      const img = new Image();
      img.decoding = "async";
      img.onload = () => {
        if (my !== seq) return;
        gl.activeTexture(gl.TEXTURE0 + unit);
        gl.bindTexture(gl.TEXTURE_2D, tex);
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, img);
        cb?.();
      };
      img.src = src;
    };
    return {
      load(artSrc, depthSrc) {
        seq++; ready = false;
        let got = 0;
        const done = () => { if (++got === 2) ready = true; };
        upload(0, tArt, artSrc, done);
        upload(1, tDepth, depthSrc, done);
      },
      draw(tx, ty, sec, amp) {
        if (!ready) return;
        const dpr = Math.min(window.devicePixelRatio || 1, 2);
        const w = Math.max(1, Math.round(canvas.clientWidth * dpr));
        const h = Math.max(1, Math.round(canvas.clientHeight * dpr));
        if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; }
        gl.viewport(0, 0, w, h);
        gl.uniform2f(uTilt, tx, ty);
        gl.uniform1f(uTime, sec);
        gl.uniform1f(uAmp, amp);
        gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
      },
      dispose() { try { gl.getExtension("WEBGL_lose_context")?.loseContext(); } catch { /* ignore */ } }
    };
  }

  // ---- Build Bottom Navigation Dock ----
  const dock = doc.createElement("nav");
  dock.id = "m-dock";
  dock.setAttribute("role", "tablist");
  dock.setAttribute("aria-label", "Explore Ochrebound");
  dock.innerHTML = [
    '<button type="button" role="tab" data-view="basin" aria-selected="true"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 18h18M5 18v-6a7 7 0 0 1 14 0v6M12 5v2"/></svg><span>Basin</span></button>',
    '<button type="button" role="tab" data-view="folio" aria-selected="false"><svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="8"/><circle cx="12" cy="12" r="2.2"/><path d="M12 4v2M12 18v2"/></svg><span>Sound Folio</span><i class="m-dot" id="m-audio-dot" aria-hidden="true"></i></button>',
    '<button type="button" role="tab" data-view="press" aria-selected="false"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="4" y="4" width="16" height="16" rx="1.5"/><path d="M4 15l5-5 4 4 3-3 4 4"/></svg><span>Press</span></button>'
  ].join("");
  doc.body.appendChild(dock);

  // ---- Lazy Sound Folio Room ----
  const folioRoom = doc.createElement("section");
  folioRoom.id = "m-folio";
  folioRoom.className = "m-room";
  folioRoom.setAttribute("role", "tabpanel");
  folioRoom.setAttribute("aria-label", "The Sound Folio");
  folioRoom.hidden = true;
  folioRoom.innerHTML = [
    '<div class="m-wall" id="mf-wall" aria-hidden="true"></div>',
    '<div class="m-room-inner">',
    '  <header class="m-room-head"><h2 class="m-room-title">The Sound Folio</h2><span class="m-room-kicker" id="mf-head-cat">OCHRE-00</span></header>',
    '  <div class="mf-layout">',
    '    <div>',
    '      <div class="mf-stage-wrap" id="mf-stage" role="button" tabindex="0" aria-label="View full-size living jacket">',
    '        <img class="mf-fallback" id="mf-art" alt="">',
    '        <canvas class="mf-gl" id="mf-gl" aria-hidden="true"></canvas>',
    '        <img class="mf-type" id="mf-type" alt="" aria-hidden="true">',
    '        <div class="mf-sheen" aria-hidden="true"></div>',
    '        <span class="mf-badge" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M15 3h6v6M9 21H3v-6M21 3l-7 7M3 21l7-7"/></svg></span>',
    '      </div>',
    '    </div>',
    '    <div class="mf-info">',
    '      <div class="mf-meta">',
    '        <div class="mf-cat" id="mf-cat">OCHRE-00</div>',
    '        <h3 class="mf-title" id="mf-title">Ochrebound</h3>',
    '        <p class="mf-sub" id="mf-sub"></p>',
    '        <p class="mf-epi" id="mf-epi"></p>',
    '      </div>',
    '      <div class="mf-mech"><div class="mf-part-box"><img class="mf-part" id="mf-part" alt="" aria-hidden="true"></div><span class="mf-mech-txt" id="mf-mech-txt"></span></div>',
    '      <div class="mf-wave-row"><span class="mf-time" id="mf-now">0:00</span><div class="mf-wave-wrap" id="mf-wave-wrap" role="slider" aria-label="Seek track" aria-valuemin="0" aria-valuemax="100" aria-valuenow="0" tabindex="0"><canvas id="mf-wave"></canvas></div><span class="mf-time" id="mf-whole">0:00</span></div>',
    '      <div class="mf-controls">',
    '        <button class="mf-ctl" type="button" id="mf-prev" aria-label="Previous piece"><svg viewBox="0 0 24 24"><path d="M19 20L9 12l10-8v16zM5 19V5"/></svg></button>',
    '        <button class="mf-ctl play" type="button" id="mf-play" aria-label="Play"><svg viewBox="0 0 24 24" id="mf-play-ico"><polygon points="6,4 20,12 6,20"/></svg></button>',
    '        <button class="mf-ctl" type="button" id="mf-next" aria-label="Next piece"><svg viewBox="0 0 24 24"><path d="M5 4l10 8-10 8V4zM19 5v14"/></svg></button>',
    '        <button class="mf-ctl mode-btn" type="button" id="mf-mode" aria-label="Repeat mode">Archive</button>',
    '      </div>',
    '      <p class="mf-note" id="mf-note" aria-live="polite"></p>',
    '    </div>',
    '  </div>',
    '  <div class="mf-shelf" id="mf-shelf" aria-label="Soundtrack pressings"></div>',
    '</div>'
  ].join("");
  doc.body.appendChild(folioRoom);

  // ---- Lazy Press, Cinema & Atmosphere Mixer Room ----
  const pressRoom = doc.createElement("section");
  pressRoom.id = "m-press";
  pressRoom.className = "m-room";
  pressRoom.setAttribute("role", "tabpanel");
  pressRoom.setAttribute("aria-label", "Press, Cinema and Atmosphere");
  pressRoom.hidden = true;
  pressRoom.innerHTML = [
    '<div class="m-wall" style="background-image:url(title.webp)" aria-hidden="true"></div>',
    '<div class="m-room-inner">',
    '  <header class="m-room-head"><h2 class="m-room-title">Press &amp; Cinema</h2><span class="m-room-kicker">Ibrahim Sultan</span></header>',
    '  <section class="mp-section">',
    '    <h3 class="mp-h">Basin Cinema</h3>',
    '    <p class="mp-p">Streamed only when you tap play. Sound Folio pauses automatically.</p>',
    '    <div class="mp-films">',
    '      <button type="button" class="mp-film-card" data-film="teaser"><div class="mp-film-thumb"><img data-lazy="film/teaser-poster.webp" alt="Arrival teaser poster"><span class="mp-play-tag"><svg viewBox="0 0 12 12"><polygon points="2,1 11,6 2,11"/></svg></span></div><b>Arrival Teaser</b><em>5 seconds</em></button>',
    '      <button type="button" class="mp-film-card" data-film="opening"><div class="mp-film-thumb"><img data-lazy="film/poster.webp" alt="Opening film poster"><span class="mp-play-tag"><svg viewBox="0 0 12 12"><polygon points="2,1 11,6 2,11"/></svg></span></div><b>Opening Film</b><em>62 seconds</em></button>',
    '    </div>',
    '  </section>',
    '  <section class="mp-section">',
    '    <h3 class="mp-h">World Atmosphere</h3>',
    '    <p class="mp-p">Layer real street beds alone or beneath the Sound Folio score.</p>',
    '    <div class="mp-mixer" id="mp-mixer"></div>',
    '  </section>',
    '  <section class="mp-section">',
    '    <h3 class="mp-h">Motion Lithographs</h3>',
    '    <p class="mp-p">First Light and After Curfew from the living presshouse.</p>',
    '    <div class="mp-films">',
    '      <div class="mp-film-card"><div class="mp-film-thumb"><video muted loop playsinline preload="none" data-lazy-vid="menu/print-day.mp4" data-lazy-poster="title.webp"></video></div><b>First Light</b><em>Day print</em></div>',
    '      <div class="mp-film-card"><div class="mp-film-thumb"><video muted loop playsinline preload="none" data-lazy-vid="menu/print-night.mp4" data-lazy-poster="film/poster.webp"></video></div><b>After Curfew</b><em>Night print</em></div>',
    '    </div>',
    '  </section>',
    '  <section class="mp-section">',
    '    <h3 class="mp-h">Collector Plates</h3>',
    '    <p class="mp-p">Tap any plate to open the depth-relief viewer.</p>',
    '    <div class="mp-gallery" id="mp-gallery"></div>',
    '  </section>',
    '  <section class="mp-section">',
    '    <div class="mp-crest"><img data-lazy="menu/colossus-ridge.svg" class="mp-crest-ridge" alt="" aria-hidden="true"><img data-lazy="menu/seal-crest.svg" class="mp-crest-seal" alt="" aria-hidden="true"></div>',
    '    <h3 class="mp-h" style="text-align:center">Desktop Edition</h3>',
    '    <p class="mp-p" style="text-align:center">The playable 2.5D exploration world runs in a desktop browser with keyboard or controller. Share this link to open Ochrebound on your computer.</p>',
    '    <div style="display:flex;flex-wrap:wrap;gap:8px;justify-content:center">',
    '      <button class="mg-btn" type="button" id="mp-copy">Copy game link</button>',
    '      <a class="mg-btn" href="https://docs.ochrebound.ibrahimsultan.com/" target="_blank" rel="noopener">Field Guide</a>',
    '    </div>',
    '    <p class="mp-p" id="mp-status" style="text-align:center;color:var(--m-brass)" aria-live="polite"></p>',
    '    <img data-lazy="menu/horizon-aqueduct.svg" class="mp-horizon" alt="" aria-hidden="true">',
    '  </section>',
    '</div>'
  ].join("");
  doc.body.appendChild(pressRoom);

  // ---- Poster / Depth Inspector & Cinema Modal ----
  const posterModal = doc.createElement("div");
  posterModal.id = "m-poster";
  posterModal.className = "m-modal";
  posterModal.setAttribute("role", "dialog");
  posterModal.setAttribute("aria-modal", "true");
  posterModal.setAttribute("aria-label", "Collector plate viewer");
  posterModal.hidden = true;
  posterModal.innerHTML = [
    '<button type="button" class="m-modal-close" id="m-poster-close" aria-label="Close plate"><svg viewBox="0 0 24 24"><path d="M5 5l14 14M19 5L5 19"/></svg></button>',
    '<div class="m-poster-inner">',
    '  <div class="m-poster-box" id="m-poster-box"><img id="m-poster-img" alt=""><canvas id="m-poster-gl" aria-hidden="true"></canvas><img id="m-poster-type" alt="" aria-hidden="true"></div>',
    '  <div><div class="mf-cat" id="m-poster-cat"></div><h3 class="mf-title" id="m-poster-title"></h3><p class="mf-epi" id="m-poster-epi"></p></div>',
    '</div>'
  ].join("");
  doc.body.appendChild(posterModal);

  const cinemaModal = doc.createElement("div");
  cinemaModal.id = "m-cinema";
  cinemaModal.className = "m-modal";
  cinemaModal.setAttribute("role", "dialog");
  cinemaModal.setAttribute("aria-modal", "true");
  cinemaModal.setAttribute("aria-label", "Ochrebound film");
  cinemaModal.hidden = true;
  cinemaModal.innerHTML = [
    '<button type="button" class="m-modal-close" id="m-cinema-close" aria-label="Close film"><svg viewBox="0 0 24 24"><path d="M5 5l14 14M19 5L5 19"/></svg></button>',
    '<div class="m-cinema-box"><h3 class="mf-title" id="m-cinema-title"></h3><video id="m-cinema-vid" controls playsinline preload="auto"></video><p class="mf-sub" id="m-cinema-sub"></p></div>'
  ].join("");
  doc.body.appendChild(cinemaModal);

  // ---- Audio engine (single shared Audio element + lazy Web Audio analyser) ----
  const audioEl = new Audio();
  audioEl.preload = "none";
  audioEl.crossOrigin = "anonymous";
  let ac = null, analyser = null, freqBins = null, masterGain = null, audioConnected = false;
  const connectWebAudio = () => {
    if (audioConnected) return;
    try {
      const AC = window.AudioContext || window.webkitAudioContext;
      if (!AC) return;
      ac = new AC();
      const src = ac.createMediaElementSource(audioEl);
      analyser = ac.createAnalyser();
      analyser.fftSize = 128;
      freqBins = new Uint8Array(analyser.frequencyBinCount);
      masterGain = ac.createGain();
      masterGain.gain.value = 1;
      src.connect(analyser);
      analyser.connect(masterGain);
      masterGain.connect(ac.destination);
      audioConnected = true;
    } catch { /* fallback to direct HTMLAudioElement playback */ }
  };

  let curView = "basin", curIdx = 1, repeatMode = 0; // 0=Archive, 1=One, 2=Once
  const MODES = ["Archive", "One", "Once"];
  let folioInited = false, pressInited = false, shader = null, posterShader = null;
  let tiltTX = 0, tiltTY = 0, tiltX = 0, tiltY = 0, mechAngle = 0, mechOmega = 0, lastFrame = performance.now();
  let waveSeed = [];
  const makeWaveSeed = (idx) => {
    waveSeed = [];
    for (let i = 0; i < 64; i++) {
      const p = Math.sin(i * 0.24 + idx * 1.9) * 0.34 + Math.cos(i * 0.58 - idx * 0.8) * 0.22 + 0.44;
      waveSeed.push(Math.max(0.14, Math.min(0.96, p)));
    }
  };
  makeWaveSeed(curIdx);

  const audioDot = doc.getElementById("m-audio-dot");
  const playIco = doc.getElementById("mf-play-ico");
  const playBtn = doc.getElementById("mf-play");
  const noteEl = doc.getElementById("mf-note");
  const paintTransport = () => {
    const playing = !audioEl.paused && !audioEl.ended;
    audioDot?.classList.toggle("on", playing);
    if (playIco) playIco.innerHTML = playing ? '<rect x="6" y="4" width="4" height="16"/><rect x="14" y="4" width="4" height="16"/>' : '<polygon points="6,4 20,12 6,20"/>';
    if (playBtn) playBtn.setAttribute("aria-label", playing ? "Pause" : "Play");
  };

  const syncMediaSession = (tr) => {
    if (!("mediaSession" in navigator) || !tr) return;
    try {
      navigator.mediaSession.metadata = new MediaMetadata({
        title: tr.title,
        artist: "Ibrahim Sultan",
        album: "Ochrebound Original Soundtrack",
        artwork: [{ src: jacketUrl(tr.art, "art"), sizes: "1254x1254", type: "image/jpeg" }]
      });
      navigator.mediaSession.setActionHandler("play", () => startTrack(curIdx));
      navigator.mediaSession.setActionHandler("pause", () => { audioEl.pause(); paintTransport(); });
      navigator.mediaSession.setActionHandler("previoustrack", () => stepTrack(-1));
      navigator.mediaSession.setActionHandler("nexttrack", () => stepTrack(1));
    } catch { /* optional */ }
  };

  const renderShelf = () => {
    const shelf = doc.getElementById("mf-shelf");
    if (!shelf || shelf.childElementCount) return;
    ARCHIVE.forEach((tr, i) => {
      const btn = doc.createElement("button");
      btn.type = "button";
      btn.className = "mf-tile" + (i === curIdx ? " active" : "");
      btn.dataset.idx = String(i);
      btn.setAttribute("aria-label", `${tr.cat} ${tr.title}`);
      btn.innerHTML = `<img src="${jacketUrl(tr.art, "wall")}" data-thumb="${jacketUrl(tr.art, "art")}" alt="" loading="lazy"><span>${tr.num}</span>`;
      btn.addEventListener("click", () => {
        vibe(8);
        const wasPlaying = !audioEl.paused && !audioEl.ended;
        selectTrack(i, wasPlaying && !!tr.audio);
      });
      shelf.appendChild(btn);
    });
    // Upgrade tiny walls to crisp artwork thumbnails lazily inside shelf
    shelf.querySelectorAll("[data-thumb]").forEach((img) => {
      img.src = img.dataset.thumb;
    });
  };

  const selectTrack = (idx, autoPlay) => {
    curIdx = (idx + ARCHIVE.length) % ARCHIVE.length;
    const tr = ARCHIVE[curIdx];
    doc.getElementById("mf-head-cat").textContent = tr.cat;
    doc.getElementById("mf-cat").textContent = `${tr.cat} / ${tr.key}`;
    doc.getElementById("mf-title").textContent = tr.title;
    doc.getElementById("mf-sub").textContent = `${tr.role} / ${tr.place} / ${tr.hour}`;
    doc.getElementById("mf-epi").textContent = tr.epigraph;
    doc.getElementById("mf-mech-txt").textContent = `${tr.mech} / ${tr.bpm} BPM`;
    doc.getElementById("mf-whole").textContent = tr.length ? fmt(tr.length) : "5 pieces";
    doc.getElementById("mf-wall").style.backgroundImage = `url(${jacketUrl(tr.art, "wall")})`;
    doc.getElementById("mf-art").src = jacketUrl(tr.art, "art");
    doc.getElementById("mf-type").src = jacketUrl(tr.art, "type");
    doc.getElementById("mf-part").src = `${SA}soundtrack/parts/${tr.part}`;
    if (shader) shader.load(jacketUrl(tr.art, "art"), jacketUrl(tr.art, "depth"));
    makeWaveSeed(curIdx);
    doc.querySelectorAll("#mf-shelf .mf-tile").forEach((el, i) => el.classList.toggle("active", i === curIdx));
    doc.querySelector(`#mf-shelf .mf-tile[data-idx="${curIdx}"]`)?.scrollIntoView({ inline: "center", block: "nearest", behavior: "smooth" });
    if (noteEl) noteEl.textContent = tr.audio ? "" : "Tap Play to begin the five-piece archive.";
    syncMediaSession(tr);
    if (autoPlay) startTrack(curIdx);
    else if (tr.audio && audioEl.getAttribute("data-id") !== tr.id) {
      audioEl.pause();
      audioEl.src = tr.audio;
      audioEl.setAttribute("data-id", tr.id);
      doc.getElementById("mf-now").textContent = "0:00";
      paintTransport();
    }
  };

  const startTrack = (idx) => {
    let target = idx;
    if (!ARCHIVE[target].audio) target = 1; // OCHRE-00 launches OCHRE-01
    if (target !== curIdx) selectTrack(target, false);
    const tr = ARCHIVE[curIdx];
    connectWebAudio();
    if (ac && ac.state === "suspended") ac.resume().catch(() => {});
    if (audioEl.getAttribute("data-id") !== tr.id) {
      audioEl.src = tr.audio;
      audioEl.setAttribute("data-id", tr.id);
    }
    if (noteEl) noteEl.textContent = "Loading recording...";
    audioEl.play().then(() => {
      if (noteEl) noteEl.textContent = "";
      paintTransport();
      syncMediaSession(tr);
    }).catch((err) => {
      if (noteEl) noteEl.textContent = err?.name === "NotAllowedError" ? "Tap Play to enable audio." : "Could not play this recording.";
      paintTransport();
    });
  };

  const stepTrack = (delta) => {
    let next = (curIdx + delta + ARCHIVE.length) % ARCHIVE.length;
    if (!ARCHIVE[next].audio) next = (next + delta + ARCHIVE.length) % ARCHIVE.length;
    selectTrack(next, !audioEl.paused || !!audioEl.currentTime);
  };

  audioEl.addEventListener("ended", () => {
    if (repeatMode === 1) { audioEl.currentTime = 0; audioEl.play().catch(() => {}); return; }
    if (repeatMode === 0) { stepTrack(1); return; }
    paintTransport();
  });
  audioEl.addEventListener("pause", paintTransport);
  audioEl.addEventListener("play", paintTransport);
  audioEl.addEventListener("timeupdate", () => {
    const dur = audioEl.duration || ARCHIVE[curIdx].length || 1;
    doc.getElementById("mf-now").textContent = fmt(audioEl.currentTime);
    if (audioEl.duration) doc.getElementById("mf-whole").textContent = fmt(audioEl.duration);
    const pct = Math.round((audioEl.currentTime / dur) * 100);
    doc.getElementById("mf-wave-wrap")?.setAttribute("aria-valuenow", String(pct));
  });

  const initFolio = () => {
    if (folioInited) return;
    folioInited = true;
    const glCanvas = doc.getElementById("mf-gl");
    if (glCanvas) shader = createDepthShader(glCanvas);
    renderShelf();
    selectTrack(curIdx, false);

    doc.getElementById("mf-play")?.addEventListener("click", () => {
      vibe(12);
      if (audioEl.paused || audioEl.ended) startTrack(curIdx);
      else { audioEl.pause(); paintTransport(); }
    });
    doc.getElementById("mf-prev")?.addEventListener("click", () => { vibe(8); stepTrack(-1); });
    doc.getElementById("mf-next")?.addEventListener("click", () => { vibe(8); stepTrack(1); });
    doc.getElementById("mf-mode")?.addEventListener("click", (e) => {
      vibe(8);
      repeatMode = (repeatMode + 1) % MODES.length;
      e.currentTarget.textContent = MODES[repeatMode];
    });

    // Touch waveform scrubber
    const waveWrap = doc.getElementById("mf-wave-wrap");
    const seekByEvent = (e) => {
      const box = waveWrap.getBoundingClientRect();
      const frac = Math.max(0, Math.min(1, (e.clientX - box.left) / Math.max(1, box.width)));
      const dur = audioEl.duration || ARCHIVE[curIdx].length || 0;
      if (dur > 0 && audioEl.getAttribute("data-id")) audioEl.currentTime = frac * dur;
    };
    let scrubbing = false;
    waveWrap?.addEventListener("pointerdown", (e) => { scrubbing = true; waveWrap.setPointerCapture?.(e.pointerId); seekByEvent(e); });
    waveWrap?.addEventListener("pointermove", (e) => { if (scrubbing) seekByEvent(e); });
    waveWrap?.addEventListener("pointerup", () => { scrubbing = false; });

    // Swipe jacket left/right to change tracks; tap to open Full-Size Living Poster
    const stage = doc.getElementById("mf-stage");
    let dragX0 = 0, moved = false;
    stage?.addEventListener("pointerdown", (e) => { dragX0 = e.clientX; moved = false; });
    stage?.addEventListener("pointermove", (e) => {
      const dx = e.clientX - dragX0;
      if (Math.abs(dx) > 12) moved = true;
      const box = stage.getBoundingClientRect();
      const lx = Math.max(6, Math.min(94, ((e.clientX - box.left) / Math.max(1, box.width)) * 100));
      const ly = Math.max(6, Math.min(94, ((e.clientY - box.top) / Math.max(1, box.height)) * 100));
      stage.style.setProperty("--fx", `${lx}%`);
      stage.style.setProperty("--fy", `${ly}%`);
    });
    stage?.addEventListener("pointerup", (e) => {
      const dx = e.clientX - dragX0;
      if (dx > 52) { vibe(8); stepTrack(-1); }
      else if (dx < -52) { vibe(8); stepTrack(1); }
      else if (!moved) {
        const tr = ARCHIVE[curIdx];
        openPoster(tr.cat, tr.title, tr.epigraph, jacketUrl(tr.art, "art"), jacketUrl(tr.art, "depth"), jacketUrl(tr.art, "type"), false);
      }
    });
    stage?.addEventListener("keydown", (e) => {
      if (e.key === "Enter" || e.key === " ") {
        e.preventDefault();
        const tr = ARCHIVE[curIdx];
        openPoster(tr.cat, tr.title, tr.epigraph, jacketUrl(tr.art, "art"), jacketUrl(tr.art, "depth"), jacketUrl(tr.art, "type"), false);
      }
    });
  };

  // ---- World Atmosphere Mixer & Press Room ----
  const bedPlayers = {};
  const pauseAllBeds = () => {
    Object.values(bedPlayers).forEach((b) => {
      if (!b.el.paused) { b.wasOn = true; b.el.pause(); }
    });
  };
  const resumeBeds = () => {
    Object.values(bedPlayers).forEach((b) => {
      if (b.wasOn) { b.wasOn = false; b.el.play().catch(() => {}); }
    });
  };

  const initPress = () => {
    if (pressInited) return;
    pressInited = true;
    pressRoom.querySelectorAll("[data-lazy]").forEach((img) => { img.src = img.dataset.lazy; });
    pressRoom.querySelectorAll("[data-lazy-vid]").forEach((vid) => {
      if (vid.dataset.lazyPoster) vid.poster = vid.dataset.lazyPoster;
      vid.src = vid.dataset.lazyVid;
      vid.play().catch(() => {});
    });

    // Ambience Mixer
    const mixer = doc.getElementById("mp-mixer");
    BEDS.forEach((b) => {
      const el = new Audio();
      el.loop = true; el.preload = "none"; el.volume = 0.55;
      bedPlayers[b.id] = { el, wasOn: false };
      const row = doc.createElement("div");
      row.className = "mp-bed";
      row.innerHTML = [
        `<button type="button" class="mp-bed-btn" aria-label="Toggle ${b.label}"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="${b.icon}"/></svg></button>`,
        `<div class="mp-bed-mid"><span class="mp-bed-label">${b.label}</span><input type="range" min="0" max="100" value="55" aria-label="${b.label} volume"></div>`,
        '<span class="mp-bed-val">Off</span>'
      ].join("");
      const btn = row.querySelector("button"), rng = row.querySelector("input"), val = row.querySelector(".mp-bed-val");
      btn.addEventListener("click", () => {
        vibe(8);
        if (!el.getAttribute("src")) el.src = b.src;
        if (el.paused) {
          el.play().then(() => { btn.classList.add("on"); val.textContent = `${rng.value}%`; }).catch(() => { val.textContent = "Tap"; });
        } else {
          el.pause(); btn.classList.remove("on"); val.textContent = "Off";
        }
      });
      rng.addEventListener("input", () => {
        el.volume = Math.max(0, Math.min(1, Number(rng.value) / 100));
        if (!el.paused) val.textContent = `${rng.value}%`;
      });
      mixer.appendChild(row);
    });

    // Gallery: all 8 jackets + Valley Sketch + Basin Panorama
    const gal = doc.getElementById("mp-gallery");
    const cards = [
      ...ARCHIVE.map((tr) => ({ cat: tr.cat, title: tr.title, sub: tr.hour, epi: tr.epigraph, art: jacketUrl(tr.art, "art"), depth: jacketUrl(tr.art, "depth"), type: jacketUrl(tr.art, "type"), wide: false })),
      ...GALLERY_EXTRA.map((g) => ({ cat: g.cat, title: g.title, sub: g.note, epi: g.epigraph, art: jacketUrl(g.art, "art"), depth: jacketUrl(g.art, "depth"), type: jacketUrl(g.art, "type"), wide: false })),
      { cat: "PLATE I", title: "The Old Quarter", sub: "Painted panorama", epi: "Sunlit terracotta roofs beneath Orom-Bael and the great aqueduct.", art: "menu/folio-1280.webp", depth: null, type: null, wide: true },
      { cat: "PLATE II", title: "Etched Valley Study", sub: "First sketch", epi: "Ink proof of the Basin drawn before colour touched the sheet.", art: "menu/folio-sketch.webp", depth: null, type: null, wide: true }
    ];
    cards.forEach((c) => {
      const btn = doc.createElement("button");
      btn.type = "button";
      btn.className = "mp-plate" + (c.wide ? " wide" : "");
      btn.innerHTML = `<img src="${c.art}" alt="${c.title}" loading="lazy"><span>${c.title}</span><em>${c.sub}</em>`;
      btn.addEventListener("click", () => {
        vibe(8);
        openPoster(c.cat, c.title, c.epi, c.art, c.depth, c.type, c.wide);
      });
      gal.appendChild(btn);
    });

    pressRoom.querySelectorAll("[data-film]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const isTeaser = btn.dataset.film === "teaser";
        openCinema(isTeaser ? "Arrival Teaser" : "Opening Film", isTeaser ? "film/teaser.mp4" : "film/opening.mp4", isTeaser ? "film/teaser-poster.webp" : "film/poster.webp", isTeaser ? "Five seconds over the aqueduct." : "Sixty-two seconds across the Ochre Basin.");
      });
    });

    doc.getElementById("mp-copy")?.addEventListener("click", () => {
      const url = location.href.split("#")[0].split("?")[0];
      const st = doc.getElementById("mp-status");
      const ok = () => { if (st) st.textContent = "Link copied. Open it on your computer."; };
      if (navigator.clipboard?.writeText) navigator.clipboard.writeText(url).then(ok).catch(() => { if (st) st.textContent = url; });
      else if (st) st.textContent = url;
    });
  };

  // ---- Modals: Living Poster & Cinema Theater ----
  let posterActive = false, folioPausedForCinema = false;
  const openPoster = (cat, title, epi, artSrc, depthSrc, typeSrc, wide) => {
    const box = doc.getElementById("m-poster-box");
    const img = doc.getElementById("m-poster-img");
    const glCanvas = doc.getElementById("m-poster-gl");
    const typeImg = doc.getElementById("m-poster-type");
    box.classList.toggle("wide", !!wide);
    img.src = artSrc;
    typeImg.hidden = !typeSrc;
    if (typeSrc) typeImg.src = typeSrc;
    doc.getElementById("m-poster-cat").textContent = cat;
    doc.getElementById("m-poster-title").textContent = title;
    doc.getElementById("m-poster-epi").textContent = epi;
    if (depthSrc) {
      glCanvas.hidden = false;
      if (!posterShader) posterShader = createDepthShader(glCanvas);
      posterShader?.load(artSrc, depthSrc);
    } else {
      glCanvas.hidden = true;
    }
    posterActive = true;
    posterModal.hidden = false;
    requestAnimationFrame(() => posterModal.classList.add("open"));
  };
  const closePoster = () => {
    posterActive = false;
    posterModal.classList.remove("open");
    setTimeout(() => { if (!posterActive) posterModal.hidden = true; }, 280);
  };
  doc.getElementById("m-poster-close")?.addEventListener("click", closePoster);
  posterModal.addEventListener("click", (e) => { if (e.target === posterModal) closePoster(); });

  const cinemaVid = doc.getElementById("m-cinema-vid");
  const openCinema = (title, src, poster, sub) => {
    folioPausedForCinema = !audioEl.paused && !audioEl.ended;
    if (folioPausedForCinema) audioEl.pause();
    pauseAllBeds();
    doc.getElementById("m-cinema-title").textContent = title;
    doc.getElementById("m-cinema-sub").textContent = sub;
    cinemaVid.poster = poster;
    cinemaVid.src = src;
    cinemaModal.hidden = false;
    requestAnimationFrame(() => cinemaModal.classList.add("open"));
    cinemaVid.play().catch(() => {});
  };
  const closeCinema = () => {
    cinemaModal.classList.remove("open");
    cinemaVid.pause();
    cinemaVid.removeAttribute("src");
    cinemaVid.load();
    setTimeout(() => { cinemaModal.hidden = true; }, 280);
    if (folioPausedForCinema) { folioPausedForCinema = false; audioEl.play().catch(() => {}); }
    resumeBeds();
  };
  doc.getElementById("m-cinema-close")?.addEventListener("click", closeCinema);
  cinemaModal.addEventListener("click", (e) => { if (e.target === cinemaModal) closeCinema(); });

  // ---- View Router ----
  const setView = (view) => {
    if (curView === view) return;
    curView = view;
    dock.querySelectorAll("button").forEach((b) => b.setAttribute("aria-selected", String(b.dataset.view === view)));
    if (view === "folio") {
      initFolio();
      folioRoom.hidden = false;
      pressRoom.classList.remove("open");
      setTimeout(() => { if (curView !== "press") pressRoom.hidden = true; }, 320);
      requestAnimationFrame(() => folioRoom.classList.add("open"));
    } else if (view === "press") {
      initPress();
      pressRoom.hidden = false;
      folioRoom.classList.remove("open");
      setTimeout(() => { if (curView !== "folio") folioRoom.hidden = true; }, 320);
      requestAnimationFrame(() => pressRoom.classList.add("open"));
      pressRoom.querySelectorAll("video").forEach((v) => v.play().catch(() => {}));
    } else {
      folioRoom.classList.remove("open");
      pressRoom.classList.remove("open");
      setTimeout(() => {
        if (curView === "basin") { folioRoom.hidden = true; pressRoom.hidden = true; }
      }, 320);
      pressRoom.querySelectorAll("video").forEach((v) => v.pause());
    }
  };
  dock.querySelectorAll("button").forEach((btn) => {
    btn.addEventListener("click", () => { vibe(8); setView(btn.dataset.view); });
  });

  // ---- Shared Pointer / Tilt tracking & Animation Loop (WebGL + Clockwork Inertia + Live Ink Waveform) ----
  if (!REDUCE) {
    window.addEventListener("pointermove", (e) => {
      const vw = Math.max(1, window.innerWidth || 390), vh = Math.max(1, window.innerHeight || 844);
      tiltTX = Math.max(-1, Math.min(1, (e.clientX / vw - 0.5) * 2));
      tiltTY = Math.max(-1, Math.min(1, (e.clientY / vh - 0.5) * 2));
    }, { passive: true });
    window.addEventListener("deviceorientation", (e) => {
      if (typeof e.gamma === "number" && typeof e.beta === "number") {
        tiltTX = Math.max(-1, Math.min(1, e.gamma / 28));
        tiltTY = Math.max(-1, Math.min(1, (e.beta - 42) / 34));
      }
    }, { passive: true });
  }

  const drawWave = (amp, t) => {
    const cvs = doc.getElementById("mf-wave");
    if (!cvs || !cvs.getContext) return;
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const w = Math.max(1, cvs.clientWidth), h = Math.max(1, cvs.clientHeight);
    if (cvs.width !== Math.round(w * dpr) || cvs.height !== Math.round(h * dpr)) {
      cvs.width = Math.round(w * dpr); cvs.height = Math.round(h * dpr);
    }
    const ctx = cvs.getContext("2d");
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);
    const dur = audioEl.duration || ARCHIVE[curIdx].length || 1;
    const prog = Math.max(0, Math.min(1, audioEl.currentTime / dur));
    const n = waveSeed.length, step = w / n;
    for (let i = 0; i < n; i++) {
      let lv = waveSeed[i];
      if (!audioEl.paused && freqBins && analyser) {
        const bin = freqBins[Math.min(freqBins.length - 1, Math.floor((i / n) * freqBins.length * 0.72))];
        lv = lv * 0.48 + (bin / 255) * 0.72;
      } else if (!audioEl.paused) {
        lv = lv * (0.75 + 0.25 * Math.sin(t * 4.2 + i * 0.35));
      }
      const bh = Math.max(3, lv * (h - 10));
      const x = i * step + step * 0.25;
      const done = i / n <= prog;
      ctx.fillStyle = done ? "rgba(226, 180, 98, 0.92)" : "rgba(244, 236, 221, 0.28)";
      ctx.fillRect(x, (h - bh) * 0.5, Math.max(1.5, step * 0.48), bh);
    }
    // Brass playhead nib
    const nx = prog * w;
    ctx.fillStyle = "#f4d28b";
    ctx.fillRect(Math.max(0, nx - 1.5), 2, 3, h - 4);
  };

  const loop = (ts) => {
    const dt = Math.min(0.05, Math.max(0.001, (ts - lastFrame) * 0.001));
    lastFrame = ts;
    const sec = ts * 0.001;
    tiltX += (tiltTX - tiltX) * 0.08;
    tiltY += (tiltTY - tiltY) * 0.08;

    let amp = 0;
    if (analyser && freqBins && !audioEl.paused) {
      analyser.getByteFrequencyData(freqBins);
      let sum = 0;
      for (let i = 0; i < 20; i++) sum += freqBins[i];
      amp = sum / (20 * 255);
    } else if (!audioEl.paused) {
      amp = 0.22 + 0.14 * Math.sin(sec * 3.1);
    }

    if (curView === "folio" && !folioRoom.hidden) {
      shader?.draw(tiltX, tiltY, sec, amp);
      const typeEl = doc.getElementById("mf-type");
      if (typeEl) typeEl.style.transform = `translate3d(${(tiltX * 5).toFixed(2)}px, ${(tiltY * 3).toFixed(2)}px, 0)`;
      // Clockwork inertia (spinUp / coastDown tau matching FolioMotion.cs)
      const tr = ARCHIVE[curIdx];
      const targetOmega = !audioEl.paused && !audioEl.ended ? (360 * tr.turnsPerBar) / ((60 * 4) / tr.bpm) : 0;
      const tau = targetOmega > mechOmega ? tr.spinUp : tr.coastDown;
      mechOmega += (targetOmega - mechOmega) * (1 - Math.exp(-dt / Math.max(0.2, tau)));
      if (!REDUCE) mechAngle = (mechAngle + mechOmega * dt) % 360;
      const part = doc.getElementById("mf-part");
      if (part) part.style.transform = `rotate(${mechAngle.toFixed(2)}deg)`;
      drawWave(amp, sec);
    }
    if (posterActive) {
      posterShader?.draw(tiltX, tiltY, sec, amp);
      const pt = doc.getElementById("m-poster-type");
      if (pt && !pt.hidden) pt.style.transform = `translate3d(${(tiltX * 6).toFixed(2)}px, ${(tiltY * 4).toFixed(2)}px, 0)`;
    }
    requestAnimationFrame(loop);
  };
  requestAnimationFrame(loop);

  doc.addEventListener("keydown", (e) => {
    if (e.key === "Escape") {
      if (!cinemaModal.hidden) closeCinema();
      else if (!posterModal.hidden) closePoster();
    }
  });
})();
