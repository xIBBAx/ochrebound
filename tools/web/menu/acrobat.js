/* The loader's acrobat (3 Dec 2026, owner: "Ishia should do butter smooth acrobatics, every action unique, at least 7,
   like Vector's stances"). Real parkour motion capture seen side-on (tools/art/acrobat.py): a run and seven tricks, each
   answering something on the walkway: a parapet (speed vault), a baker's table (slide), a stone bench (kong vault), a
   trough (running front flip), an iron bar (underbar swing), a potter's cart (dive and roll), rubble (twist flip).
   Ishia is drawn as vector parts nested at her joints; every part, the stones, the obstacles, the dust and her shadow are
   compositor animations (Web Animations, transform and opacity only) locked to one start time, so she moves at the
   display's own refresh rate and keeps moving while the engine downloads and compiles, whatever the main thread does. */
(function () {
  "use strict";
  let DATA = /*ACRODATA*/null;
  const NS = "http://www.w3.org/2000/svg";
  const INK = "#2c1811", FAR = "#4a2e24", SCARF = "#9a3b22", STONE = "rgba(80,48,14,.5)", STONE2 = "rgba(80,48,14,.3)";
  const ANCHOR = 112, SCENE_W = 300, SCENE_H = 128, GROUND = 112;     // her ground point inside the scene (px)

  function decode(tr) {
    const nch = tr[0], n = tr[1];
    const f = new Array(n); let acc = 0, p = 2;
    for (let i = 0; i < n; i++) { acc += tr[p++]; f[i] = acc; }
    const ch = [];
    for (let c = 0; c < nch; c++) { const v = new Array(n); acc = 0; for (let i = 0; i < n; i++) { acc += tr[p++]; v[i] = acc / 10; } ch.push(v); }
    return { f, ch };
  }

  function svgPart(d, fill, box) {
    const s = document.createElementNS(NS, "svg");
    s.setAttribute("width", box[2]); s.setAttribute("height", box[3]);
    s.setAttribute("viewBox", `${box[0]} ${box[1]} ${box[2]} ${box[3]}`);
    s.style.cssText = `position:absolute;left:${box[0]}px;top:${box[1]}px;overflow:visible;pointer-events:none`;
    const p = document.createElementNS(NS, "path"); p.setAttribute("d", d); p.setAttribute("fill", fill);
    s.appendChild(p);
    return s;
  }
  function bone(cls) { const e = document.createElement("div"); e.className = "ac-b " + cls; return e; }

  // ---- obstacles (side-on, the walkway's own ochre ink): w, h in px; drawn with their foot at (0, 0), centred on x ----
  function obstacleSvg(kind, w, h) {
    const s = document.createElementNS(NS, "svg");
    const pad = 8, W = w + 2 * pad + 40, H = h + 30;
    s.setAttribute("width", W); s.setAttribute("height", H); s.setAttribute("viewBox", `${-W / 2} ${-H + 4} ${W} ${H}`);
    s.style.cssText = `position:absolute;left:${-W / 2}px;top:${-H + 4}px;overflow:visible`;
    const add = (d, f) => { const p = document.createElementNS(NS, "path"); p.setAttribute("d", d); p.setAttribute("fill", f); s.appendChild(p); };
    const r = (x, y, ww, hh) => `M${x},${y}h${ww}v${hh}h${-ww}Z`;
    const hw = w / 2;
    if (kind === "parapet") {            // an aqueduct pier stub: coping, a small arch through its foot
      add(r(-hw - 1.5, -h, w + 3, 3), STONE);
      add(`M${-hw},${-h + 3}H${hw}V0H${hw * 0.42}V${-h * 0.32}A${hw * 0.42},${hw * 0.5} 0 0 0 ${-hw * 0.42},${-h * 0.32}V0H${-hw}Z`, STONE2);
    } else if (kind === "table") {       // the baker's trestle table: a top, two A-frame legs, three loaves
      add(r(-hw, -h, w, 2), STONE);
      for (const x of [-hw + 3, hw - 3]) add(`M${x - 3},0L${x - 0.6},${-h + 2}H${x + 0.6}L${x + 3},0H${x + 1.8}L${x},${-h * 0.55}L${x - 1.8},0Z`, STONE2);
      for (const [x, ww] of [[-hw * 0.5, 7], [hw * 0.05, 8], [hw * 0.55, 6]]) add(`M${x - ww / 2},${-h}Q${x},${-h - ww * 0.62} ${x + ww / 2},${-h}Z`, STONE);
    } else if (kind === "block") {       // a long stone bench: seat slab on two stone feet
      add(r(-hw - 1, -h, w + 2, 3.2), STONE);
      add(r(-hw + 2, -h + 3.2, 6, h - 3.2), STONE2); add(r(hw - 8, -h + 3.2, 6, h - 3.2), STONE2);
    } else if (kind === "trough") {      // a stone water trough, a lip of water catching the light
      add(`M${-hw},${-h}H${hw}L${hw - 2},0H${-hw + 2}Z`, STONE2);
      add(r(-hw - 1, -h, w + 2, 1.8), STONE);
      add(r(-hw + 2.5, -h + 2.6, w - 5, 1), "rgba(255,244,214,.55)");
    } else if (kind === "bar") {         // an iron bar across the way, held by a post (the near post is off to the side)
      add(r(-1, -h - 5, 2, h + 5), STONE2);
      add(`M${-2.2},${-h}a2.2,2.2 0 1 0 4.4,0a2.2,2.2 0 1 0 -4.4,0Z`, STONE);
    } else if (kind === "cart") {        // a potter's hand cart: the bed on its wheel, the handles, three pots
      const bed = h * 0.42;
      add(r(-hw, -bed - 3, w, 3), STONE);
      add(`M${hw},${-bed - 2}L${hw + 12},${-bed + 3}`, "none");
      add(`M${hw - 1},${-bed - 2.5}L${hw + 12},${-bed + 4}L${hw + 12},${-bed + 5.4}L${hw - 1},${-bed - 0.8}Z`, STONE);
      add(`M${-hw * 0.35 - 6},${-6}a6,6 0 1 0 12,0a6,6 0 1 0 -12,0Z M${-hw * 0.35 - 3.6},${-6}a3.6,3.6 0 1 1 7.2,0a3.6,3.6 0 1 1 -7.2,0Z`, STONE2);
      for (const [x, ph, pw] of [[-hw * 0.55, h - bed - 3, 7], [-hw * 0.05, (h - bed - 3) * 0.86, 8], [hw * 0.5, (h - bed - 3) * 0.7, 6.5]])
        add(`M${x - pw * 0.3},${-bed - 3}Q${x - pw * 0.7},${-bed - 3 - ph * 0.55} ${x - pw * 0.22},${-bed - 3 - ph * 0.9}H${x + pw * 0.22}Q${x + pw * 0.7},${-bed - 3 - ph * 0.55} ${x + pw * 0.3},${-bed - 3}Z`, STONE2);
    } else if (kind === "rubble") {      // a fallen column drum and its stones
      add(`M${-hw},0V${-h * 0.62}Q${-hw},${-h} ${-hw + 4},${-h}H${hw * 0.35}Q${hw * 0.35 + 4},${-h} ${hw * 0.35 + 4},${-h * 0.62}V0Z`, STONE2);
      add(r(-hw + 3, -h, 1.2, h), STONE);
      add(`M${hw * 0.4},0Q${hw * 0.45},${-h * 0.42} ${hw * 0.7},${-h * 0.4}Q${hw},${-h * 0.3} ${hw},0Z`, STONE);
    }
    return s;
  }

  // her ground point in the host (the old runner's 62 x 56 box: its ground row and the middle of her stride)
  const HOST_X = 31, HOST_Y = 54;
  const CSS = `
  .acro { position: absolute; left: ${HOST_X - ANCHOR}px; top: ${HOST_Y - GROUND}px; width: ${SCENE_W}px; height: ${SCENE_H}px; overflow: hidden; pointer-events: none; contain: layout paint;
          -webkit-mask-image: linear-gradient(90deg, transparent, #000 20%, #000 78%, transparent); mask-image: linear-gradient(90deg, transparent, #000 20%, #000 78%, transparent); }
  .acro .ac-fig, .acro .ac-ob { position: absolute; left: ${ANCHOR}px; top: ${GROUND}px; width: 0; height: 0; }
  .acro .ac-b { position: absolute; left: 0; top: 0; width: 0; height: 0; transform-origin: 0 0; will-change: transform; }
  .acro .ac-knot, .acro .ac-sw { position: absolute; left: 0; top: 0; width: 0; height: 0; }
  .acro .ac-sw { transform-origin: 0 0; will-change: transform; }
  .acro .ac-ob { will-change: transform; }
  .acro .ac-stones { position: absolute; left: 0; top: ${GROUND - 1}px; height: 2px; will-change: transform;
                     background: linear-gradient(90deg, rgba(80,48,14,.32) 0 66%, transparent 66% 100%) 0 0 / 24px 2px repeat-x; }
  .acro .ac-shadow { position: absolute; left: ${ANCHOR - 13}px; top: ${GROUND - 2}px; width: 26px; height: 4px; border-radius: 50%;
                     background: radial-gradient(closest-side, rgba(60,34,14,1), rgba(60,34,14,0)); transform-origin: 13px 2px; will-change: transform, opacity; }
  .acro .ac-dust { position: absolute; left: ${ANCHOR - 5}px; top: ${GROUND - 5}px; width: 10px; height: 6px; border-radius: 50%;
                   background: radial-gradient(closest-side, rgba(120,82,48,.7), rgba(120,82,48,0)); opacity: 0; will-change: transform, opacity; }
  .acro-on .track, .acro-on .vault, .acro-on > b, .acro-on > .dust { display: none; }`;
  function style() {
    if (document.getElementById("acro-css")) return;
    const st = document.createElement("style"); st.id = "acro-css"; st.textContent = CSS; document.head.appendChild(st);
  }

  // ---- the scene ----
  function build(host, opts) {
    if (!DATA || !host || host.querySelector(".acro")) return null;
    style();
    const N = DATA.frames, dur = N / DATA.fps * 1000, T = DATA.tracks, L = DATA.len;
    const s = DATA.ppm;
    const scene = document.createElement("div"); scene.className = "acro"; scene.setAttribute("aria-hidden", "true");
    const stones = document.createElement("i"); stones.className = "ac-stones"; scene.appendChild(stones);
    const obs = DATA.obstacles.map((o) => { const e = document.createElement("div"); e.className = "ac-ob"; e.appendChild(obstacleSvg(o.kind, o.w, o.h)); scene.appendChild(e); return e; });
    const shadow = document.createElement("i"); shadow.className = "ac-shadow"; scene.appendChild(shadow);
    const fig = document.createElement("div"); fig.className = "ac-fig"; scene.appendChild(fig);
    const dust = DATA.dust.map(() => { const e = document.createElement("i"); e.className = "ac-dust"; scene.appendChild(e); return e; });

    const el = {};
    // her parts are her own drawing (ArtDirection/acrobat: ChatGPT redrew the approved ready-crouch Ishia side-on, every
    // limb clear; tools/art/acrobat_parts.py cut it at the joints and traced it): one ink, the far arm and leg a shade lighter
    const outline = (pts) => "M" + pts.map(([x, y]) => `${x},${y}`).join("L") + "Z";
    const bbox = (pts) => { let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; for (const [x, y] of pts) { x0 = Math.min(x0, x); y0 = Math.min(y0, y); x1 = Math.max(x1, x); y1 = Math.max(y1, y); } return [Math.floor(x0) - 1, Math.floor(y0) - 1, Math.ceil(x1 - x0) + 3, Math.ceil(y1 - y0) + 3]; };
    const drawn = (name, fill) => { const pts = DATA.parts[name]; return svgPart(outline(pts), fill, bbox(pts)); };
    for (const [b] of DATA.bones) el[b] = bone("ac-" + b);
    const fillOf = (b) => (/F$/.test(b) ? FAR : INK);
    // the cloth: each a chain of links hung where she wears it; a ribbon's turn is a width wave on each link's drawing
    const chainEls = {}, chainW = {};
    function chain(name, fill) {
      const c = DATA.chains[name], links = [], ws = [];
      let parent = null, first = null;
      for (let i = 0; i < c.links; i++) {
        const e = bone("ac-chain"), w0 = c.w[i] / 2, w1 = Math.max(0.2, c.w[i + 1] / 2), ll = c.len;
        const sw = document.createElement("div"); sw.className = "ac-sw";
        sw.appendChild(svgPart(`M0,${-w0}L${ll},${-w1}A${w1},${w1} 0 0 1 ${ll},${w1}L0,${w0}A${w0},${w0} 0 0 1 0,${-w0}Z`, fill, [-Math.ceil(w0) - 1, -Math.ceil(w0) - 1, Math.ceil(ll + w0 * 2) + 3, Math.ceil(w0 * 2) + 3]));
        e.appendChild(sw); ws.push(sw);
        if (i === 0) { e.style.left = c.at[0] + "px"; e.style.top = c.at[1] + "px"; first = e; }
        else { e.style.left = ll + "px"; parent.appendChild(e); }
        links.push(e); parent = e;
      }
      chainEls[name] = links; chainW[name] = ws;
      return first;
    }
    // draw order: far leg, the sash tails, the torso (far arm, scarf tail, chest, head with its ponytail, the scarf's wrap,
    // near arm), the pelvis, the near leg
    fig.appendChild(el.pelvis);
    el.pelvis.append(el.thighF, chain("sashB", INK), chain("sashA", INK), el.chest);
    el.chest.append(el.armF, chain("scarf", SCARF), drawn("chest", INK), el.head);
    el.head.append(chain("pony", INK), drawn("head", INK));
    el.chest.append(drawn("wrap", SCARF), el.armN);
    el.pelvis.append(drawn("pelvis", INK), el.thighN);
    const ofPart = { thigh: "thigh", shin: "shin", foot: "foot", arm: "arm", fore: "fore", hand: "hand" };
    for (const side of ["F", "N"]) {
      el["thigh" + side].append(el["shin" + side]); el["shin" + side].append(el["foot" + side]);
      el["arm" + side].append(el["fore" + side]); el["fore" + side].append(el["hand" + side]);
      for (const b in ofPart) el[b + side].insertBefore(drawn(ofPart[b], fillOf(b + side)), el[b + side].firstChild);
    }

    // ---- the animations: one start time for all ----
    const anims = [];
    const t0 = document.timeline.currentTime - (opts && opts.offset != null ? opts.offset : Math.random()) * dur;
    const go = (node, frames) => { const a = node.animate(frames, { duration: dur, iterations: Infinity, easing: "linear" }); a.startTime = t0; anims.push(a); return a; };
    for (const name in T) {
      if (name === "cam") continue;
      const { f, ch } = decode(T[name]);
      const cm = /^([a-zA-Z]+?)(\d+)$/.exec(name);
      const node = el[name] || (cm && chainEls[cm[1]] ? chainEls[cm[1]][+cm[2]] : null);
      if (!node) continue;
      const kf = [];
      const tf = (i) => ch.length === 3 ? `translate(${ch[0][i]}px,${ch[1][i]}px) rotate(${ch[2][i]}deg)` : `rotate(${ch[0][i]}deg)`;
      // a chain keyed faster than the body (the ponytail: 60 Hz, so a quick lock never jumps between keys) counts its own frames
      const NK = N * ((cm && DATA.chains[cm[1]] && DATA.chains[cm[1]].rate) || 1);
      for (let i = 0; i < f.length; i++) kf.push({ offset: f[i] / NK, transform: tf(i) });
      // close the loop on frame 0's pose, its angle on the same turn as the last frame (a flip ends a whole turn on)
      const a = ch.length === 3 ? ch[2] : ch[0], last = a.length - 1;
      const endA = a[0] + Math.round((a[last] - a[0]) / 360) * 360;
      kf.push({ offset: 1, transform: ch.length === 3 ? `translate(${ch[0][0]}px,${ch[1][0]}px) rotate(${endA}deg)` : `rotate(${endA}deg)` });
      go(node, kf);
      if (ch.length === 2 && cm && chainW[cm[1]]) {
        const w = ch[1], wk = f.map((fr, i) => ({ offset: fr / NK, transform: `scale(1,${(w[i] / 100).toFixed(3)})` }));
        wk.push({ offset: 1, transform: `scale(1,${(w[0] / 100).toFixed(3)})` });
        go(chainW[cm[1]][+cm[2]], wk);
      }
    }
    // the camera: the stones slide at her real speed; the obstacles ride on them, parked out of sight between their turns
    const cam = decode(T.cam), cf = cam.f, cv = cam.ch[0], travel = DATA.travel;
    const stoneKf = cf.map((fr, i) => ({ offset: fr / N, transform: `translate3d(${(-cv[i]).toFixed(1)}px,0,0)` }));
    stoneKf.push({ offset: 1, transform: `translate3d(${(-(cv[0] + travel)).toFixed(1)}px,0,0)` });
    stones.style.width = Math.ceil(travel + SCENE_W + 400) + "px";
    stones.style.backgroundSize = `${DATA.dash}px 2px`;
    go(stones, stoneKf);
    const camAt = (fr) => { let i = 0; while (i < cf.length - 1 && cf[i + 1] < fr) i++; const a = cf[i], b = cf[Math.min(i + 1, cf.length - 1)]; return b === a ? cv[i] : cv[i] + (cv[i + 1] - cv[i]) * (fr - a) / (b - a); };
    const LEFT = -ANCHOR - 40, RIGHT = SCENE_W - ANCHOR + 40, PARK = SCENE_W + 60;
    DATA.obstacles.forEach((o, k) => {
      const pos = (c) => { for (const m of [0, 1, -1]) { const x = o.x + m * travel - c; if (x > LEFT - o.w && x < RIGHT + o.w) return x; } return null; };
      const kf = []; let prev;
      const frames = cf.concat([N]);
      frames.forEach((fr, i) => {
        const c = i < cf.length ? cv[i] : cv[0] + travel;
        const x = pos(c);
        const v = x == null ? PARK : x;
        if (prev !== undefined && (prev == null) !== (x == null)) {
          // entering or leaving the view: hold the old place up to this key, then jump (always out of sight)
          kf.push({ offset: fr / N, transform: `translate3d(${(prev == null ? PARK : (o.x - c + Math.round((prev + c - o.x) / travel) * travel)).toFixed(1)}px,0,0)` });
        }
        kf.push({ offset: fr / N, transform: `translate3d(${v.toFixed(1)}px,0,0)` });
        prev = x;
      });
      go(obs[k], kf);
    });
    // her shadow on the stones: under her hips, smaller and fainter the higher she is
    { const { f, ch } = decode(T.pelvis), kf = [];
      for (let i = 0; i < f.length; i++) {
        const hgt = Math.max(0, -ch[1][i] / s - 0.35), k = 1 / (1 + hgt * 0.9);
        kf.push({ offset: f[i] / N, transform: `translate3d(${ch[0][i]}px,0,0) scale(${(0.55 + 0.45 * k).toFixed(3)},1)`, opacity: (0.16 + 0.2 * k).toFixed(3) });
      }
      kf.push(Object.assign({}, kf[0], { offset: 1 })); go(shadow, kf); }
    // dust where she lands: a soft puff that stays on the stones (rides back with them) and fades
    DATA.dust.forEach((d, k) => {
      const life = 0.55 * DATA.fps, t1 = d.t / N, t2 = Math.min(N, d.t + life) / N, c0 = camAt(d.t), c1 = camAt(Math.min(N - 1, d.t + life));
      const x0 = d.x - c0, x1 = d.x - c1;
      const kf = [{ offset: 0, opacity: 0, transform: `translate3d(${x0}px,0,0) scale(.3)` }, { offset: Math.max(0, t1 - 0.0005), opacity: 0, transform: `translate3d(${x0}px,0,0) scale(.3)` },
                  { offset: t1, opacity: 0.55, transform: `translate3d(${x0}px,0,0) scale(.45)` }, { offset: t2, opacity: 0, transform: `translate3d(${x1 - 6}px,-3px,0) scale(1.5)` }];
      if (t2 < 1) kf.push({ offset: 1, opacity: 0, transform: `translate3d(${x1 - 6}px,-3px,0) scale(1.5)` });
      go(dust[k], kf);
    });
    host.classList.add("acro-on");
    host.appendChild(scene);
    return { scene, anims, stop() { anims.forEach((a) => a.cancel()); scene.remove(); host.classList.remove("acro-on"); } };
  }

  window.OchreAcrobat = {
    ready: () => !!DATA,
    load(url) { return DATA ? Promise.resolve(DATA) : fetch(url).then((r) => r.json()).then((d) => (DATA = d)); },
    build,
  };
})();
