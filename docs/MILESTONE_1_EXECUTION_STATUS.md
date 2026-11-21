# Milestone 1: execution status

The resumable ledger for Milestone 1. Read this first in a new session. Every "done" line names its evidence.
Work order (owner, 21 Nov): one workstream at a time, each finished and verified before the next.
**No recordings (owner, 21 Nov):** no videos, gameplay captures, playtest recordings or audio recordings. Verification
is by compile, Windows build, EditMode tests and capture-free numeric gates (motion gate on dumped curves, camera
focus tests). Earlier captures in `captures/` predate this order.

Branch: `m1/unity66` (from `main` at `db690f9`; that baseline is tagged `baseline-unity63`).

## Part 0: environment

| Item | Status | Evidence |
|---|---|---|
| Unity 6.6 (6000.6.10f1) migration | **Done, verified** | Commit `bfd046d` (editor-made changes, reviewable alone). Batch setup + build OK (231 MB). EditMode 37/37 (batch and in the live Editor via MCP). Camera gate 4/4 for both characters; motion gate 76/76 incl. runtime drift from 6.6 captures (`captures/camtest*`). The 6.3 and 6.6 builds render the spawn frame pixel-identically (mean abs diff 0.0). |
| Resolved packages | Recorded | Cinemachine 6.6.0 and Timeline 6.6.0 (editor-versioned in 6.6; `Unity.Cinemachine` namespace unchanged), URP 17.6.0, Sprite Shape 16.0.0, Test Framework 1.8.0, uGUI 2.6.0, Input System 1.20.1, Unity-MCP 1.13.0. |
| Unity-MCP from this session | **Verified by real calls** | This RC session started in `/mnt/d`, so the project-scoped `.mcp.json` was not loaded as tools. `tools/mcp/unity_mcp.py` speaks MCP over HTTP to the same server: `list_engine_instances` matched `unity:Ochrebound`, `script-execute` returned Unity 6000.6.10f1 + loaded Ochrebound assemblies, `tests-run` EditMode 37/37. Token is read at run time, never printed; `.mcp.json` is git-ignored. |
| Editor coordination | Rule | Never run `tools/unity.sh` while an interactive Editor has the project open. Close the Editor first (MCP: `EditorApplication.Exit` via script-execute). |
| Windows computer use | Available | `D:\ochrebound-tools\wcu-venv` (windows-computer-use-mcp, `mcp<2`), driven by `tools/qa/playtest.py`; registered as MCP server for sessions started in `/mnt/d`. Owner granted full computer-use permission (21 Nov). |

## Workstreams

