/* The Ochrebound Field Guide's three small touches, all optional and all kept in the reader's own browser:
   1. The hour key: H moves the guide between afternoon (light) and night (dark), as H moves the hour in the game.
   2. The Field Ledger: every page read leaves a small ochre thumbprint beside its name in the sidebar.
   3. The guide's own music: a quiet ambient cue that fades in on the reader's first click or key and plays on while they
      read and scroll. One press of its button turns it off, and the choice is remembered.
   Nothing here animates, nothing is sent anywhere, and every storage access survives a browser that refuses it. */
(function () {
  "use strict";
  if (window.__ochreGuide) return;
  window.__ochreGuide = true;

  var WALKED_KEY = "ochre.guide.walked";

  function readStore(key) {
    try {
      return window.localStorage.getItem(key);
    } catch (e) {
      console.info("Ochrebound guide: browser storage is unavailable, so walked pages are not remembered: " + e);
      return null;
    }
  }
  function writeStore(key, value) {
    try {
      window.localStorage.setItem(key, value);
    } catch (e) {
      console.info("Ochrebound guide: browser storage refused the walked pages: " + e);
    }
  }
  function typingInto(target) {
    if (!target || !target.tagName) return false;
    return target.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(target.tagName);
  }

  /* ---------- 1. The hour key ---------- */
  document.addEventListener("keydown", function (e) {
    if (e.key !== "h" && e.key !== "H") return;
    if (e.ctrlKey || e.metaKey || e.altKey || e.repeat || typingInto(e.target)) return;
    if (document.querySelector('[role="dialog"]')) return; // the search is open
    var dark = document.documentElement.classList.contains("dark");
    var next = document.querySelector('[data-theme-preference-value="' + (dark ? "light" : "dark") + '"]');
    if (next) {
      var root = document.documentElement;
      root.classList.add("ob-hour");
      next.click();
      window.setTimeout(function () {
        root.classList.remove("ob-hour");
      }, 600);
      e.preventDefault();
    }
  });

  /* ---------- 2. The Field Ledger ---------- */
  function norm(path) {
    var p = String(path || "/").split("#")[0].split("?")[0].replace(/\/+$/, "");
    return p === "" ? "/" : p;
  }
  function walkedSet() {
    var raw = readStore(WALKED_KEY);
    if (!raw) return new Set();
    try {
      var list = JSON.parse(raw);
      return new Set(Array.isArray(list) ? list : []);
    } catch (e) {
      console.info("Ochrebound guide: the walked-pages list was unreadable and starts again: " + e);
      return new Set();
    }
  }
  function stampLedger() {
    var walked = walkedSet();
    var here = norm(window.location.pathname);
    if (!walked.has(here)) {
      walked.add(here);
      writeStore(WALKED_KEY, JSON.stringify(Array.from(walked)));
    }
    var links = document.querySelectorAll('[id="navigation-items"] a[href^="/"]');
    for (var i = 0; i < links.length; i++) {
      var a = links[i];
      var on = walked.has(norm(a.getAttribute("href")));
      var print = a.querySelector(":scope > .ob-print");
      if (on && !print) {
        print = document.createElement("span");
        print.className = "ob-print";
        print.setAttribute("aria-hidden", "true");
        a.appendChild(print);
      } else if (!on && print) {
        print.remove();
      }
    }
  }

  /* ---------- 3. The guide's own music ---------- */
  // Browsers only let a page start sound after the reader touches it (a click, a tap or a key; a scroll does not
  // count). So the music is armed on arrival and fades in quietly on that first touch, then plays on while they read
  // and scroll. "Music off" is remembered; a hidden tab pauses it and coming back resumes it.
  // AAC for Safari and most browsers, Opus for builds without AAC (open-source Chromium on Linux)
  var MUSIC_SOURCES = [
    { src: "/media/audio/field_guide_ambience.mp4", type: 'audio/mp4; codecs="mp4a.40.2"' },
    { src: "/media/audio/field_guide_ambience.webm", type: 'audio/webm; codecs="opus"' },
  ];
  var MUSIC_KEY = "ochre.guide.music";
  var MUSIC_VOLUME = 0.28;
  var audio = null, fadeTimer = 0, wanted = readStore(MUSIC_KEY) !== "off", pausedByHiding = false;
  var NOTE_SVG =
    '<svg viewBox="0 0 16 16" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round">' +
    '<path d="M6 12.2V3.4l7-1.4v8.6"/><circle cx="4.4" cy="12.3" r="1.7"/><circle cx="11.4" cy="10.7" r="1.7"/></svg>';

  var ARROW_SVG =
    '<svg viewBox="0 0 16 16" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round">' +
    '<path d="M5 11l6-6M6 5h5v5"/></svg>';

  function playing() {
    return !!audio && !audio.paused && !audio.error;
  }
  function syncButtons() {
    var on = playing();
    var buttons = document.querySelectorAll(".ob-listen");
    for (var i = 0; i < buttons.length; i++) {
      buttons[i].setAttribute("aria-pressed", on ? "true" : "false");
      var label = buttons[i].querySelector(".ob-listen-label");
      if (label) label.textContent = on ? "Music on" : wanted ? "Music starts when you click" : "Music off";
    }
  }
  function ensureAudio() {
    if (audio) return audio;
    audio = new Audio();
    var probe = document.createElement("audio");
    var pick = MUSIC_SOURCES[0].src;
    for (var i = 0; i < MUSIC_SOURCES.length; i++) {
      if (probe.canPlayType(MUSIC_SOURCES[i].type)) {
        pick = MUSIC_SOURCES[i].src;
        break;
      }
    }
    audio.src = pick;
    // a source that fails (a missing file, a codec this browser lacks) hands over to the other format once
    audio.addEventListener("error", function () {
      var current = audio.currentSrc || audio.src;
      for (var j = 0; j < MUSIC_SOURCES.length; j++) {
        var alt = MUSIC_SOURCES[j].src;
        if (current.indexOf(alt) === -1 && !audio.dataset.triedAlt) {
          audio.dataset.triedAlt = "1";
          console.info("Ochrebound guide: " + current + " could not play here, trying " + alt);
          audio.src = alt;
          if (wanted) startMusic();
          return;
        }
      }
      console.warn("Ochrebound guide: the music could not be played in this browser");
      audio.pause();
      syncButtons();
    });
    audio.loop = true;
    audio.preload = "auto";
    audio.volume = 0;
    audio.addEventListener("play", syncButtons);
    audio.addEventListener("pause", syncButtons);
    return audio;
  }
  function fadeTo(target, ms, then) {
    window.clearInterval(fadeTimer);
    var a = ensureAudio(), from = a.volume, t0 = Date.now();
    fadeTimer = window.setInterval(function () {
      var k = Math.min(1, (Date.now() - t0) / ms);
      a.volume = Math.max(0, Math.min(1, from + (target - from) * k));
      if (k >= 1) {
        window.clearInterval(fadeTimer);
        if (then) then();
      }
    }, 50);
  }
  function startMusic() {
    var a = ensureAudio();
    if (!a.paused) return;
    var started = a.play();
    if (started && typeof started.then === "function") {
      started.then(function () { fadeTo(MUSIC_VOLUME, 2500); }).catch(function (e) {
        console.info("Ochrebound guide: the browser is still holding the music until the next click: " + e);
        syncButtons();
      });
    } else {
      fadeTo(MUSIC_VOLUME, 2500);
    }
  }
  function stopMusic() {
    if (!playing()) return;
    fadeTo(0, 600, function () { audio.pause(); });
  }
  function toggleMusic(e) {
    if (e) e.stopPropagation();
    if (playing()) {
      wanted = false;
      writeStore(MUSIC_KEY, "off");
      stopMusic();
    } else {
      wanted = true;
      writeStore(MUSIC_KEY, "on");
      startMusic();
    }
    syncButtons();
  }
  // the first real touch of the page starts it, if the reader has not turned it off
  function firstTouch(e) {
    if (e.type === "keydown" && (e.key === "Escape" || e.ctrlKey || e.metaKey || e.altKey)) return;
    if (e.target && e.target.closest && e.target.closest(".ob-listen")) return; // the button handles itself
    if (e.target && e.target.closest && e.target.closest("audio, video")) return; // a player on the page wins
    window.removeEventListener("pointerdown", firstTouch, true);
    window.removeEventListener("keydown", firstTouch, true);
    if (wanted) startMusic();
  }
  window.addEventListener("pointerdown", firstTouch, true);
  window.addEventListener("keydown", firstTouch, true);
  document.addEventListener("visibilitychange", function () {
    if (!audio) return;
    if (document.hidden && playing()) {
      pausedByHiding = true;
      audio.pause();
    } else if (!document.hidden && pausedByHiding) {
      pausedByHiding = false;
      if (wanted) startMusic();
    }
  });
  // one sound at a time: a player on the page pauses the guide's music
  document.addEventListener(
    "play",
    function (e) {
      if (audio && e.target !== audio && e.target && !e.target.muted && playing()) stopMusic();
    },
    true
  );
  function makeButton(where) {
    var b = document.createElement("button");
    b.type = "button";
    b.className = "ob-listen ob-listen-" + where;
    b.setAttribute("aria-pressed", "false");
    b.innerHTML = NOTE_SVG + '<span class="ob-listen-label">Music</span>';
    b.addEventListener("click", toggleMusic);
    return b;
  }
  function placeButtons() {
    var sidebar = document.getElementById("sidebar");
    if (sidebar && !sidebar.querySelector(".ob-listen")) {
      // beside "Play Ochrebound" in the sidebar's foot when the theme has one, else at the end of the navigation
      var foot = sidebar.querySelector(":scope > ul");
      if (foot) {
        var li = document.createElement("li");
        li.className = "ob-listen-li";
        li.appendChild(makeButton("sidebar"));
        foot.insertBefore(li, foot.firstChild);
      } else {
        var holder = document.createElement("div");
        holder.className = "ob-listen-holder";
        holder.appendChild(makeButton("sidebar"));
        (document.getElementById("sidebar-content") || sidebar).appendChild(holder);
      }
    }
    var footer = document.getElementById("footer");
    if (footer && !footer.querySelector(".ob-listen")) {
      // the music switch, and on narrow screens (where the top bar's Play button is hidden) a way to the game
      var actions = document.createElement("div");
      actions.className = "ob-footer-actions";
      actions.appendChild(makeButton("footer"));
      var play = document.createElement("a");
      play.className = "ob-play-footer";
      play.href = "https://ochrebound.ibrahimsultan.com/";
      play.target = "_blank";
      play.rel = "noopener";
      play.innerHTML = 'Play Ochrebound' + ARROW_SVG;
      actions.appendChild(play);
      footer.insertBefore(actions, footer.firstChild);
    }
    syncButtons();
  }
  /* ---------- Keep it all in place as the site navigates and re-renders ---------- */
  var queued = false;
  function refresh() {
    if (queued) return;
    queued = true;
    window.requestAnimationFrame(function () {
      queued = false;
      stampLedger();
      placeButtons();
    });
  }
  refresh();
  window.addEventListener("mintlify:navigate", refresh);
  window.addEventListener("popstate", refresh);
  var observer = new MutationObserver(function (records) {
    for (var i = 0; i < records.length; i++) {
      var t = records[i].target;
      if (t && t.closest && t.closest(".ob-listen, .ob-print")) continue;
      refresh();
      return;
    }
  });
  observer.observe(document.body, { childList: true, subtree: true });
})();
