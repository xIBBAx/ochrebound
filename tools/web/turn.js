  // The camera behind the title page can turn (MenuCameraRig.cs, PresshouseUIChoreographer.cs). Move to a line of the menu
  // and the head turns to what that line is about, while the menu stays where it is; press it and its page opens there, and
  // the menu's paper lifts off. After every draw the game answers with where the picture stands, and what lies in the world
  // follows that answer and nothing else, so the ledger and the film can never drift from it. Until the world has arrived
  // (or where it cannot), every function says no and the menu's pages open the way they always have.
  const turn = window.ochreTurn = (() => {
    const chapters = $("chapters"), sheet = $("ledger").querySelector(".sheet"), wall = $("film-frame");
    const LEDGER = 9, WALL = 17;                                        // where their corners start in the game's answer
    const BOOK_SHAPE = .80 / .54, WALL_SHAPE = 3.90 / 2.45;             // width over height, as they stand in the world
    const VIEW = { wander:0, chapter:1, opts:2, sound:3, opening:4 };   // where each line of the menu looks
    const DWELL = 110;                                                  // a pointer that only crosses a line turns nobody's head (ms)
    const share = [1, 0, 0, 0, 0], corners = { book:new Float64Array(8), wall:new Float64Array(8) };
    // opened: the view whose page is open, 0 while the menu itself is up. The game hears two more things with the view (OchreSync.jslib):
    // waiting: the paper still covers everything and waits for the world; covered: the film is up off the wall and hides the whole picture
    const me = { wanted:-1, ready:false, turned:false, opened:0, waiting:false, covered:false, frame, world, here, look, to, back, home, key, prepare, options, projector, putAway, overWorld };
    let landing = null, bounds = null, jambInk = 1, from = null, carried = null, last = 0, wish = 0, dwell = 0, arrive = null, plain = false;
    let sheetA = 0, sheetK = 0, shown = 0, clock = 0, gone = false;     // how far the menu's paper has lifted off, 0..1
    const soft = t => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);

    // ---- asking ----
    function prepare() {
      const net = navigator.connection;
      if (me.wanted >= 0 || activeTier() < 1 || deviceInfo.isMobile || (net && net.saveData)) return;
      me.wanted = 0;
    }
    function world(state) {
      me.ready = state === 1;
      if (state < 0) me.wanted = -1;
      if (me.ready) mark("turn-ready");
      if (state && arrive) { arrive(); arrive = null; }
      face();                                                           // a line chosen meanwhile
    }
    // Settled once the world is here, or it is not coming, or the wait has been long enough.
    function here(ms) {
      if (me.ready || me.wanted < 0) return Promise.resolve();
      me.waiting = true;
      return new Promise(done => { arrive = done; setTimeout(done, ms); }).then(() => { me.waiting = false; });
    }
    // What the title's own camera is told (TitleIntent): 5 a page is open and the paper is off, 6 the head turns behind the paper, 0 it is home
    function intend() { pane.intent = me.wanted <= 0 && !me.turned ? 0 : me.opened ? 5 : 6; }
    function aim(view) { me.wanted = view; me.covered = false; intend(); touchTitle(); }
    // The menu's light is on this line (choose): the head turns to what it is about. The four links look nowhere of their own.
    function look(line) {
      const view = line ? VIEW[line.id] : undefined;
      if (view === undefined || view === wish) return;
      wish = view; clearTimeout(dwell); dwell = setTimeout(face, DWELL);
    }
    function face() { if (me.ready && pane.active && !busy && !me.opened && page === "title" && me.wanted !== wish) aim(wish); }
    // Open a page at its view. `then` runs once, when the picture is more that view than any other.
    function to(view, then) {
      if (!me.ready || !pane.active) return false;
      clearTimeout(dwell); wish = me.opened = view; landing = then || null; gone = false;
      aim(view); leaveMenu();
      return true;
    }
    function leaveMenu() {
      const a = document.activeElement;
      if (a && a.closest && a.closest("#menu, #foot-l")) from = a;
      words.inert = foot.inert = true;
      clearLockedNote(); notes.title.textContent = "";
    }
    // The page that was open is put away: the menu is back over the view it was opened from. It answers keys from this moment.
    function back(quiet) {
      if (!me.opened && !plain) return;
      showChapters(false); landing = null; me.opened = 0; me.covered = false; intend(); touchTitle();
      if (plain) { plain = false; drift(words, true); drift(foot, true); }
      if (quiet) return;
      words.inert = foot.inert = false;
      const line = from && document.contains(from) ? from : $("wander");
      choose("title", Math.max(0, lists.title().indexOf(line)), false);
      try { line.focus({ preventScroll:true }); } catch (e) { line.focus(); }
    }
    // Back to the street, from wherever the camera is. `leaving`: straight on into it, so the paper that has lifted stays off.
    function home(leaving) {
      gone = !!leaving && sheetK > .5;
      if (me.opened || plain) back(leaving);
      clearTimeout(dwell); wish = 0;
      if (me.wanted > 0) aim(0);
    }

    // ---- the answer ----
    function measure() {
      bounds = cv.getBoundingClientRect();
      if (carried) carried.box = boxOf(carried.el);
    }
    window.addEventListener("resize", () => { if (me.turned) measure(); });
    function frame(heap, at) {
      for (let i = 0; i < 5; i++) share[i] = heap[at + i];
      const now = performance.now(), dt = Math.min(.05, (now - clock) / 1000); clock = now;
      if (share[0] >= 1 && !me.opened) { if (me.turned) rest(); return; }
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
      if (!title.hidden) shade(dt);
      if (landing && share[me.wanted] >= .55 && (pane.calm || sheetK > .4)) { const then = landing; landing = null; then(); }
      if (carried) carry(heap[at + (carried.wall ? WALL : LEDGER)] > -8);
    }
    // The menu is printed on a sheet of paper in front of the world. It stays there while the head turns behind it, and lifts
    // off for a page: first the type, then the paper. Two equal lags, so a change of mind never jerks it.
    function shade(dt) {
      const goal = me.opened || gone ? 1 : 0, e = pane.calm ? 0 : Math.exp(-16 * dt), d = sheetA - goal;
      sheetK = goal + e * (sheetK - goal + 16 * dt * d); sheetA = goal + e * d;
      if (Math.abs(sheetK - goal) < .002 && Math.abs(sheetA - goal) < .002) sheetK = sheetA = goal;
      if (sheetK === 0) { if (shown > 0) { shown = 0; inkBack(); } return; }                // an entry into the street may fade the page meanwhile (title.js)
      shown = sheetK;
      const type = 1 - soft(sheetK / .62), paperInk = 1 - soft((sheetK - .12) / .88);
      words.style.visibility = foot.style.visibility = type > 0 ? "" : "hidden";
      words.style.opacity = type;
      foot.style.opacity = type * pane.muted;
      paper.style.opacity = paperInk * pane.paper;
      edge.style.opacity = paperInk;
      jamb.style.opacity = paperInk * jambInk * (pane.calm ? pane.paper : 1);
    }
    function inkBack() {
      for (const el of [words, foot]) el.style.visibility = el.style.opacity = "";
      foot.style.opacity = pane.muted < 1 ? pane.muted : "";
      paper.style.opacity = pane.paper < 1 ? pane.paper : "";
      edge.style.opacity = jamb.style.opacity = "";
    }
    function rest() {
      me.turned = gone = false; sheetA = sheetK = shown = 0; if (pane.intent > 4) pane.intent = 0;
      title.classList.remove("turned");
      if (carried) letGo();
      inkBack();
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
        me.covered = c.wall;
        return;
      }
      me.covered = false;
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
      c.el.style.opacity = c.leaving ? soft(c.k / .4) : c.wall ? Math.max(soft((share[4] - .3) / .35), soft(c.k * 4)) : soft(c.k / .16);
      veil(c, soft(c.k));
    }
    const veil = (c, k) => c.el.parentElement.style.setProperty("--risen", k);
    function letGo() {
      const c = carried; carried = null; me.covered = false;
      const s = c.el.style, layer = c.el.parentElement;
      s.transform = s.transformOrigin = s.willChange = s.opacity = "";
      layer.classList.remove("world"); layer.style.removeProperty("--risen");
      if (c.done) c.done();
    }
    // Its place in the world is where it goes back to, and the menu comes back over it.
    function putAway(done) {
      if (!carried) return false;
      carried.leaving = true; carried.to = 0; carried.done = done;
      back(true);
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
    $("chapters-back").addEventListener("click", () => back());
    $("chapters-wander").addEventListener("click", () => {
      if (busy) return;
      from = $("wander"); choose("title", 0, false); strike("wander");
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

    // ---- keys and the pointer while the camera is turned ----
    function key(k, shift) {
      if (busy) return null;
      if (!me.opened && !plain) {                                       // the menu is up: its keys are its own, and Escape looks back at the street
        if (k !== "Escape" || me.wanted <= 0) return null;
        const line = $("wander"); choose("title", 0, false); home();
        try { line.focus({ preventScroll:true }); } catch (e) { line.focus(); }
        return true;
      }
      if (k === "Escape" || k === "Backspace") { back(); return true; }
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
    title.addEventListener("pointerdown", e => { pressed = (me.opened > 0 || plain) && !landing && !e.target.closest("#chapters, #menu, #foot-l"); });
    title.addEventListener("pointerup", e => {
      const out = pressed && (me.opened > 0 || plain) && !e.target.closest("#chapters, #menu, #foot-l"); pressed = false;
      if (out && !busy && page === "title") back();
    });
    title.addEventListener("pointermove", e => {
      if (!me.turned || e.pointerType === "touch") return;
      pane.lookX = Math.max(-1, Math.min(1, 2 * e.clientX / innerWidth - 1)); pane.lookY = Math.max(-1, Math.min(1, 1 - 2 * e.clientY / innerHeight));
    }, { passive:true });
    title.addEventListener("pointerleave", () => { pane.lookX = pane.lookY = 0; });
    // Where the world cannot come (a small machine, a line that saves data) the card lies on the paper and stays until it is put away.
    me.story = () => {
      if (to(1, () => showChapters(true))) return true;
      if (deviceInfo.isMobile || busy) return false;
      plain = true; leaveMenu(); drift(words, false); drift(foot, false); showChapters(true);
      return true;
    };
    return me;
  })();
