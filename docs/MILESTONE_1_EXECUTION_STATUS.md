# Milestone 1: execution status

The resumable ledger for Milestone 1. Read this first in a new session. Every "done" line names its evidence.
Work order (owner, 21 Nov): one workstream at a time, each finished and verified before the next.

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
| 1 | Sunlit Margin world | In progress | 20 Nov art rejected on review (repeated gable houses, Dutch windmills, flat slabs; moved aside to `art/build/world_v1_rejected_2026-11-21`, not deleted). New kit `tools/blender/margin_kit.py` (flat-roofed houses, badgir, mashrabiya, domes, stratified cliffs, olive/cypress/palm, asbad, hanji glasshouses, a scriptorium Copyhouse, silhouette townspeople) wired into `build_world.py`; whole-level previews checked (`tools/qa/world_preview.py`). Full six-layer render + paint running. Audio: CC0 Freesound sourcing (`tools/audio/source_freesound.py`), earshot rank/find/realness trimming (`tools/audio/trim_sounds.py`, provenance `audio/MANIFEST.json`); runtime `SoundBank`/`FoleyPlayer`/`AmbienceDirector`; town life `RhythmicProp` (Orrin's press, Hesper's mallet, Comma's tail) + `SunbeamSweep`. Pending: export, scene build, capture, review. |
| 2 | Three Pillar exteriors + clues | Not started | |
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
