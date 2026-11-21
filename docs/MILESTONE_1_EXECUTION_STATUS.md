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
| 3 | Wall-contact animation | Not started | known: running into a wall cuts to idle |
| 4 | Character select, wardrobe, dye QA | Not started | |
| 5 | Typography overhaul | Not started | |
| 6 | CinematicDirector + "The Unchecked Page" | Not started | |
| 7 | World evolution, economy, ledger saves | Not started | ProgressionTests exist (in the 37) |
| 8 | Final playtest, audit, profiling, delivery | Not started | |

## Commits on m1/unity66

- `bfd046d` Open the project in Unity 6.6 and add the Unity-MCP bridge

## Known defects / blockers

- Quaternius UAL download is browser-only (reference comparison optional).

## Resume here

WS1 and WS2 are complete (`538c26e`). Current: WS3 wall contact. Plan:
1. Geometry: box 0.42 m wide, so the wall plane is +0.21 m (screen) from the sprite pivot. Palms must land at
   ~0.205 m, fingertips never beyond 0.215 m. Ishia: shoulders z 0.99, screen x +0.03 (near) / -0.11 (far), arm 0.279 m;
   Kai: shoulders z 1.18, x -0.04 / -0.19, arm 0.403 m. The far palm needs a torso lean + turn toward the wall.
2. `tools/anim/wall.py`: clips `wall_bump` (contact > absorb > brace, ~0.35 s), `wall_push` (loop, slow pressure
   and breath), `wall_release` (~0.25 s to idle stance); feet planted, no travel. Arm angles solved in Blender by
   `tools/anim/wall_fit.py` (grid search: palm centre at x 0.205, fingertips <= 0.215) -> `art/build/<id>/qa/wall_arms.json`.
3. Core `WallContactModel` (engine-free, EditMode-tested): None > Bump (hit at speed) / Push (slow approach) >
   Release (input off or reversed) > None; only when the obstacle reaches chest height (raycast), never on low steps.
4. Driver plays the clips; render/paint/pack both characters (`tools/art/char_pipeline.sh <id> wall_bump,wall_push,wall_release`);
   motion gate gains wall checks (palm on the plane, no pass-through, planted feet still).
