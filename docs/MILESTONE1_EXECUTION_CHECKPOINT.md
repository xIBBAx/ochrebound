# Milestone 1: execution checkpoint (resume from here)

> **Historical Milestone Log (22 to 23 Nov 2026):** Preserved for historical traceability. Current production runs at `https://ochrebound.ibrahimsultan.com/` (see [docs/README.md](README.md)).


Branch `m1/repair-m1`. The owner's directive of 22 Nov ("Final production, storage recovery & Milestone 1 completion")
is in force. **Story boundary:** the game ends when the First Pillar Pillar door opens. Nothing beyond it.

## Done and verified
- **Storage.** D: went from 15.0 GB to 120.9 GB free; Cloudflare `ochrebound-cine-refs` is deleted
  (docs/STORAGE_CLEANUP_2026-11-22.md). WSL caches were cleaned (−16 GB inside the disk). C: still needs the owner to
  compact the .vhdx.
- **Videos.** All 13 generated videos are inventoried, hashed and decode-checked, each with a role
  (`cinematic/edit/VIDEO_USAGE_MANIFEST.json`). The masters stay untouched in `<workspace-root>`. Inserts B to E were never
  generated, so they are rebuilt locally.
- **Earlier work.** EditMode 82/82, PlayMode 17/17, motion gate 104/104 and dye QA 158/158 passed before the meadow
  revamp. Re-run them after the current changes.

## Done and verified since (22 Nov, later)
- **The edit and its sound.** `tools/cinematic/assemble.py` and `mix_opening.py` produce the 90.3 s opening, both
  mornings and the two other takes, now in `unity/Ochrebound/Assets/StreamingAssets/Cinematics`. Mix: -20 LUFS,
  -2.3 dBTP (earshot). Every distinct video has a player-reachable use (catalog test).