| # | Workstream | Status | Evidence / notes |
|---|---|---|---|
| 1 | Sunlit Margin world | **Done** (corrected after sign-off) | Final art: far 94, mid 58, near 61, play 65, fore 15 tiles + 17 props, exported (`world_art.json` matches files). Unity 6.6: setup clean, EditMode 37/37, Windows build OK (847 MB: world textures, to optimise in WS8). Scene verified by content: five parallax layers, CM_Gameplay_Wide + CM_Pillar_Claude + bounds, Orrin + press lever, Hesper + mallet, Comma's tail + sunbeam, footstep dust, water wheel, ambience places with their sound categories. Composition checked by numbers (near roofs below the frame's upper third except rare setbacks; fore plants >= 0.25 m below every walking line). Correction (found after first sign-off): far/mid art was modelled at play-plane size and height, so with vertical parallax the Copyhouse and far town sat above the frame for the whole level. Layers now get a perspective scale and offset (`ParallaxLayer.Fit`: s = ((1-f) x camera travel + view width) / art width): far 0.259, mid 0.494, mipmapped; the Copyhouse (window at 4.0 m above the street) looms over the market and slides behind the town by the bridge; the smooth page drifts from its real window. Build 898 MB. |
| 2 | Three Pillar exteriors + clues | **Done** | OpenCode Pillar redesigned as an open timber-framed tower on a stepped plinth (paper panels, lattice, belvedere) against Claude's round copper rotunda and Codex's octagonal teal spire. Codex door: dark lancet + `prop_codex_shutter` (slatted iron leaves); OpenCode: `prop_opencode_grille`; both shudder and creak on approach (`PillarDoor`: metal / timber, real CC0 recordings), never open, no unlock path. Claude door: two ochre thumbprints (large + small) on the frame; authored camera zone and honest notice (from WS1). Clues: thumbprint pair on the first bridge post + singles; legible `UNCHECKED · NO PRINT` stamp; chalk outlines of future buildings (Kargah Row, Pillar terrace) with Ishia/Kai lines; Hesper's ticks, Comma, Copyhouse pages, scaffolds already in. Brand conditions + provenance in `docs/ASSET_LICENSES.md`; Pillars and clues documented in `docs/WORLD_DESIGN.md`. Play tiles over x 84-104 re-rendered only (`RERENDER_X` keeps tile numbering). Verified: setup clean, EditMode 37/37, build OK, scene content checked. |
| 3 | Wall-contact animation | **Done** | Both characters: `wall_bump` (contact, absorb, brace), `wall_push` (sustained, breathing), `wall_release` (hands pulled back off the wall, arms lowered bent, back foot takes a lifted step; front foot already in the idle stance). `WallContactModel` (Core): bump on a chest-high wall hit at speed, push on slow arrival, release on letting go/turning away; never airborne, never on low steps (4 EditMode tests). Arms solved per drawn frame in Blender (`tools/anim/wall_fit.py`, `wall.py`): palm on the wall plane (0.21 m), hand flat, nothing past it. Motion gate 98/98 incl. `wall_no_pass_through` (wrist and fingertips <= 0.214 m in every wall drawing), `wall_palms_touch`, `wall_feet_planted` (0.0 px). Kai composed (upright, slower release). EditMode 41/41, build OK. |
| 4 | Character select, wardrobe, dye QA | **Done** | **Atelier**: one engine-free model (`AtelierModel`: rows per slot with honest status: worn / yours / affordable / too dear / needs a Proof-Seal) behind two doors: the Atelier slip in character select (W / Tab / pad North on the focused candidate; the model walks, runs, crouch-walks and wall-pushes through the colour) and the dyer's stall in the Paper Market (x 6.3; interact, movement pauses). Try-on is live; Confirm records `ItemPurchased` + `ItemEquipped` through the ledger, refusals show the rule's reason. **Dyes were never wired before WS4** (no `DyeApplier`, characters on the plain lit material): now `CharacterDye` material + `DyeApplier` on every character sprite (select x2, Gate Room, Sunlit Margin), verified in the serialized scenes. **Found and fixed by measurement**: (1) Ishia's idle and skid (33 drawings) had no class masks, so a dye vanished whenever she stood still or skidded: repainted with masks (`tools/art/repaint.sh`, no re-render); (2) the per-channel multiply could not reach the named colours (red scarf to indigo clamps at 4x and gave a muddy olive): replaced by an exact value-transfer dye; (3) ink lines were being dyed: the class page now carries ink coverage (RG16) and the formula re-dyes only the paint share; (4) point-sampled ids against trilinear colour would shimmer: 4-tap filtered dye edge; (5) `DyeApplier` and `AtelierStation` shared files with other classes, so Unity never serialized them: split. **Evidence** (no captures): `tools/qa/dye_check.py` 158/158 on every drawing of every shipped clip (320 drawings), every dye and every outfit: coverage 0 missing, leakage <= 0.44 %, fully inked pixels unchanged, line legibility never below the original, shading ratio 1.00-1.01, clipping <= 0.14 %, fidelity 0.2-0.8 dE / <= 1.2 deg to the named colour, distinct from originals 22-70 dE, outfit separation >= 14.5 dE. EditMode 48/48 (`AtelierTests` x3: starters worn, seal items locked however many Inkmarks, purchase + outfit survive save/reload; `DyeTests` x4: cloth at class colour becomes the dye exactly, painted value kept, ink never dyed, every dye is sold and slotted). Setup clean; Windows build OK (932 MB). |
| 5 | Typography overhaul | **Done** | **Fonts** (genuine upstream OFL files + licences, Fraunces/Literata removed): Cormorant Garamond v4.002 (display), Newsreader 16pt (text; evaluated against Cormorant and chosen by measurement: hairline 0.032 vs 0.016 em, x-height 0.43 vs 0.39), IBM Plex Sans 1.3.6 (UI), Amiri 1.003 (Arabic/Persian). `TypeBuilder`: static SDF atlases pre-filled with every character the game writes, real bold/italic weights, fallbacks Plex then Cormorant. **Arabic RTL shaping**: TMP has no complex-script shaper and presentation forms would lose Amiri's calligraphy (glyph overlap 0.01-0.6 vs HarfBuzz), so the place names are typeset offline by HarfBuzz + Amiri (`tools/art/arabic_plates.py`, `ar`/`fa`), one source `art/spec/world/places.json`; contact sheet checked once (still image): correct RTL order, joins, lam-alef ligature, Amiri stacked joins. **New**: place cards (seven places teach their names, script and meaning; first card names the town), `ScreenAnchor` (camera-held type stays put and in scale across lens and aspect), `InkPalette` (hierarchy by ink at full opacity: linear-light blending turned 0.85-alpha ink into 4.2:1). **Audit and gates (no captures)**: `TypographyAudit` (Unity batch) measures 132 texts in all scenes, incl. Atelier and inspect lines with real content for both characters; `type_check.py` 1437/1437: body height >= 18 px @1080 / 12 px @720 (XAG 101 PC floor; worst 18.4 / 12.2), hairline >= 0.5 px @720 (worst 0.51), contrast vs sampled backing (reading text worst 4.76:1, median 9.6:1; display worst 4.2:1 vs 3:1), no overflow, inside its paper, no collisions (621 pairs), on screen 4:3-21:9, every literal drawable, plates current. **Bugs found by the audit and fixed**: `slip.png` re-imported per use with a different pixels-per-unit, so the last import silently resized every earlier paper (the Claude door's notice was 4.2 x 1.8 m; the Margin Atelier's paper a 0.9 m strip behind a 3.4 m list): now one canonical import, every paper sized explicitly; floating labels unreadable over dark paintings (OpenCode grille 1.2:1): paper tabs. EditMode 48/48, setup clean, build OK (966 MB), dye QA still 158/158. |
| 6 | CinematicDirector + "The Unchecked Page" | Not started | |
| 7 | World evolution, economy, ledger saves | Not started | ProgressionTests exist (in the 37) |
| 8 | Final playtest, audit, profiling, delivery | Not started | |

