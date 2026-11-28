# Close-out: the 27 Nov 2026 08:00 steer, and what followed it

The owner's URGENT steer of 27 Nov 08:00 (clipped Titan hand, the King's ghosted lower body and stray pennant, the
Queen's cut crown, a systemic every-frame border audit, 1:1 peak proofs, dual ship), item by item, with the evidence.
Live at the end: commit `a479f79c` on `feat/painterly-2d-ambience` = Workers `5892b12b`
(https://ochrebound.ibrahim-sultan.workers.dev), native exe `D:\ochrebound-playtest\Ochrebound.exe` stamped `a479f79`.

## 1. Orom-Bael (Titan): zero flat-cut arm or hand

| Requirement | Status | Evidence |
|---|---|---|
| Diagnose where the cut originates | Done | `orom_titan.py pack` took the box from his reach without the rows above the crop, then shifted it down: the box began below the sheltering hand (ledger, `ArtDirection/giants/LEDGER.md`, session 185012d0) |
| Union box over 100 % of frames + 48-64 px clear air, nothing within 20 px of an edge | Done | box `[-4,-32,1738,531]`; border audit nearest approach 48 px (help_shelter, the hand), 50+ elsewhere, all 5 loops PASS |
| Full unclipped hand at peak reach | Done | `tools/qa/giant_peaks.py` T sheet: help_shelter f87 hand whole; 3x crop of the fingers, no flat line |
| No pale matte halo; body 100 % opaque | Done | 3x of the raised hand over his real background: no fringe. Alpha = 1.000 from the head through the chest (rows 54-353 of 445); only the waist band thins into the valley mist, by the 24 Nov spec |

## 2. The King (G1): solid lower body, crisp occlusion, the pour

| Requirement | Status | Evidence |
|---|---|---|
| No ghosted / semi-transparent lower robe | Done | `giant_robes.py`: one painted robe per giant behind the game's arches. Before/after strips (live vs new) at the same frames |
| Stone in front 100 % opaque, no leaky alpha | Done | giant alpha inside the aqueduct's stone (Depth-Anything split, eroded 3 px): <= 0.004 on every 4th frame of all 12 non-pour loops |
| No glitchy leg/hip scraps in the arches | Done | `arcade_props` + `robe_sway()`: the gold hem's 6-14 px swing no longer survives as scraps (peak sheets, laugh_ear/help_water before/after) |
| No stray pennant at the hip | Done | `pennant_dupes`; the rail's own pennants stay in front |
| Water arcs over the parapet in front of the stone | Done | `pour_px` rewritten: whole curtain from the bucket to the splash; on-stone alpha in the pour loops is the water |

## 3. Systemic audit of every animated asset

| Requirement | Status | Evidence |
|---|---|---|
| `border_clip_audit.py`, every frame, all four edges, alpha > 15 | Done | 201 assets, 9,577 frames: **201 PASS, 0 FAIL** (`captures/qa/border_clip_report.json`) |
| Giants: 20 px of air on every exposed edge | Done | King/Queen 27-73 px, Titan 48+ px (foot, crown room, pour sides, the plume's soft tip are rules in `giants.py`) |
| Tagged (occluded / attached) edges listed and verified in the live render | Done | 13 tagged: porter (feet on the street), far walkers (feet on the deck, pivot at the feet), smith/carpenter/potter/scribe still bases, awning span, two sprites on the painting's border. 1:1 crops of production stills: no seam, no cut |
| Queen crown/plume, arms, hem | Done | crown completed from the key painting (`crown_tracks`, `cap_fit`); peak sheets clean in all 7 loops |

## 4. Proofs and gates

| Gate | Result |
|---|---|
| 1:1 peak-frame proofs (Titan, King, Queen) | `giant_peaks.py` sheets, all loops |
| `cut_audit.py --every 1` | 0 cut frames |
| Freezes > 0.3 s | 0: production cadence 12,070 frames, max 34.7 ms, 0 over 50 ms (`pace_proof`, no captures inside the timed window) |
| Skipped giant video frames | 0 of 6,272 presented |
| Luma pops at rest <-> video switches | 0 across 7 moving regions, 2,122 frames (`cast_parity.py`), largest step 0.7/255 |
| `net::ERR_ABORTED` / `MEDIA_ELEMENT_ERROR` | 0 |
| HTTP 200, all assets + `StreamingAssets/giants` | 36/36, 19/19 |
| Letterboxing 4:3 / 16:9 / 21:9 / 32:9 / portrait | correct bars, canvas inside the window, 0 errors |
| Every web part < 25 MiB | largest 24 MiB |

## 5. Dual ship

GitHub pushed; native exe built and smoke-run (Player.log 0 errors); WebGL deployed and re-verified on production.

## 6. "Keep existing objectives intact"

| Objective | Status |
|---|---|
| far-plane-only `seam_seal`, fig tree untouched, `far_clean.py` | untouched since `04162ffc` (no diff in those tools or the plane art) |
| Kai & Ishia: safe walk, ~1 m jump, turns, 2.5D around the well | Play-mode route: minimum spacing 0.850 m, 0 frames under; EditMode 86/86, PlayMode 11/11; well pass verified in production stills |
| ZERO audio changes | One deliberate exception, see below |

## After the steer (same day)

- **Door stairs:** every riser was a wall to the movement model, so each step began from a stand and Kai fell 3.2 m
  behind. Steppable risers are no longer walls: Kai stays 1.0-1.3 m behind on the stairs, both directions, in two
  harnesses (Play-mode route; edit-mode walk test).
- **Music hand-over (web):** the page's track was handed to the game before the game had decoded it; the seek was lost
  and the track restarted at 0:00 (page 38.7 s, game offset 0.000). `WebMusic.cs` now decodes it during the golden
  breath and resumes at the page's position (production: page 36.4 s, game 36.43 s). This is the one change to an audio
  script; the track and its import settings are untouched. Verified by measuring the WebAudio start/stop offsets inside
  the page, then listened to with earshot on a reconstruction from the shipped files at those measured timings (page
  fades from 36.309 s over 0.35 s; the game's copy starts 0.080 s later at 36.429 s): heard as the same sound as the
  track running on uninterrupted (CLAP cosine 0.99, no measurable difference in level, brightness, envelope or noise),
  the same 118 BPM grid through the hand-over, no gap, no restart; the game's copy runs 40 ms ahead and the two overlap
  for the fade (one faint accent, +2.9 dB over the bed). The old behaviour, rebuilt the same way, is clearly different
  (the intro starting over). Not heard through speakers: recording the system's audio was not allowed.
  That residual is now removed too (commit `963fb41b`, Workers `28c521b0`): the page sends its raw position and holds
  full for 400 ms while the game lines its copy up silently against the page's clock (aim 10 ms ahead, measure, correct
  up to four times), then the two cross over 350 ms. Production probes: the copies meet 16 ms and 3 ms apart (was 40 ms
  at full volume). Rebuilt at the worst case (15 ms) and listened to with earshot: the same events at the same times as
  the uninterrupted track, no extra accent, no measurable difference (cosine 0.98, loudness within 0.2 dB).
- **The children's walk (owner, 27 Nov):** both walked with steps longer than their legs (Ishia 1.04, Kai 0.98 of leg
  length) on a 2 cm crouch, so the rig dropped them ~8 cm at every double support. From the measured human walk (Bandai
  `walk_normal`: steps 0.805 of the leg): at the same 1.5 m/s, Ishia 180 steps/min with 0.50 m steps, Kai 168 with
  0.535 m; heel strike 20 deg, no crouch, loose arms. All walking clips re-rendered for both; sprites regenerated from
  the new atlases (`CharacterArtImporter.ImportAll`).

- **A cinematic print (owner, 27 Nov 21:08: "what kind of cinematic filter shows its raw power realism ... you
  decide"):** one film print over the whole game frame, after the hero grade (rules in `ART_DIRECTION.md`). At rest:
  narrow halation round the real light (the Door, the forge, the sun), a print density curve (+6-7 % luma contrast on
  every street position checked), fine 24 fps grain. Measured A/B in the editor at six street positions (7.6 to
  52.5 m): newly clipped whites 0.000-0.001 % of the frame (white clipping identical with and without the print),
  crushed blacks 0, no pixel below 250 driven to 255. When a giant laughs a shadow passes over the street (first tuned as a colour drain, which read as a grey
  wash at the Titan's full weight; now the light dips 9 %, contrast deepens, 12 % of the colour drains, the corners
  close in): Play-mode record of a
  real King laugh at Kai: weight eased 0 -> 0.60 over 1.2 s, held, back to 0 over 2.4 s after he settled, largest
  change in one frame 0.006 (no pop); 0 console errors in play. It cannot fall out of a build: EditMode
  `CinemaPrintTests` (5 new, 91/91 total) check the ramp, a stuck laugh lifting by itself, the grain tile, and that
  the feature is on the renderer every quality level (and so the web build) uses, with a script Unity resolves and a
  shader without errors. PlayMode tests were not run: all of them load the dropped `SunlitMargin` game.

## Final end-to-end playtest (production, the owner's Chrome, build `a479f79c` / Workers `5892b12b`; the music change after it, `963fb41b` / Workers `28c521b0`, touches only the hand-over and was re-proved on production: 0 errors, 0 failed requests, 19/19 videos, 144 Hz)

Title (OCHREBOUND + Play) -> the film with the lo-fi track -> the golden breath -> the game on the bridge -> one hold up
and over the Door stairs (Kai a step behind, no lag) -> the smith, carpenter, porter, bakery, scribe, the well (passed
behind), the dyer, the great stair, the kiln and binder -> the walled-up arch at the east end -> all the way back west to
the start. Both children whole and walking with the natural gait the whole way; the King and the Queen solid behind
their arches, Orom-Bael whole; no stuck point, no seam, no flicker seen. Production proofs of the same build: 0 console
errors, 0 failed requests, 36/36 assets and 19/19 giant videos HTTP 200, 144 Hz with 0 frames over 50 ms.

Owner sign-off: see the end of this document.

## The print, shipped (28 Nov 2026: commits `c9471eaa` + `864582eb`, Workers `009251b5`, exe stamped `864582e`)

- **Native exe** (`D:\ochrebound-playtest`, built twice, 0 errors, Player.log 0 errors): walked from the bridge past the
  Door stairs to the smith, carpenter, porter and baker, all in their own shops. The print is in the player: forced laugh
  weight 0 matches the editor's print at rest (luma +1, contrast +3.3), weight 1 matches the full laugh, and a plain
  70 s run shows Orom-Bael's laugh land and lift by itself (frame luma 157 -> 139 at ~13-22 s -> 157) and a royal laugh
  at ~50-57 s (-> 147).
- **Web, before deploy** (the same build served locally, real Windows Chrome on the GPU, scripted walk right and back):
  with the print 9,205 frames at 144 Hz, p99 7.2 ms, 0 over 50 ms; with `?ochre-noprint` p99 7.2 ms, 0 over 50 ms (the
  print costs no frame time); 0 skipped giant-video frames, 0 console errors in either. Every web part <= 24.00 MiB.
- **Production** (`web_proof flow`): title -> the whole film -> the game at 51 s -> the whole street right and back:
  17,377 frames at 144 Hz, max 34.6 ms, 0 over 50 ms, 0 console errors, 0 failed requests, 19/19 giant videos HTTP 200,
  36/36 site files HTTP 200.
- **Played live in the owner's Chrome**: title (OCHREBOUND + Play) -> the film with its music -> the game on the bridge
  -> up and over the Door stairs (Kai a step behind) -> the smith, carpenter, porter, bakery, scribe, behind the well,
  potter, the great stair, the binder, the reader -> the walled-up arch -> all the way back west -> a jump. No stuck
  point, no seam, both children whole with the natural walk; the Queen's and Orom-Bael's laughs passed over the street
  as the print's shadow and lifted again.
- **Music hand-over on this build** (`music_handoff.js`, production, two runs; WebAudio start/stop offsets, nothing
  recorded): the game's copy carried on from the page's position and lined up within 5 ms and 10 ms (last starts 5.9 ms
  and 0.6 ms from the page's clock) before it rose, the same as the previous ship (3-16 ms). The owner then listened
  through his speakers (below).

## Owner sign-off

28 Nov 2026, Ibrahim Sultan, on the live build (Workers `009251b5`): the film-to-game music hand-over heard through
speakers, "sounds smooth" (no jump, restart or doubled note); the close-out above signed off as done.

## Stage A of the 28 Nov milestone: the title, the teaser, the High Parapet, the self-freeing children

Built across sessions 9f7c6c3c -> c8bfdb49 -> 86cc1e87 -> f6e941f3 -> 11923179 -> 28303cda -> 8a912b85 -> ecc6de66
(handoff notes: `D:\ochrebound-handoff\PROGRESS_*.md`), committed together here.

- **Title and menu**: the ink Folio title (Cormorant Garamond SemiBold + SemiBoldItalic, self-hosted WOFF2 on the web,
  engraved OCHREBOUND wordmark, OG/Twitter card 1200x630). WANDER is the default word and opens with the teaser, which
  hands over into the street; STORY is a single "STORY — COMING SOON" leaf ("Act I: The Ochre Basin is still being
  inked.", Back = Esc / B / pad B). Options in leaves (Performance / Display & Sound / Controls) with live preview and an
  explicit SAVE / DISCARD (asked on leaving unsaved), Soundtrack (Original / Lo-Fi Ambient / Off), Reduced Motion, a
  versioned settings file with a graphics-card-change reset, the same rules in C# and `tools/web/menu/tiers.js`
  (`tier_check.mjs`). Places introduce themselves only on arrival (PlaceLedger, 8 places); Keep a Postcard (P).
- **Teaser v4** (`web_cinematic/opening_cinematic.mp4`): 23 shots in the owner's act order, every generated clip used
  in its clean window, cut to the measured beat grid (0.48390 s, 124 BPM); the approved score ("Beyond the Cloud
  Citadel", mastered -16.5 LUFS, -4.7 dBTP, measured only) plays whole to 60.030 s; the Door bursts on the final hit
  (frame 1393, 58.042 s) and the film shuts at 60.042 s. 1441 frames, 24 fps, H.264 High yuv420p, faststart, 24.20 MiB.
  The same file plays in the Windows build (`StreamingAssets/film/opening.mp4`) and on the web (`film/opening.mp4`).
- **The world**: Ashkar-Dun (the scarred Titan, revived) rises from a painted eastern ridge; SeismicEmpowerment (three
  beats; the town shudders, Giants, Titans, sky and ridges move 0 px); WorldPauseClock (`_OchreWorldTime`: Esc freezes
  every world clock, video and effect exactly, resume continues from the same instant); muffled pause music (Windows
  low-pass, web biquad); the W climb up the dye-makers' stair through the fig's crown to the High Parapet (vista mends v3,
  the fig crown made whole, the children stand with their backs to us looking out, side-on only while walking).
- **Children free themselves** (PlatformerController.Footing): embedded -> the nearest free footing at once; wedged on a
  lip -> over it; perched half off a lip -> a small step back onto the stone; floating -> down onto the stone; Kai
  stranded -> a hop, then he rejoins his place. Their drawings ease to the freed body; nothing pops.
  Two root causes found by the new PlayMode suite and fixed: the stick was read inside FixedUpdate between Input System
  updates (now sampled once a frame in Update); and the perch step-back never fired anywhere because `Clear()`'s overlap
  test reads the stone a resting body stands on as "in the way" (Physics2D's contact offset, 0.01 per shape); the step
  back is now asked like a walk (a horizontal box cast, `WayAlong`).
- **Gates (28 Nov, 21:00 UTC)**: EditMode 109/109; LiveStreetTests (new, the live street only) 7/7; `node
  tools/web/tier_check.mjs` all passed. Not run for this stage: the 11 legacy SunlitMargin PlayMode tests (legacy-only,
  the dropped game; owner decision 28 Nov), `border_clip_audit.py` and `cut_audit.py` (Stage B gate).

### Stage A, shipped (28 Nov 2026, 22:11 UTC: commits `8cad7d10` + `f51538a3`, Workers `4aa13637`, exe stamped `f51538a`)

- **A regression caught before it went live**: the first Stage A web build (`8cad7d10`) played the giants' clips
  fast-forwarded: a clip rewound as it was cut away, then played seconds later, kept the engine's web video clock at
  the end of its last run, and the engine set the HTML video to 4x to catch up (pace proof: 1169-1418 skipped frames
  over 18 clips; the live build re-measured the same evening: 0). Found by bisecting with proof-only hooks (frame cap,
  Ashkar-Dun blocked, Balanced tier, settings: none of them), then a per-clip trace of what the engine asked of each
  `<video>` (playbackRate 4 / 1.125 right after play). Fixed in `f51538a3`: every play of a new run seeks to its first
  frame in the same frame again, keeping the once-per-frame guard against Windows' seek-while-pending refusal.
- **Gates on `f51538a3`**: EditMode 109/109; LiveStreetTests 7/7; `tier_check.mjs` all passed. Legacy SunlitMargin
  PlayMode tests: legacy-only, not run (owner decision 28 Nov).
- **Windows** (`D:\ochrebound-playtest\Ochrebound.exe`, 1393 MB, 0 build errors, film copied): played with real keys:
  title -> STORY (only "STORY — COMING SOON") -> WANDER -> the whole teaser -> the street -> walk, jump, pause; and a second
  run up the dye-makers' stair with W, the crane through the fig to the High Parapet (the children with their backs to
  us), along the parapet, S back down. Player.log 0 errors, no 0xc00d36e5 (only D3D12's usual startup note; a shutdown
  note "Unreleased evictable resource 6,553,600 B" is logged for Stage B).
- **Production** (every deployed file < 25 MiB; 80/81 HTTP 200, `/index.html` 307 -> `/` by the host; the live teaser is
  byte-identical to `web_cinematic/opening_cinematic.mp4`): `web_proof flow` (title -> WANDER -> the whole teaser ->
  the street right and back): 0 console errors, 0 failed requests, 19/19 giant clips HTTP 200, 17,698 frames at 144 Hz,
  p99 7.1 ms, 0 over 50 ms. Pace: every clip presents at 41.7 ms; 3 single-frame skips over 19 clips. Empty-cache cold
  start: 1.56 MB before any click (9 files), WANDER visible at 1.66 s, first paint 1.80 s. Played live in the owner's
  Chrome: STORY = Coming Soon only, WANDER -> the whole teaser -> the street, walk, jump, pause.
- **Open for Stage B (measured, not hidden)**: frame cost is up on the new street (render p99 13.9 ms vs 7.2 at 144 Hz,
  ~1 % of frames take two refreshes) with 3-7 single-frame giant skips per ~70 s vs 0-1 before; first paint 1.8 s; the
  teaser's stream is aborted by SKIP (one `net::ERR_ABORTED`); Unity's deprecation warning on the manual save sync.