- **The game.** The Meadow Light world is exported (375 tiles, 851 .meta untouched). The films are in the game:
  `FilmPlayer` (first run, the chosen one's morning, Recollections on the pause menu). The threshold ending is at the
  First Pillar door (`ThresholdEnding`).
- **Tests.** EditMode 86/86 and PlayMode 19/19 (threshold, films, flow).
- **The real Windows build** (`unity/Ochrebound/Builds/Windows`):
  - The first-run flow plays: title, opening film, skip, choice, Ishia's morning, The Unchecked Page, play
    (`captures/repair/after/win_first_run/first_run.mp4`).
  - The threshold works: door opens, card, keep walking (`captures/repair/after/win_threshold/threshold.mp4`).
- **A bug found and fixed in the build.** The game went silent after any film, because pausing the AudioListener while
  a VideoPlayer was playing left Windows audio at digital zero. Films now duck the game's buses (`AudioBus.FilmDuck`).
  Re-verified: sound runs continuously, -19 to -26 dBFS.

## In progress, in this order
1. The cinematic edit (`tools/cinematic/assemble.py`) into `cinematic/edit/out/`: prologue master, Ishia branch, Kai
   branch, archive clips, all 1280x720 H.264.
2. Sound for the edit: real CC0 recordings, no dialogue.
3. Unity: the prologue video player (first run, skip, replay); the branch film after the choice; Recollections
   (archive) on the title and pause menus; WebGL streaming from StreamingAssets.
4. The door endpoint: the First Pillar Pillar door opens, the camera holds, fade to the end card (return to title /
   replay / resume before the door). Nothing is shown beyond the door.
5. The meadow world export into Unity:
   `world_export.py --src frames_meadow --keep-meta --look meadow`. Never run it without `--keep-meta`.
6. Remaining Milestone 1 work: commit the uncommitted Unity changes (meadow light, ambience bed, -ochre-spawn, the
   prologue), then setup, tests, Windows and WebGL builds, the browser plans, perf, type, copy and opening checks, and
   the ledger and report.

## Uncommitted work at this checkpoint
`git status`: Unity Art/Prologue planes, SoundBank, wind beds, UncheckedPage.playable, SelectSceneBuilder,
CharacterSelect, CharacterSpawner, the scenes, audio/MANIFEST.json (now with the meadow bed), dye_report.json; plus
tools/art/paint.py, world_export.py and world_repaint.sh, art/spec/style.json, and Editor/WorldBuilder.cs,
AmbienceDirector.cs and AudioBankBuilder.cs (Meadow Light). Commit them after a passing setup and test run.


## Meadow Light world pass (owner's master steer, 22 Nov, latest; Ishia and Kai frozen; no test suites)
- **Done in e0e69e3:** wide lens 4.2 m; SpriteHaze value stack; reference sky gradient; CC0 clouds; WorldFx (shafts,
  motes, ribbons, birds); worker breathing/settle.
- **In flight (Blender pipeline):** raking sun + sky bounce (`render_world.py`), periwinkle world shadows
  (`style.json world_shadow_tint`, `paint.py`), tiered citadels + dense far town + spires, Presshouse masonry and
  counter, bridge piers/trusses/abutments, Drafting Tower masonry/windows/braced balconies, carved serif motto, grass
  and wildflower tufts (props), awnings/sheets as wind props, folded banners, foreground balustrades and boughs, worker
  garb in story colours with doubled in-betweens. Render chain: `<web-build-dir>/render_all.sh` then
  `render_tail.sh` (fore + props from the rebuilt .blend, then `world_repaint.sh frames_meadow2`).
- **Unity side ready:** `Ochrebound/SpriteLitWind` (URP Sprite-Lit base + sway, global `_OchreWind` from WindService),
  wind props placed by name (`prop_wind_grass_*`, `_cloth_*`, `_paper_*`), banners/cloths on the wind, Orrin's counter,
  far/mid CamYRef 3.2, refined shafts behind the street, market murmur, wind fuller with height.
- **Next:** `world_export.py --src frames_meadow2 --keep-meta --look meadow`, prune stale tiles, WorldBuilder.Build in the
  live editor (`<tools-dir>/um.sh`), full-route panorama (`um/pano.cs`), fix, Windows + WebGL builds,
  commit, push, merge, deploy (`wrangler deploy --name ochrebound --assets .` from <web-build-dir>/dist).


## Painterly 2D environment revamp (owner's PDF, 22 Nov 16:24; done 23 Nov in session 336b63a4)
The owner's last order in the exhausted session was `Ochrebound Painterly 2D Environment Revamp.pdf`. It
supersedes the cobalt / chalk-white specifics of Meadow Light. The method and the plane table are in
docs/PAINTERLY_PIPELINE.md.

- **Lighting bible:** `art/spec/world/lighting_bible.json`, read by the painters, the Blender sun and `SceneLighting`.
- **2D planes:** `tools/art/plane_painter.py sky far mid fore lut`. Preview them without Unity with
  `tools/art/plane_preview.py OUT.png X,X [--grey]`.
- **Blender planes:** near, play and props, re-rendered with the bible's sun and random ashlar walls, then painted
  unlit with sun masks: `world_repaint.sh frames_painterly`, then
  `world_export.py --src frames_painterly --keep-meta --look painterly --layers near,play,props --no-sky` (also re-cuts
  the First Pillar door leaves).
- **Living actors:** `tools/art/figure_painter.py`, then `CutoutRig`, `Townsfolk`, `RooftopRunner`, `GiantStride` and
  `CameraNudge`, built by `WorldLife`. The colossus's footfall is `audio giant_step` (CC0 fs-191657).
- **Unity:** `WorldLit`, `GiantHaze`, `SceneLighting`, `WorldPainterly`; blend styles 2 (sun, mask R) and 3 (rim,
  mask G) are enforced by `ProjectSetup`.
- **Live-editor stills:** `<tools-dir>/um/shot2.cs`. It sets the parallax transforms explicitly; editor
  `SendMessage` to `LateUpdate` was not reliable.

## Next concrete action
1. The WebGL candidate (sync to `<web-build-dir>/Ochrebound`, build, `webgl_site.py`), then headed Chrome with
   `web_play.js`: films (autoplay after the first key), Recollections, the threshold, crouch, save, reopen.
2. Perf (`-ochre-perf`), type audit, copy audit, opening_check, release_check.
3. The remaining motion items and the audit-ID ledger (docs/MILESTONE_1_EXECUTION_STATUS.md), then the final report.