## Commits on m1/unity66

- `bfd046d` Open the project in Unity 6.6 and add the Unity-MCP bridge
- `108d5df`, `6e9b09a`, `3c0e445` WS1; `65fa402` WS1 correction (perspective scale of distant layers)
- `538c26e` WS2; `f0da243`, `c929d70` WS3
- WS4: see `git log` ("WS4 done")

## Known defects / blockers

- Quaternius UAL download is browser-only (reference comparison optional).
- Correction to WS2 (found in WS5): the UNCHECKED stamp is a small decal (10.7 px body at 1080p), not legible on its
  own as WS2 claimed. It stays a decal (reported, exempt from the size floor), and the notice-board inspect lines
  now say it aloud for both characters ("Stamped UNCHECKED...").
- Correction to WS4 (found in WS5): the Atelier rows overflowed their slip by up to 1.4 m, and in character select the
  slip opened centred, under the candidates' cards, over the character trying the dye on. Fixed in WS5: slot headings
  plus one line per item (name left, status right), the slip drawn on top and opened beside the focused character,
  the world slip opened on the far half of the view; verified by the type gates (overflow, paper fit, collisions).
- Art note from the dye QA (drawn design, not a dye defect): Kai's original indigo coat sits only 2.8 L* above its
  own ink line and 8.3 dE from his hair, so his outline reads against the background, not against the coat. Candidate
  for the WS8 anti-slop audit (lift the coat's value a step); the dyes on offer all read better (line gap 11.8-22.6).

## Resume here

WS1-WS5 complete. Next: WS6: write docs/CINEMATIC_DIRECTION.md as the decision record (it exists as research; make it
the spec), build the reusable CinematicDirector (Timeline + Cinemachine, captions in Newsreader on a plate, hold-to-skip,
Reduced Motion, input lock and handback; `CinematicSession` in Core already exists, check its tests), and "The Unchecked
Page" opening (10-12 s) in the flow Title -> Character Select -> optional Atelier -> opening -> gameplay. Verify by
EditMode tests of the session/flow state machine and by numeric checks; no captures.
