# VIII. Sound & Musical Identity

<p align="center">
  <a href="../../README.md">Entrance</a> &nbsp;&middot;&nbsp;
  <a href="README.md">Archive Index</a> &nbsp;&middot;&nbsp;
  <a href="world.md">I. World</a> &nbsp;&middot;&nbsp;
  <a href="children.md">II. Children</a> &nbsp;&middot;&nbsp;
  <a href="prototypes.md">III. Prototypes</a> &nbsp;&middot;&nbsp;
  <a href="behind-the-ink.md">IV. Behind the Ink</a> &nbsp;&middot;&nbsp;
  <a href="cinematics.md">V. Cinematics</a> &nbsp;&middot;&nbsp;
  <a href="living-world.md">VI. Living World</a> &nbsp;&middot;&nbsp;
  <a href="engineering.md">VII. Engineering</a> &nbsp;&middot;&nbsp;
  <strong>VIII. Sound</strong>
</p>

---

Ochrebound treats audio with the same restraint as its paint: warm acoustic instrumentation grounded in the valley's stillness, cleanly mastered to one shared loudness floor (`−16.5 LUFS`) with zero clipped samples, and real environmental foley matched directly to on-screen motion.

## Original Score Mastered Waveforms

The plate below plots the real peak and RMS amplitude envelopes decoded directly from the three shipped Vorbis masters in `audio/ost/`.

<p align="center">
  <img src="../media/audio/ost_waveform_lufs.png" alt="Mastered audio waveform envelopes for The Colossus Rests, The Old Quarter Street Theme, and Beyond the Cloud Citadel Opening Film Score." width="100%" /><br />
  <sub><em><strong>True Mastered Profiles</strong> — Decoded directly from <code>audio/ost/ochrebound_menu_theme.ogg</code>, <code>ochrebound_street_theme.ogg</code>, and <code>ochrebound_film_score.ogg</code>.</em></sub>
</p>

## Track Catalogue & Mastering Specs

| Track | Shipped Repository File | Where It Plays | Length | Loop Window | Loudness & Peak |
| :--- | :--- | :--- | :---: | :---: | :--- |
| **The Colossus Rests** | [`audio/ost/ochrebound_menu_theme.ogg`](../../audio/ost/ochrebound_menu_theme.ogg) | Title Folio & Options menu (`music/menu.m4a` on web) | `2:38.85` | `0:00–2:37.80` | `−16.5 LUFS` · `−4.7 dBTP` · `0` clips |
| **The Old Quarter** *(Street Theme)* | [`audio/ost/ochrebound_street_theme.ogg`](../../audio/ost/ochrebound_street_theme.ogg) | Playable Old Quarter & Wander street (`Audio/Music/street_theme.ogg`) | `2:38.15` | `0:00–2:35.85` | `−16.5 LUFS` · `−3.4 dBTP` · `0` clips |
| **Beyond the Cloud Citadel** *(Film Score)* | [`audio/ost/ochrebound_film_score.ogg`](../../audio/ost/ochrebound_film_score.ogg) | 60-second Opening Teaser (`web_cinematic/opening_cinematic.mp4`) | `1:00` | Through-composed | Full dynamic bed fading smoothly into the street |
| **Beneath the Ochre Arch** *(Alternate Cut)* | *(Archived off-repo master)* | Alternate opening score study retained in external soundtrack archives | — | — | Superseded by *Beyond the Cloud Citadel* |

*Note on direct playback:* GitHub Markdown does not embed inline `<audio>` players; all three shipped `.ogg` masters live directly inside [`audio/ost/`](../../audio/ost/) and play live inside the game at [`ochrebound.ibrahimsultan.com`](https://ochrebound.ibrahimsultan.com/).

---

## Engineering the Seamless WebAudio Hand-Over

When a player clicks **Wander** on the web, the browser's Web Audio engine starts the soundtrack immediately beneath the opening film before Unity WebGL has finished booting. Early builds restarted the track at `0:00` once Unity took over, creating an audible seam.

The shipped handover (`WebMusic.cs` + `webgl_living.html`) solves this cleanly:
1. Unity decodes its copy of the audio asset silently during the golden breath transition.
2. The page sends its live WebAudio playback offset and holds volume steady for `400 ms` while Unity aligns its playhead silently (measuring and trimming drift in up to four steps).
3. Once locked within **`3–16 ms`**, the browser copy and Unity copy crossfade over `350 ms` — measured at `0.98` spectral cosine similarity and within `0.2 dB` loudness against an uninterrupted playback, with zero audible restart or tempo hitch.

---

## Environmental Foley & Audio Bus Architecture

Every real-world sound effect in the project uses audited **CC0** recordings documented with exact source URLs, authors, and trim timestamps in [`audio/MANIFEST.json`](../../audio/MANIFEST.json) and [`docs/ASSET_LICENSES.md`](../ASSET_LICENSES.md).

- **Three Independent Buses (`AudioBus`):** `Ambience` (valley wind bed rising dynamically with `WindField`), `World` (surface-specific footsteps on stone and timber, press lever, mallet ticks, lantern creaks, colossal `~50 Hz` distant footfalls), and `Interface` (quiet paper-and-ink UI cues), each independently controllable from the Display & Sound options ledger.
- **Frame-Synchronized Props (`RhythmicProp`):** Footsteps fall strictly on the exact drawing where a boot touches stone or wood; hanging lanterns creak only when a real wind gust reaches their world coordinate.
- **Home Silence Continuity:** When Ishia and Kai step behind the Laundry Arch into the three silent room films (`HomeFilm`), the street's score continues uninterrupted at softened presence rather than cutting abruptly to dead air.

---

<p align="center">
  <a href="engineering.md">&larr; Exhibit VII: Engineering</a> &nbsp;&middot;&nbsp;
  <a href="README.md">Return to Archive Index</a> &nbsp;&middot;&nbsp;
  <a href="../../README.md">Main Entrance &rarr;</a>
</p>
