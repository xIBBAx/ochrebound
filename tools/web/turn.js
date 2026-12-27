  // The camera behind the title page can turn (MenuCameraRig.cs, PresshouseUIChoreographer.cs). The page asks for a view;
  // after every draw the game answers with where the picture stands, and everything here follows that answer and nothing
  // else, so the type, the ledger and the film can never drift from the painted world they lie on. Until the world has
  // arrived (or where it cannot), every function says no and the menu's pages open the way they always have.
  const turn = window.ochreTurn = (() => {
    const chapters = $("chapters"), sheet = $("ledger").querySelector(".sheet"), wall = $("film-frame");
    const LEDGER = 9, WALL = 17;                                        // where their corners start in the game's answer
    const BOOK_SHAPE = .80 / .54, WALL_SHAPE = 3.90 / 2.45;             // width over height, as they stand in the world
    const look = [1, 0, 0, 0, 0], corners = { book:new Float64Array(8), wall:new Float64Array(8) };
    const me = { wanted:-1, ready:false, turned:false, frame, world, to, home, key, prepare, options, projector, putAway, overWorld };
    let landing = null, bounds = null, jambInk = 1, from = null, carried = null, last = 0;
    const soft = t => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);

    // ---- asking ----
    function prepare() {
      const net = navigator.connection;
      if (me.wanted >= 0 || activeTier() < 1 || deviceInfo.isMobile || (net &&
          (net.saveData || ["slow-2g", "2g", "3g"].includes(net.effectiveType)))) return;
      setTimeout(() => { if (me.wanted < 0) me.wanted = 0; }, 900);     // the title's first second belongs to the title
    }
    function world(state) {
      me.ready = state === 1;
      if (state < 0) me.wanted = -1;
      if (me.ready) mark("turn-ready");
    }
    // Turn to a view. `then` runs once, when the picture is more that view than any other.
    function to(view, then) {
      if (!me.ready || !pane.active) return false;
      me.wanted = view; landing = then || null; pane.intent = view ? 5 : 0;
      touchTitle();
      if (view) {
        const a = document.activeElement;
        if (a && a.closest && a.closest("#menu, #foot-l")) from = a;
        words.inert = foot.inert = true;
        clearLockedNote(); notes.title.textContent = "";
      }
      return true;
    }
    // Back to the title from wherever the camera is, at rest or half way. The type answers keys from this moment.
    function home(quiet) {
      if (me.wanted <= 0 && !me.turned) return;
      showChapters(false);
      to(0);
      if (quiet) return;
      words.inert = foot.inert = false;
      const back = from && document.contains(from) ? from : $("wander");
      choose("title", Math.max(0, lists.title().indexOf(back)), false);
      try { back.focus({ preventScroll:true }); } catch (e) { back.focus(); }
    }

    // ---- the answer ----
    function measure() {
      bounds = cv.getBoundingClientRect();
      for (const el of [words, foot])
        el.style.transformOrigin = (innerWidth / 2 - el.offsetLeft) + "px " + (innerHeight / 2 - el.offsetTop) + "px";
      if (carried) carried.box = boxOf(carried.el);
    }
    window.addEventListener("resize", () => { if (me.turned) measure(); });
    function frame(heap, at) {
      for (let i = 0; i < 5; i++) look[i] = heap[at + i];
      const away = 1 - look[0];
      if (away <= 0) { if (me.turned) rest(); return; }
      if (!me.turned) {
        me.turned = true;
        jambInk = Number(getComputedStyle(jamb).opacity) || 1;
        title.classList.add("turned");
        measure();
      }
      for (let i = 0; i < 8; i += 2) {
        corners.book[i] = bounds.left + heap[at + LEDGER + i] * bounds.width; corners.book[i + 1] = bounds.top + heap[at + LEDGER + i + 1] * bounds.height;
        corners.wall[i] = bounds.left + heap[at + WALL + i] * bounds.width; corners.wall[i + 1] = bounds.top + heap[at + WALL + i + 1] * bounds.height;
      }
      if (!title.hidden) shade(away, heap[at + 5], heap[at + 6], heap[at + 7], heap[at + 8]);
      if (landing && look[me.wanted] >= .55) { const then = landing; landing = null; then(); }
      if (carried) carry(heap[at + (carried.wall ? WALL : LEDGER)] > -8);
    }
    // The type is printed on the air in front of the street: it swings off with the view, seen from the same eye. The
    // paper behind it only thins out, for it has no far edge to show.
    function shade(away, offset, yaw, pitch, lens) {
      const type = 1 - soft(away / .24), paperInk = 1 - soft(away / .32);
      if (!pane.calm && type > 0) {
        const eye = innerHeight / (2 * Math.tan(lens * Math.PI / 360));
        const slip = -(offset + .158) * innerWidth * soft(away / .06);
        const swing = "translate3d(" + slip.toFixed(2) + "px,0,0) perspective(" + eye.toFixed(1) + "px) translateZ(" + eye.toFixed(1) +
          "px) rotateX(" + (-pitch).toFixed(3) + "deg) rotateY(" + yaw.toFixed(3) + "deg) translateZ(" + (-eye).toFixed(1) + "px)";
        words.style.transform = foot.style.transform = swing;
      }
      words.style.visibility = foot.style.visibility = type > 0 ? "" : "hidden";
      words.style.opacity = type;
      foot.style.opacity = type * pane.muted;
      paper.style.opacity = paperInk * pane.paper;
      edge.style.opacity = paperInk;
      jamb.style.opacity = paperInk * jambInk * (pane.calm ? pane.paper : 1);
    }
    function rest() {
      me.turned = false;
      title.classList.remove("turned");
      if (carried) letGo();
      for (const el of [words, foot]) el.style.transform = el.style.transformOrigin = el.style.visibility = el.style.opacity = "";
      foot.style.opacity = pane.muted < 1 ? pane.muted : "";
      paper.style.opacity = pane.paper < 1 ? pane.paper : "";
      edge.style.opacity = jamb.style.opacity = "";
    }

    // ---- a page that lies in the world ----
    // The sheet is laid on the painted book in its own proportions, as large as the page will hold it, and then carried up
    // to where it can be read. Nothing is stretched to fit: only the lens and the distance change.
    function boxOf(el) {
      const was = el.style.transform; el.style.transform = "none";
      const r = el.getBoundingClientRect(); el.style.transform = was;
      return { x:r.left, y:r.top, w:r.width, h:r.height };
    }
    // Unit square to four corners (Heckbert's square to quad).
    function lay(q, m) {
      const dx1 = q[2] - q[4], dx2 = q[6] - q[4], sx = q[0] - q[2] + q[4] - q[6];
      const dy1 = q[3] - q[5], dy2 = q[7] - q[5], sy = q[1] - q[3] + q[5] - q[7];
      const n = dx1 * dy2 - dx2 * dy1, g = (sx * dy2 - dx2 * sy) / n, h = (dx1 * sy - sx * dy1) / n;
      m[0] = q[2] - q[0] + g * q[2]; m[1] = q[6] - q[0] + h * q[6]; m[2] = q[0];
      m[3] = q[3] - q[1] + g * q[3]; m[4] = q[7] - q[1] + h * q[7]; m[5] = q[1]; m[6] = g; m[7] = h;
      return m;
    }
    const onto = new Float64Array(8), set = new Float64Array(8);
    function lift(el, wallward, shape, done) {
      if (carried) letGo();                                             // a page still on its way down is down now
      if (!bounds) measure();
      carried = { el, wall:wallward, shape, box:null, k:0, a:0, b:0, to:wallward ? 0 : 1, leaving:false, done };
      carried.box = boxOf(el);
      el.style.transformOrigin = "0 0"; el.style.willChange = "transform,opacity"; el.style.opacity = 0;
      last = performance.now();
    }
    function carry(seen) {
      const c = carried, now = performance.now(), dt = Math.min(.05, (now - last) / 1000); last = now;
      // three equal lags: it leaves the page from rest and a change of mind never jerks it
      const x = 15 * dt, e = Math.exp(-x), d1 = c.a - c.to, d2 = c.b - c.to, d3 = c.k - c.to;
      c.a = c.to + e * d1; c.b = c.to + e * (d2 + x * d1); c.k = c.to + e * (d3 + x * d2 + x * x / 2 * d1);
      if (c.leaving && (c.k < .004 || !seen)) return letGo();
      if (c.to === 1 && c.k > .9996) {
        if (c.el.style.transform) { c.el.style.transform = c.el.style.willChange = ""; c.el.style.opacity = 1; veil(c, 1); }
        return;
      }
      if (!seen && c.k < .5) { c.el.style.opacity = 0; return; }
      const q = c.wall ? corners.wall : corners.book, b = c.box, shape = b.w / b.h, m = lay(q, onto);
      const u = shape < c.shape ? (1 - shape / c.shape) / 2 : 0, v = shape > c.shape ? (1 - c.shape / shape) / 2 : 0;
      for (let i = 0; i < 4; i++) {
        const right = i === 1 || i === 2, low = i > 1, s = right ? 1 - u : u, t = low ? 1 - v : v, z = m[6] * s + m[7] * t + 1;
        const px = (m[0] * s + m[1] * t + m[2]) / z, py = (m[3] * s + m[4] * t + m[5]) / z;
        set[2 * i] = px + (b.x + (right ? b.w : 0) - px) * c.k - b.x; set[2 * i + 1] = py + (b.y + (low ? b.h : 0) - py) * c.k - b.y;
      }
      const r = lay(set, onto), w = b.w, h = b.h;
      c.el.style.transform = "matrix3d(" + r[0] / w + "," + r[3] / w + ",0," + r[6] / w + "," + r[1] / h + "," + r[4] / h + ",0," + r[7] / h +
        ",0,0,1,0," + r[2] + "," + r[5] + ",0,1)";
      c.el.style.opacity = c.leaving ? soft(c.k / .4) : c.wall ? Math.max(soft((look[4] - .3) / .35), soft(c.k * 4)) : soft(c.k / .16);
      veil(c, soft(c.k));
    }
    const veil = (c, k) => c.el.parentElement.style.setProperty("--risen", k);
    function letGo() {
      const c = carried; carried = null;
      const s = c.el.style, layer = c.el.parentElement;
      s.transform = s.transformOrigin = s.willChange = s.opacity = "";
      layer.classList.remove("world"); layer.style.removeProperty("--risen");
      if (c.done) c.done();
    }
    // Its place in the world is where it goes back to, and the camera leaves with it.
    function putAway(done) {
      if (!carried) return false;
      carried.leaving = true; carried.to = 0; carried.done = done;
      to(0);
      if (!me.turned) letGo();                                          // closed before the first turned frame: nothing to wait for
      return true;
    }

    // ---- the views ----
    function options() {
      return to(2, () => {
        $("ledger").classList.add("world");
        openLedger();
        pane.intent = 5;
        if (pane.calm) $("ledger").classList.remove("world"); else lift(sheet, false, BOOK_SHAPE);
      });
    }
    // The film is threaded as the head turns: it lights the wall first, and is brought up once the wall is in view.
    function projector(begin) {
      if (!me.ready || !pane.active) return false;
      if (pane.calm) return to(4, begin);
      if (!to(4, () => { if (carried) carried.to = 1; begin(); })) return false;
      $("film").classList.add("world"); $("film").hidden = false;
      lift(wall, true, WALL_SHAPE);
      return true;
    }
    function showChapters(on) {
      if (on === !chapters.hidden && !chapters.classList.contains("gone")) return;
      if (on) {
        chapters.hidden = false; chapters.inert = false;
        requestAnimationFrame(() => requestAnimationFrame(() => chapters.classList.remove("gone")));
        try { $("chapters-wander").focus({ preventScroll:true }); } catch (e) { $("chapters-wander").focus(); }
      } else if (!chapters.hidden) {
        chapters.inert = true; chapters.classList.add("gone");
        setTimeout(() => { if (chapters.classList.contains("gone")) chapters.hidden = true; }, 240);
      }
    }
    $("chapters-back").addEventListener("click", () => home());
    $("chapters-wander").addEventListener("click", () => {
      if (busy) return;
      from = $("wander"); strike("wander");
      home(true);
      countWanderChoice();
      enterStreet("wander");
    });
    // The Sound Folio is the game's own page. It comes in over the turned sky, so nothing has to cover the change.
    async function overWorld() {
      const entered = pane.entry;
      sendMode("soundtrack");
      if (fill > 1) cv.animate([{ transform:"scale(" + fill + ")" }, { transform:"scale(1)" }], { duration:pane.calm ? 1 : 380, easing:"cubic-bezier(.33,0,.42,1)" });
      $("game").classList.remove("framed");
      await new Promise(resolve => setTimeout(resolve, 420));
      return leaving && pane.entry === entered;                         // Escape may have brought the title back meanwhile
    }

    // ---- keys and the pointer while the camera is turned and no page is open ----
    function key(k, shift) {
      if (me.wanted <= 0 || busy) return null;
      if (k === "Escape" || k === "Backspace") { home(); return true; }
      if (chapters.hidden || chapters.inert) return true;
      const pair = [$("chapters-wander"), $("chapters-back")], i = pair.indexOf(document.activeElement);
      if (k === "Tab" || /^Arrow|^[wasdWASD]$/.test(k)) { pair[i === 0 ? 1 : 0].focus({ preventScroll:true }); return true; }
      if (k === "Enter" || k === " ") {
        if (padUsed || i < 0) { (i < 0 ? pair[0] : pair[i]).click(); return true; }
        return false;                                                   // the button's own press
      }
      return true;
    }
    let pressed = false;
    // A press while the head still turns is the second half of a double click, not a wish to go back (Escape is).
    title.addEventListener("pointerdown", e => { pressed = me.wanted > 0 && !landing && !e.target.closest("#chapters, #menu, #foot-l"); });
    title.addEventListener("pointerup", e => {
      const out = pressed && me.wanted > 0 && !e.target.closest("#chapters, #menu, #foot-l"); pressed = false;
      if (out && !busy && page === "title") home();
    });
    title.addEventListener("pointermove", e => {
      if (!me.turned || e.pointerType === "touch") return;
      pane.lookX = Math.max(-1, Math.min(1, 2 * e.clientX / innerWidth - 1)); pane.lookY = Math.max(-1, Math.min(1, 1 - 2 * e.clientY / innerHeight));
    }, { passive:true });
    title.addEventListener("pointerleave", () => { pane.lookX = pane.lookY = 0; });
    me.story = () => to(1, () => showChapters(true));
    return me;
  })();
