# Close-out: the 27 Nov 2026 08:00 steer, and what followed it

> **Historical Milestone Log (27 Nov to 2 Dec 2026):** Preserved for historical traceability. Current production runs at `https://ochrebound.ibrahimsultan.com/` (see [docs/README.md](README.md)).


The owner's URGENT steer of 27 Nov 08:00 (clipped Titan hand, the King's ghosted lower body and stray pennant, the
Queen's cut crown, a systemic every-frame border audit, 1:1 peak proofs, dual ship), item by item, with the evidence.
Live at the end: commit `a479f79c` on `feat/painterly-2d-ambience` = Workers `5892b12b`
(https://ochrebound.ibrahimsultan.com (historically workers.dev preview)), native exe `<playtest-dir>/Ochrebound.exe` stamped `a479f79`.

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

- **Native exe** (`<playtest-dir>/`, built twice, 0 errors, Player.log 0 errors): walked from the bridge past the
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
(handoff notes: `<handoff-dir>/PROGRESS_*.md`), committed together here.

- **Title and menu**: the ink Folio title (Cormorant Garamond SemiBold + SemiBoldItalic, self-hosted WOFF2 on the web,
  engraved OCHREBOUND wordmark, OG/Twitter card 1200x630). WANDER is the default word and opens with the teaser, which
  hands over into the street; STORY is a single "STORY: COMING SOON" leaf ("Act I: The Ochre Basin is still being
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
- **Windows** (`<playtest-dir>/Ochrebound.exe`, 1393 MB, 0 build errors, film copied): played with real keys:
  title -> STORY (only "STORY: COMING SOON") -> WANDER -> the whole teaser -> the street -> walk, jump, pause; and a second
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

## Stage B of the 28 Nov milestone: shadows, places, the loader, the air, and the frame

Built across sessions c5579595 -> d81d6364 -> 81d43279 (handoff notes `<handoff-dir>/PROGRESS_*.md`; every choice
made while the owner was away is listed for his yes/no in `<handoff-dir>/SELF_RULES_AUDIT.md`).

- **Loader**: the rig-rendered runner was dropped; the new one is a 2D ink sprint with a red scarf (rotoscoped from a
  Flow sprint clip by `tools/art/shadow_spinner.py`: loop found by silhouette IoU, SDF edges, centre-of-mass and
  baseline locks; 12 drawings, 0.62 s; 10.7 KB + 1.2 KB). Web: painted at frame 0 (inline, `translate3d` + `steps(12)`,
  compositor-only), dust flecks, an ink horizon, a Kiln-Swift glide, three manuscript lines, a 26 px ink mark for any
  stall over 400 ms. Windows: the same strip (`LoaderRunner`, `RawImage.uvRect`, unscaled time), `InkMark` for the
  Postcard and Options' Save.
- **Places**: PlaceLedger cards redrawn on a vellum ribbon with eight sigils (legible over any sky); the credit
  "IBRAHIM SULTAN / presents" on the title and a ~1.85 s opening leaf before the teaser (web and Windows).
- **Shadows**: OchreShadowSystem, one merged coverage per tier (Eco contact only -> Painterly High with birds, hearth
  throws and the giant's laugh-shadow); `QualityTiers.ShadowSet`; WorldLit's cloud cut.
- **Nature**: NatureFX (fog, chimney smoke, tumbling fig leaves, embers, chalk dust; two CC0 templates, see
  ASSET_LICENSES), Chalk-Moths settling at still boots, the air warming toward the Eastern Scar in the print.
- **Audit fixes**: SKIP no longer aborts the teaser's request (MSE playback); the save sync uses autoSync + queued
  persist (no deprecation warning); the pause freezes into an owned RT; hidden UI draws nothing (per-page canvases gated);
  web font subsets gained the arrows the controls page uses + a font-coverage gate; Windows "Pictures → Ochrebound";
  the vista's dark slab and the L1 aqueduct fragment repainted; Ashkar-Dun's loops given 16 rows of air below for the
  border audit's giant margin.
- **The frame (session 81d43279), measured in the Windows player, focused, 2560x1440, GTX 1660 Ti, 144.000477 Hz**:
  - Every Windows QA route (`-ochre-spawn/-perf/-capture/-script`) had hung on the Boot leaf since Stage A's Boot scene:
    MenuRoot now loads the street for them (players never take that branch).
  - GcProbe could only print a false "0 B/frame" in a release player (Unity has no per-frame GC counter there): it now
    reports null + gc_valid:false, and the per-frame GC comes from a Development twin of the same code. It also records
    draw calls, SetPass calls, heap and process memory, collections, and (opt-in) the engine's frame timings.
  - Garbage, found with the Deep Profiler in the editor and in the player: the hidden Options page serialised the
    settings and rebuilt ~15 text meshes every frame (~5.5 KB, 70 allocations); a capturing lambda per wind step in
    VerletChain2D and ScarfRibbon; `Mathf.Max(a, b, c)` (params array) in PlaceLedger; clip names concatenated each frame
    while gazing; a collider name read per footfall; `Sprite.texture` making a fresh wrapper per call in the player
    (shadows, dyes); the porter's drawings read lazily. All rewritten without garbage, behaviour unchanged.
  - Frame pacing: the panel reports 144.000477 Hz, a hair over nominal, so a 60 cap rendered every 3rd refresh (48 fps)
    and a 30 cap fell off vsync. `HardwareClassifier.HzSlack` (0.1 %) fixes it: Balanced and Painterly High now hold 72 fps.

| Win64 tier | Before (Stage B code, boot+probe fixes only) | After |
|---|---|---|
| Eco | 30 fps off vsync, dt p50/p95/p99 33.33/33.35/33.47 ms; 140/62 draw/SetPass; 12 GCs in 45 s; **9,149 B and 110 allocations every frame** (Development twin) | 36 fps on vsync, 27.78/27.78/27.79 ms; GPU p50/p99 4.80/6.41 ms; 139/62; 0 GCs; 1,584 of 1,617 frames 0 B (26.9 B/frame mean, event spikes only) |
| Laptop Cool | 48 fps, 20.83/20.84/20.84; 148/71; 17 GCs | 48 fps, 20.83/20.84/20.84; work p50/p99 1.63/6.34 ms; 148/70; 2,126 of 2,161 frames 0 B (20.5 B/frame), 1 GC |
| Balanced | 48 fps (cap 60), 20.83/20.84/20.84; 158/80; 17 GCs | **72 fps**, 13.89/13.89/13.89; work 2.67/3.01 ms; 158/80; 3,147 of 3,184 frames 0 B (13.9 B/frame), 0 GCs |
| Painterly High | 48 fps (cap 60), 20.83/20.84/20.84; 161/84; 17 GCs | **72 fps**, 13.89/13.89/13.90; work 2.56/2.87 ms; 160/81; 3,194 of 3,229 frames 0 B (13.7 B/frame), 0 GCs |

  Soak, Painterly High, 300 s (21,568 frames): 72 fps held (p50/p95/p99 13.89 ms), work p99 3.02 ms, 0 GCs, process
  private memory +12.7 MB from 25 s to 296 s (flat after ~2 min), handles flat; Player.log 0 errors, 0 exceptions.
  Not hidden: at 72 fps (13.9 ms budget) 0.1-0.3 % of frames slip to 3-5 refreshes, mostly in the first ~30 s after the
  street goes live (the giants' first clips); at identical 48 fps pacing the after build has 0 slips, exactly like before.
  The D3D12 shutdown note "Unreleased evictable resource 8,847,360 B" remains in every Stage B run, even one that never
  left the Boot scene (Stage A: 6,553,600 B): not the pause RT; its source is still to be found.
- **Visual review** (external review, Deeper analysis / Neon, thinking High, 9 sheets of 4K captures): tiers and nature SHIP;
  fixed: the place cards' right rule half was mirrored onto the left (through the sigil): it now draws out to both sides
  with a clear gap; the opening leaf's vellum is firmer (the sketch's line contrast behind the credit -19 %). Checked
  and not changed: "clipped feet" on the runner (the soles are planted on the ground line, 4 clear rows below). Open for
  the owner: the High Parapet vista's straight crop under Ashkar-Dun's chin and the pale strips beside the bell tower
  (both already in Stage A's shipped vista), the Queen's matte fringe there, the ready crouch's ponytail vs the
  runner's hair, the wordmark's D touching the sketch's ridge on the title.
- **Gates**: EditMode 119/119; LiveStreetTests 16/16; `tier_check.mjs` all passed; `border_clip_audit.py` 219/219
  (10,731 frames); `cut_audit.py --every 1` 0 cut frames; `kid_cleanup --check`: Kai 0, Ishia fragments 0, Ishia "hair
  holes" 219 px and "coat pokes" 2,842 px reported as failures (the owner's 28 Nov rule; judged her design at 1:1, his
  decision). The place-card PlayMode test arrives by placement: with D held across the Bridge card, the Input System's
  test fixture (optimized controls + read-value caching + paranoid checks, all off in the game) logged "Cached unprocessed
  value unexpectedly became outdated" with no game code touching key state; walking is covered by six other tests.
  Legacy-only, not run: the SunlitMargin PlayMode tests (owner decision 28 Nov).

### Stage B, shipped (29 Nov 2026: commits `fa3fc16e` + `96955b9c` + `bfd13f12`, Workers `fee135ac` at 09:42 UTC, exe stamped `fa3fc16`)

Workers `17dc1d86` (09:21 UTC) was Stage B as built; `fee135ac` is the same build with the loader moved to the centre of
the screen (`bfd13f12`, the owner's request during the close-out; the page's CSS only, the WebGL player is unchanged).
Rollback: Workers `4aa13637` (Stage A, `wrangler rollback`) or `<web-build-dir>/dist_prev2`. Raw JSON for every number
below: `<tools-dir>/perf_81d43279\web` (local) and `...\web\prod` (production).

- **The loader, centred** (owner, 29 Nov 2026): the ink runner, her progress line and the manuscript lines wait in the
  middle of the gold instead of near the bottom edge, on the web (`#gold`'s `--gline`) and in the Windows player's code
  (`MenuRoot.VeilLineY`). Measured on the web: the group spans y 405-495 px of 900 (its middle at 450). Unity compiled it
  with 0 errors. **The Windows exe was not rebuilt** (the close-out's standing order: no Unity rebuild): the exe in
  `<playtest-dir>/` is still `fa3fc16` with the loader near the bottom; the next Windows build carries the change.
  EditMode / PlayMode tests were not re-run for it (same order).

- **The site**: 87 files, 472 MB, every file under 25 MiB (largest `film/opening.mp4`, 25.4 MB); the font-coverage gate
  passes after `96955b9c` (it had read the escaped quotes of the injected film-stream JSON as a visible backslash).
- **Cold start, empty cache** (real Windows Chrome, GPU, local server):
  - Slow 3G + 6x CPU: 1.78 MB in 11 files before any click, 0 render-blocking resources, first paint 2.75 s; the Frame-0
    cover (her silhouette running on the vellum) from 3.1 s until the title's drawing (1.5 MB, the long pole) is decoded at
    41.2 s. 0 console errors, 0 failed requests.
  - Normal network, WANDER -> SKIP at 3.1 s -> street at 27.4 s (401.5 MB): 0 `net::ERR_ABORTED` (the teaser's stream ends
    every read before SKIP stops asking), 0 console errors, 0 failed requests; first paint 0.62-0.66 s; two warm reloads
    paint at 68-96 ms and never show the Frame-0 cover.
  - Production: first paint 0.92 s (Stage A 1.80 s), WANDER visible at 0.45 s, 1.58 MB on the wire before any click.
  - **Paint**: the probe's first count (CDP `LayerTree.layerPainted`) proved blind: a control page repainting every frame
    counted 0 (`paint_control.js`), so its "0 runner repaints" meant nothing. Counted instead from Chrome's trace `Paint`
    events (the same control: 868 in 3 s; a compositor-only box: 2): over the 20.2 s the gold veil waits, the runner's
    nodes paint **0 times while it runs** and twice in the frame the veil stops waiting (its exit); the other paints are
    the progress bar's line (18, all in the first 1.3 s), the document (23) and the game layer appearing (2).
- **Flow** (`web_proof flow`, local and production): title -> STORY (only "STORY: COMING SOON / Act I: The Ochre Basin is
  still being inked.", nothing of the game loaded; Back returns) -> WANDER -> the presenting leaf at 0.47 s -> the whole
  teaser -> the street right and back -> jump -> Esc: the sepia pause -> Esc: the street. Production: 0 console errors,
  0 failed requests, 0 save-sync deprecation warnings (Stage A logs Unity's `JS_FileSystem_Sync()` warning), 25/25 giant
  clips HTTP 200.
- **Pace, Stage A vs Stage B** (`pace_proof_ns`, headed Chrome, vsync 144 Hz, Painterly High, the street walked 40 s right
  and 40 s back, runs alternated A B A B):

  | | Stage A (`dist_prev2`) | Stage B |
  |---|---|---|
  | rAF p50 / p95 / p99 | 6.9 / 7.1-7.2 / 13.9-14.0 ms | 7.0 / 13.9 / 14.0 ms |
  | frames in the same walk | 11,699 / 11,565 | 11,071 / 10,934 |
  | refreshes missed (from the mean interval) | ~3-5 % | ~9-11 % |
  | giant clip skips (of ~8,340 presented frames) | 5 / 6 | 4 / 6 |
  | intervals over 50 ms | 1 / 1 | 1 / 0 |

  Not resolved, not worse: the ~14 ms p99 and the 4-6 single-frame giant skips per run are the same in both stages.
  Stage B's street costs more on the web: ~131 fps against Stage A's ~138 fps at 144 Hz (p95 one refresh missed).
- **Edge cases**: Pixel 8 (412x915, touch): the welcome leaf (Listen / Copy link / Enter anyway), no horizontal overflow, 0
  errors. WebGL context lost in the street: the "THE PICTURE STOPPED" leaf with Reload focused, nothing thrown. In an
  iframe on another site (an https host page framing production): arrows, PageDown, End, Home, the wheel, and in the
  street Space and the arrows never scroll the host; WANDER -> SKIP -> the street; 0 errors from the game (there SKIP
  came before the stream had started: the page logged its own warning and went straight to the street).
- **Live, in the owner's Chrome** (Workers `17dc1d86`): the title with IBRAHIM SULTAN / presents and the wordmark, STORY =
  Coming Soon only, Back, WANDER -> the presenting leaf -> the teaser -> Esc -> the gold veil with the ink runner -> the
  street, walk to the Shared Bridge card, Esc -> the sepia pause -> Esc -> the street. Again on `fee135ac`: WANDER -> Esc
  -> the runner waiting in the centre of the gold -> the street.
- **Production, final** (`fee135ac`): 86 files + `/` all HTTP 200 with their exact bytes (`/index.html` 307 -> `/`, the
  host's rule); `web_proof flow`: 0 console errors, 0 failed requests, 0 aborted, 0 save-sync warnings, 25/25 giant clips.
- **Intermittent, Stage B** (seen once in 5 cold starts, 0 in the other 4): six `blob:` object URLs (the page's in-memory
  copies of the giants' clips, no network) ended `net::ERR_ABORTED` while the street started. Nothing visible; cause not
  yet traced.
- **Alignment pass, desktop web only** (owner, 29 Nov 2026; `7facc682`, Workers `0eac58e6` at ~10:25 UTC; touch-only
  screens untouched): the STORY leaf moved up to the masthead (its heading where OCHREBOUND stands, its BACK on the exact
  row of the STORY word just chosen, y 346 = 346 at 1920x1080), clear of the aqueduct; the title's note, which must stay
  under the words, sits on a feathered vellum ribbon of the drawing's own paper (rgb 243 205 158) as wide as its words;
  the loader's runner holds the centre of her line (x 960 of 1920) while it fills under her. Production: 87/87 HTTP 200
  with exact bytes, 0 console errors on the title, the STORY leaf and the loader.
- **The menu page, desktop web** (owner, 29 Nov 2026: "right positioning and alignment in detail", references from
  external review; `c2c41206`, Workers `cad8c440` at ~10:55 UTC; touch-only screens untouched). A external review reference image and its
  measured spec (<handoff-dir>/menu_refs_727ab6ee) agreed with our own measurement of it: same type sizes, a
  narrower wordmark, a tighter menu, the note above the aqueduct. Built: the column scales as one piece from a 16:9
  design (unit = min(1vh, 0.5625vw)); wordmark 35.9 % wide (ends at 47.2 %, 38.2 % on 21:9, before the ridge); rule 4.9 %;
  words on a 7.35 % pitch; note ending at 54.8 % (16:9), 49.3 % (16:10), 38.5 % (5:4); every line's ink on one left edge
  (223-225 px at 1920x1080, the round O and the W overshooting by a pixel; underline and rule on the same edge); the
  STORY leaf's BACK on the STORY row at all eight measured sizes (+-1 px). Not taken from the reference: its
  "virtual 16:9 canvas with parchment extensions" (it would need new continuous paper art at the edges).
- **The two items left open, fixed (desktop web)**: the title's theme is played by Web Audio from one whole fetch (the
  media element's read had been cut after WANDER, on the stream and on an in-memory blob alike): production check 0
  failed requests, 0 errors, one buffer start and a clean stop at WANDER; the ink mark waits in the centre (960, 540 at
  1920x1080) and only appears once the gold has gone (external spec's spec preferred bottom right; the owner chose the centre).
- **Pre-existing, found by this round's new checks (identical in Stage A, not changed)**:
  - When the title theme has started (any click or arrow key on the title), WANDER pauses it and Chrome later cancels its
    media request: one `net::ERR_ABORTED` on `music/menu.m4a` some 16-18 s after WANDER (Stage A and Stage B alike):
    fixed on desktop web by the Web Audio player above (touch-only screens still stream it).
  - In a non-secure frame (an `http://` page, or a host with an opaque origin), the build downloads but the game never
    starts: the gold veil waits for ever, with no error shown (Stage A and Stage B alike). A real https embed works.
  - At 1920x1080 the STORY leaf's heading and "Act I" line, and at 1600x900 the title's WANDER note, sat over the
    aqueduct's line work (Stage A's layout): fixed on desktop web by the alignment pass above.

## The owner's six screenshots (29 Nov 2026, session b07f3840)

From his gameplay video (<local-user-path> each screenshot located in it by template matching):

- **The hanging cloth "almost vanished"** (25 s, the terrace on Panel 1): the depth split had given the red rug's body to the
  street plane (scroll 1.0) and left its outline on the terrace's plane (0.48); one step down the street they parted and
  the terrace showed a hollow red frame. `tools/art/rug_home.py` lays the rug on the terrace's plane (colour and normals)
  and clears it from the street plane (also run by `living_extras`). Checked offline at three cameras (plane_view).
- **"Broken" (Old Kiln Square, 36 s)**: behind the tower with the arched window, the King's own hazed robe had survived as
  pale ragged shards in the arcade openings beside his two painted robe panels. Cleared for every opening within his reach
  (props kept) in `giants.py`.
- **The Queen's "flying something" cropped** (her open fan): the King's and Queen's mattes reached only 180 px from their
  resting bodies; at full stretch her fan (help_shade), her ewer (help_water) and his bread basket (help_bread) were sliced
  along that reach's near-vertical rim, inside the box where the border audit cannot see. `HOLD_REACH` 460 key px (320
  still cut the fan); `pennant_dupes` keeps pieces enclosed by the body (her sleeve had sky holes where a rail pennant stands
  behind her arm). All 14 King and Queen loops re-rendered; a new scan for long straight matte edges ABOVE the parapet
  finds only drawn edges (hanging pearls, an edge-on fan, the parapet's own line).
- **The way home** (the laundry arch next to the Door): `World.HomeArch` + `tools/art/home_arch.py` (W in, S out); see
  ART_DIRECTION "The way home".
- **The absolute left**: the west wall is at the painting's edge margin (0.7 m), past the print shop's front.
- **Real smoke**: `World.ChimneySmoke` + `tools/art/smoke_puffs.py` on the terrace house, the forge, the kiln's two stacks
  and Old Kiln Square's bakery (from behind its ridge); the two faint authored puffs are off.
- **Tests (PlayMode, LiveStreetTests, headless editor)**: WTakesThemHomeThroughTheLaundryArchAndSBringsThemBack PASSED;
  TheWestEndIsThePaintingsOwnEdge PASSED; EveryWorkingChimneySmokes: five plumes smoking PASSED its checks up to the
  pause, then FAILED to pause with Esc, exactly as the existing NatureHoldsStillInThePause does in the same headless editor
  (both pass the pause at the GUI editor's 144 Hz; not run there this session). The helper MenuThenWander now waits for
  the hand-over by the clock (6 s), not 600 frames. EditMode and the rest of LiveStreetTests not run this session.

## Session 0b0cf095 (1 Dec 2026): the live site audited, its defects fixed, and Comma

Owner's goal: check the live site, fix whatever is found, add something more creative, push it live.

- **Audit of the live build** (Workers `b2c2499d` = `c20206e4`; real Windows Chrome on the GPU, stills only): the whole
  flow (title, film, SKIP, the street, a walk to Old Kiln Square and back): 0 console errors, 0 failed requests, game in
  89 s; the title, STORY leaf and centred loader; a new `parapet_check.js` (W up the dye-makers' steps, the High Parapet
  names itself, S back down): 0 errors. Two defects found:
  - **The King** (open since 29 Nov): his clips were still the 28 Nov renders, with pale ragged robe shards in the arcade
    beside his two painted robes and his bread basket sliced at arm's length.
  - **Chimney smoke** (new, from 1:1 stills over time, `smoke_burst.js`): at the kiln nothing left the two stacks and
    dark flecks drifted a metre above them; the bakery's plume read as detached soot blots. Reproduced offline
    (`tools/qa/plume_sim.py` with the shipped curves gives the same picture): each billow faded in over its first
    0.45 s while it was a few pixels across, then small billows tinted to half grey stood out against the sky; the
    sphere-cluster drawings read as cotton balls up close.
- **Fixes**: the King re-rendered (`giants.py video G1`, all seven loops: 0 alpha on the box border, 0 on the reach's
  rim; `AddVideoGiant("giant_G1")`). Smoke: `smoke_puffs.py` wisp() (broad gouache billows, light passes through,
  two value bands), `World.ChimneySmoke` curves (visible at 1.5 % of life, born at the mouth's width, ~2x the billows,
  warm grey to the air). Editor stills at the kiln, forge and bakery show continuous plumes from the mouths.
- **Comma** (the story bible's cat, new to the live street): asleep on the press's stack of fresh sheets beside the woman
  reading them, in the opening view; she wakes, looks at the children who stop beside her, yawns and settles; the
  children glance at her. Generation steps and numbers: cinematic/actors/LEDGER.md "Comma, the cat".
- **Gates (raw)**: cut_audit giant_G1 + comma every frame: 0 cut; border_clip_audit: 223 assets, 11,109 frames, 0 FAIL
  (17 within 1 px, 13 tagged edges, as listed in the report); book_integrity comma OK (377 frames, ink 0 mismatches);
  the pigeon books' 1,186 ink-record mismatches are pre-existing (not touched). Compile (Unity Roslyn) 0 errors.
- **Tests**: EditMode 119/119 (GUI editor). PlayMode in the GUI editor: EveryWorkingChimneySmokes PASSED (new smoke,
  pause included); TheWestEndIsThePaintingsOwnEdge PASSED; the new CommaSleepsAndWakesWhenAChildStopsBesideHer FAILED on
  an Input System error ("Cached unprocessed value unexpectedly became outdated", logged by the package's paranoid
  read-value-caching check) - the existing TenRapidPausesMidWalkJumpAndShockwaveStayContinuous FAILS with the same error
  in the same editor session, so it is the session's input fixture, not Comma; not silenced, left for the owner. In the
  headless editor the Comma test passed every check up to its Esc pause (walking past never wakes her; standing beside
  her wakes her within the bound), then stopped where Esc never pauses there (as NatureHoldsStillInThePause does).
  The rest of LiveStreetTests not run this session. Legacy SunlitMargin tests: legacy-only, not run.

## Session 773c4ee6 (1 Dec 2026): continuation of 0b0cf095: 5 deep fixes, Field Ledger, Walled-Up Arch harmonic resonance & live deploy

Preserved every `4acd3656` change from exhausted session `0b0cf095` (Comma, ChimneySmoke curves/wisps, whole King G1 clips), verified `4acd3656`'s local WebGL build at 1:1 in real GPU Windows Chrome (`comma_check.js`, `smoke_burst.js`, `parapet_check.js`), fixed five additional defects found at 1:1 inspection, built canon-faithful living-world features, and deployed live.

- **Five additional defects fixed (commits `5e80fe60`, `df61c772`, `c0cc2f68`)**:
  - **Eastern aqueduct tower (`Panel2/L2.png`, `tools/art/tower_sky_clean.py`)**: removed 4,473 px of unmasked pale sky tabs clinging to the tower eaves against the blue mountains and healed 1,082 px of the 1-px vertical transparent hairline seam in the belfry.
  - **Ashkar-Dun's basalt ridge (`giant_TA/ridge.png`, `tools/art/east_ridge.py`)**: replaced the ruler-flat horizontal saddle under his chin and shifted `SRC_BOX` left edge `430 -> 490` to eliminate the left-shoulder streak, sculpted an organic broken basalt crest with 58 px margin above his video box bottom (`border alpha max 0.0`).
  - **Ishia's scarf physics (`ScarfRibbon.cs`)**: moved exclusion circle 0 off the neck knot `(0.01*f, 1.02) r 0.15` onto head `(0.04*f, 1.38) r 0.13`, forward chest `(0.14*f, 0.94) r 0.10`, and waist `(0.03*f, 0.72) r 0.12`; added teleport rope reset and smooth centered tangents (`P[i+1] - P[i-1]`). Eliminated forward expulsion and 90° look-back kinking.
  - **High Parapet descent state (`VistaOverlookZone.cs`)**: `Swap(true)` now records only actually-enabled street renderers/lights so `Swap(false)` never re-enables disabled `HomeArch` occluders, hidden `PigeonFlock` flight sprites, or stair occluders; also hides street-level `NatureFX` (embers, street leaves, chalk dust), `ChalkMoths`, and `KilnSwifts` on the High Parapet.
  - **Legacy additive kiln smoke emitters (`HeroFrameBuilder.cs` + `HeroFrame_OldQuarter.unity`)**: switched off the 25 Nov backward-blowing additive `"Kiln chimney smoke (left/right)"` objects (kept inactive so `KilnSwifts` still reads both flue positions via `FindObjectsInactive.Include`); verified all 274 scene GameObjects preserved with only those 2 `m_IsActive` flags changed.
- **Living-world & canon features added**:
  - **Illuminated Field Ledger (`FieldLedger.cs`, `MenuStyle.cs`, `MenuRoot.cs`)**: two-leaf parchment notebook (`PLACES WALKED` / `LIVING NOTES`), opened via `L`/`Tab` on the street or Pause → `Field Ledger` (world sepia-paused). Zero spoilers (unwalked places read *"An unwritten leaf."* and unwitnessed notes read *"Still unwritten."*). Walked places show their marginal sigil from `place_sigils.png`, canon note, and a procedural hand-pressed burnt-ochre Proof-Seal thumbprint (`Ink.Thumbprint()`, elliptical concentric loops with rag-paper tooth, 0 border alpha); tracks 6 quiet living observations (`comma`, `home`, `parapet`, `moths`, `laugh`, `arch`).
  - **Four canon `E` street inspections (`StreetInspections.cs`)**: The Presshouse (nudges Comma awake), The Door of the Kiln (warms `"The Door's warmth"` light +22% over 2.4 s and stirs moths), Mirek's Unfinished Atlas, and **The Walled-Up Arch** (wakes the canon three-beat harmonic resonance: three slow concentric sunlit lime-parchment ripples at `0.0 / 0.55 / 1.10 s`, soft seam glow, mortar dust sifting from keystone via `GroundFX.Sift`, stirring Chalk-Moths, stamping `THE LISTENING STONE`, respecting `LiveClock` & `ReducedMotion`). Quiet hand-inked Cormorant `E` cues breathe above Ishia's head only when grounded/still beside each landmark.
  - **Unified living reactions (`SeismicEmpowerment.cs`, `KilnSwifts.cs`, `CommaCat.cs`, `ChalkMoths.cs`, `HomeArch.cs`)**: Beat 1 of a Giant's laugh now startles `KilnSwifts` out of the kiln flues and wakes `Comma` after a 0.25 s feline beat (`WokenByTremor`, never conflated with `WokenByChildren`); web & desktop Controls leaves (`OptionsLedger.cs`, `webgl_living.html`) updated with `Look, read (E · X)` and `Field Ledger (L · Tab)` with in-game `Tab` focus guard.
- **Gates & tests (raw)**:
  - Unity compile: `0` errors. EditMode (GUI editor): `120/120` PASSED (`0` failed, `0` skipped; includes `FontCoverageTests` and new `ScarfKnotOutsideBodyCirclesNeverKinksOrStretches`).
  - PlayMode (`LiveStreetTests`, GUI editor): `8` PASSED (`SeismicLaughStartlesKilnSwiftsAndWakesComma`, `HighParapetRoundTripKeepsDisabledOccludersAndFlightPigeonsOff`, `StreetInspectionAtWalledUpArchResonatesAndOpensFieldLedger`, `EveryWorkingChimneySmokes`, `WTakesThemHomeThroughTheLaundryArchAndSBringsThemBack`, `EveryLiveTextIsSetInTheGamesOwnFonts`, `TheStreetLivesInIdleAndThePauseHoldsItAll`, `ThePlaceCardIsDrawnOnArrivalAndNotBetween`). `2` FAILED on the known Unity GUI-editor `InputTestFixture` paranoid read-value-caching error (`Cached unprocessed value unexpectedly became outdated` after queued `Press/Release`, not silenced): `CommaSleepsAndWakesWhenAChildStopsBesideHer` and `ChalkMothsSettleAtStillBootsAndScatterOnTheFirstStep`. Remaining `LiveStreetTests` not run this session. Legacy `SunlitMargin` PlayMode tests: legacy-only, not run.
  - `node tools/web/tier_check.mjs`: all passed. Web font coverage (`webgl_site.py`): OK.
  - `border_clip_audit.py`: `223` assets, `11,109` frames, `223` pass, `0` FAIL (`13` tagged edges, `17` within 1 px).
  - `book_integrity.py`: `17` OK (including `comma` 377 frames / 0 mismatches and `giant_TA` 0 mismatches); `3` pre-existing `pigeons_*` ink-record mismatches untouched.
  - Audio files modified/added/deleted: `0`. Empty catches added: `0`. Weakened tests: `0`.
- **Live deployment & production verification**:
  - Deployed `c0cc2f68` to `https://ochrebound.ibrahimsultan.com (historically workers.dev preview)`: Workers Version ID **`f275feb8-cf31-46b5-8d32-bba910b12eee`** (previous live rollback: `b2c2499d`). Site: 93 files, 476.3 MB, largest 25.4 MB, 25 giant clips.
  - `prod_sweep.sh`: `92/92` files returned HTTP `200` with exact byte counts (`/index.html` -> `307 /`).
  - Live real-GPU Windows Chrome (`prod_f275`): `ambitious_check.js` (`controls_ui`, `comma_scarf`, `kiln_ridge`, `arch_ledger`): `0` console errors, `0` failed requests; `parapet_check.js`: `0` console errors, `0` failed requests; `living_check.js` first run hit one transient cold-propagation HTTP `500` on `wasm.unityweb` (immediately verified `200` 3/3 via `curl`), re-run `flow2` passed end-to-end (`game_in: 73.0 s`, `0` console errors, `0` failed requests). All live screenshots visually inspected at 1:1. Local `music_handoff.js` verified clean audio start. Windows exe not rebuilt (web release only).

## Session 773c4ee6 (1 Dec 2026, ~15:58 UTC): deep polish, engine hardening, ambience elevation & creative freedoms (`30e8f272`, `712dae09`, Workers `f609f1ba`)

Senior-level polish, structural hardening, ambience elevation, and canon-faithful creative expansion across both the web layer (`tools/web/webgl_living.html`, `tools/web/menu/tiers.js`) and the live Unity street (`HeroFrame_OldQuarter.unity` / `WebGLLiving`), verified at 1:1 in real GPU Windows Chrome and deployed live.

- **Zero breakage, seams, tearing & web stability**:
  - Ultrawide 21:9 left-edge seam eliminated (`ParallaxLayer.EnsureUltrawideLeftBackstop` mirroring leftmost panels of `L1`/`L2`; verified on `2560x1080` at `x = 1.0`).
  - Gaussian shadow penumbra blur restored (`OchreShadowCoverage.shader`: moved `_BlurStep` out of `UnityPerMaterial` so URP SRP Batcher no longer zeroes it), dapple leaf shade moved from Panel 4's valley vista onto the Door's fig (`OchreShadowSystem.cs`), airborne `PerchedBird`s and occluded `HomeArch` children excluded from shadows, and hearth shadow alpha tied to `own`.
  - Web layer (`webgl_living.html`, `tiers.js`): `T.resolve()` 1:1 `CoolLaptop` parity with C# `TierResolver.Resolve`, separated `#ledger .sheet` border from inner `.sheet-scroll` (zero sliced borders at 130% UI scale), stopped 9+ idle compositor animations/RAF loops (`#gold`/`#f0` hidden after fade, `padLoop` paused during play/hidden tabs), revoked WebGL Blob URLs after `createUnityInstance()` (~350 MB RAM freed), skipped unused `loadBleed()` download on skipped teaser, added retry+backoff+rollback to `fetchCached()`, and bridged `PageBlur`/`PageDpr` to `"Ochrebound Governor"`.
- **Core engine & game-feel hardening**:
  - Movement & traversal: crisp directional jump-out-of-turn (`MovementModel.cs`), swept `KeepClearOf` pushback & clamped `LateUpdate` dt (`PlatformerController.cs`), removed High Parapet invisible wall & final descent 15 cm pop (`DepthClimbPath.cs`), grounded street `GroundAt()` resolution (`HomeArch.cs`), `Companion` draw-override & blocked-input guards, `CharacterAnimationDriver` teleport/flip-pop/walk-stop fixes, `GroundShadow` execution order `-35` (after animation driver `-40`).
  - Determinism, input safety & hygiene: monotonic outlier-clamped `LiveClock`, paused `GiantActor`/`PigeonFlock`/`CinemaPrintFeature` grain & dread freezing, `InputGuard`/`PlayerInput2D`/`GameControls` focus-reset & rebind cleanup, `PerformanceGovernor.Budget()` whole-refresh swap-interval pacing (fixes 60 Hz WebGL `Laptop Cool` false-Eco demotion), allocation-free `GameSettings.SameAs()`, `OptionsLedger`/`FieldLedger` width caching & `Dispose()`, smooth sepia-to-color dissolve on `MenuRoot.Resume()`, clean full-bleed `Postcard` `cam.rect` reset + feathered vellum `Postcard.Whisper`.
- **Ambience & environmental cohesion**:
  - Full 64 m directional normal-mapped sunlight (`SceneLighting.cs` tracking `Camera.main` with `"Key (afternoon sun, upper left)"`) and sun-side rim tracking on BOTH Ishia (`Hero rim`) and Kai (`Kai rim`), plus organic coordinated hearth warmth on `"The Door's warmth"`, `"Forge fire"`, and `"Oven fire"`.
  - Cohesive wind & shader physics: `GlobalWindField` + `WindService` unified air honoring `Basin Wind` & `ReducedMotion` with pause upload skip; mirrored-sprite wind/parting fixes in `WindSway.hlsl` & `GrassPart.hlsl`; `GroundFX` / `NatureFX` / `GrassField` / `PaperScraps` / `SmoothPageDrift` / `SkyDrift` determinism, bounds & density fixes.
- **Creative freedoms added (canon-faithful, zero HUD clutter, 0 audio files changed)**:
  - **Hour of the Quarter (`H` / Display & Sound → Hour of Day)**: smooth optical transitions across `Golden Afternoon` (exact authored bible), `Early Morning`, `Amber Dusk`, and `Silver Overcast` driving URP 2D lights, directional key & rim azimuths, shadow skew/penumbra/cool-hot tints, `LightShaft` tint/angle/strength, `WorldLit` distant valley haze, hearth glow, and highlight-pinned `CinemaPrint` stock balance.
  - **Basin Wind (Display & Sound → Basin Wind)**: `Still`, `Gentle`, `Brisk`, and `Mountain Gusts` smoothly scaling unified cloth, foliage, leaves, dapple, smoke, and paper-scrap wind.
  - **Contemplative Rest & Gaze (`R`) & Beckon (`C`) (`StreetExpression.cs`)**: hand-drawn `turn_away -> back_idle` sibling rest with gentle `CameraBreath` push-in & faster `ChalkMoths` boot-settling, plus `C` expressive calls (`i_sky`/`p_point`, `k_scan`/`p_follow`) waking Comma, lifting pigeons/birds/swifts, and stirring Chalk-Moths.
  - **Painter's Frame / Viewfinder Mode (`V` or Pause → `Frame a Postcard`, `ViewfinderMode.cs`)**: tapered `Ink.Hairline()` corner brackets, optional rule-of-thirds guides (`G`), bounds-clamped pan (`WASD`/Arrows) & inward zoom (`Q`/`E`/scroll, `0.74x..1.0x`), world freeze (`Space`) with live 2.5D parallax & live `H` Hour-of-Day shifting while frozen, overlay hide (`F`/`Tab`), and clean full-bleed Postcard capture (`P`/`Enter`).
- **Verification & live deploy**:
  - Unity compile: `0` errors; existing EditMode suite: `120/120` PASSED (`0` failed, including `FontCoverageTests`); `tier_check.mjs` all passed; `webgl_site.py check_font_coverage` OK; `0` audio files touched.
  - Deployed `712dae09` to `https://ochrebound.ibrahimsultan.com (historically workers.dev preview)`: Workers Version ID **`f609f1ba-33f1-4aab-a898-540cd1750b02`** (loader `2f29bf3bd707235d66f320c323e88aab.loader.js`; previous live rollback: `f275feb8-cf31-46b5-8d32-bba910b12eee`).
  - `prod_sweep.sh`: 92/92 assets verified HTTP `200` exact bytes (`menu/apple-touch-icon.png` re-verified `200 5364` 3/3 after concurrent Chrome download).
  - Live real-GPU Windows Chrome (`prod_shots`): `0` console errors, `0` failed requests; 1:1 visual inspection confirmed web Title/Options, all 4 Sun Hours, Rest (`R`), Beckon (`C`), Viewfinder (`V`/`G`/`Space`/`H`), elevated lintel `E` cues, Pause (`Frame a Postcard`), in-game Options Display/Controls, and continuous 21:9 ultrawide left edge. Windows exe not rebuilt (web release).

## Session 773c4ee6 (1 Dec 2026, ~17:52 UTC): final launch-lock pass + bespoke Blender painterly 3D props (`9e40a14b` -> `2bf790d1`, Workers `fc11c072`)

Final launch-lock closing pass plus bespoke Blender 5.2.2 LTS painterly 3D world props on `feat/painterly-2d-ambience`, verified at 1:1 in real GPU Windows Chrome and deployed live to `https://ochrebound.ibrahimsultan.com (historically workers.dev preview)`.

- **Hybrid 2D/3D Realism (zero URP 2D Normal RT pre-pass, < 0.5 MB total added compressed media)**:
  - **Shader-local architectural relief & localized convective heat shimmer (`WorldLit.shader`, `SceneLighting.cs`, `PerformanceGovernor.cs`)**: screen-space height-derived stone/brick/cobble relief raking with active `H` solar azimuth and Door/Forge/Oven hearths (plaster stays matte; Eco tier bypasses cleanly), plus Voronoi heat shimmer rising strictly above Forge & Oven fires (auto-off on Eco & Reduced Motion).
  - **True 2.5D foreground bokeh depth framing (`StreetAtmosphere.cs`, `Resources/Atmosphere/fg_*.png`, 211 KB total)**: three edge-pinned `>1.0x` parallax (`Factor -0.22`) optical-bokeh silhouettes derived directly from Ochrebound's hand-painted `Art/HeroFrame/Panel2/` brushwork (browser-use to external external review/Flow hit WSL Chrome DevToolsActivePort unavailability, cleanly following the Non-Blocking Asset Rule), anchored dynamically to live camera borders with zero overlap on Ishia, Kai, Giants, stair footing, or `E` cues across 16:9 and 21:9.
  - **One living distant atmospheric plate & grounded micro-phenomena (`OchreMicroFX.shader`, `StreetAtmosphere.cs`, `FootstepSurfaceFX.cs`, `GroundFX.cs`)**: one Kharuvethal aqueduct valley mist veil (`Factor 0.72`, `sortingOrder -74`, `LiveClock`-synced, static fallback on Eco/Reduced Motion); wet flagstone puddle beside Old Kiln Square's well (`x = 33.10`) mirroring the active `H` sky tint with concentric footstep ripples; and 6 invisible surface zones (stone, stairs, grass, hollow wood, damp cobbles, chalk).
  - **Bespoke Blender 5.2.2 LTS painterly 3D world props (`OchrePainterly3D.shader`, `StreetProps3D.cs`, `Resources/Models3D/*.obj` + `ochre_props3d_atlas.png`, +128 KB compressed in WebGL)**: 6 bespoke sculpted 3D prop families (16 instances, 27 renderers, 7 wind-kinetic) spanning all four districts: spun-lathe terracotta & ochre-teal glazed amphora clusters, swinging wrought-iron & honey-amber glass street lanterns (wind pendulum + Giant tremor spring + dusk bloom), rotating antique brass roofline weathervanes, carved limestone kiln-seal milestones, forged iron tripod kiln ember braziers, and hanging terracotta & brass wind-chimes. Rendered single-pass in URP 2D (`LightMode = Universal2D`, `ZWrite On`, `z = +1.55`, `sortingOrder = 6`, raycast-grounded with warm-umber contact shadows, real 3D `H` sun + Forge/Oven hearth lighting, hand-inked contours, auto-hidden on `VistaOverlookZone.OnParapet`).
- **Reactive real-time audio mixing (0 audio asset files touched)**:
  - Native Web Audio thread atmospheric bed & surface foley (`OchreAudio.jslib`, `WorldSoundscape.cs`) answering `Basin Wind`, `Hour of the Quarter` (`H`), nearby hearths, and 6 footstep surfaces; smooth `StreetMusic.cs` warm low-pass intimacy filter (`2850 Hz`) during Contemplative Rest (`R`) and Viewfinder Freeze (`V` + `Space`) vs `720 Hz` on Pause.
- **Quiet sibling chemistry, tremor beat, Margin Stamp & launch protection**:
  - Natural side-by-side Kai pacing (`Companion.cs`, strictly `>= Contact + 0.12 m`), grounded horizon glances & beats on `SeismicEmpowerment.TremorRolled` and swifts (`CharacterAwareness.cs`, `SiblingDirector.cs`), Viewfinder `M` Margin Stamp toggle with museum parchment mat & `"Place · Hour"` italic caption (`ViewfinderMode.cs`, `Postcard.cs`, `PlaceLedger.cs`), quiet Pause parchment footnote (`MenuRoot.cs`) + full Viewfinder key docs (`OptionsLedger.cs`, `webgl_living.html`), and fast Mobile / X-Link Landing Protection (`webgl_living.html`: framed `og-card.jpg` card + `Copy link` + `Try anyway` downloading **0 bytes** of WebGL on touch/mobile viewports).
- **Verification & live deploy**:
  - Unity compile: `0` errors, `0` shader errors/warnings; EditMode: `120/120` PASSED (`FontCoverageTests` included); `tier_check.mjs` all passed; `webgl_site.py check_font_coverage` OK; `0` audio files touched.
  - Deployed `2bf790d1` to `https://ochrebound.ibrahimsultan.com (historically workers.dev preview)`: Workers Version ID **`fc11c072-03a2-437a-8b10-9cb358f2eb5a`** (loader `46b6ae5692f6eb5c7b902eadc6720b6c.loader.js`; previous rollbacks: `9da65ef9`, `f609f1ba`). Site: 93 files, 476.6 MB, largest 25.4 MB.
  - `prod_sweep.sh`: `92/92` files returned HTTP `200` with exact byte counts (`/index.html` -> `307 /`).
  - Live real-GPU Windows Chrome (`web_3d2/prod_shots` + local `web_launch2/shots` & `web_3d2/shots`): `0` console errors, `0` failed requests, `0` mobile WebGL requests (`welcomeVisible`, `previewLoaded`, `hasCopy`, `hasTryAnyway` all `true`), exact Web Audio low-pass targets (`20000 Hz` normal, `2851 Hz` rest/frozen, `720 Hz` pause), and 1:1 visual sign-off across all 4 districts, all 4 `H` moods, puddle sky reflections, Viewfinder Margin Stamp, Pause footnote, High Parapet, 21:9 ultrawide, and all 16 3D props. Windows exe not rebuilt (web release).
