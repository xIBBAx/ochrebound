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
| 1 | Sunlit Margin world | In progress (checkpoint `108d5df`, pushed) | Kit + audio + town life committed. Render state: far/mid/play/fore final and painted (shader-banded rock); near being re-rendered with LOWER houses (the first in-game capture showed near houses filling the whole frame: no sky, no depth) and props with a clothed Hesper (she read as a black stick figure). Stale versions kept in `art/build/world_v2_staircase_cliffs/`, `art/build/world_v3_tall_near/`. Audio: 51 CC0 clips, 11 categories. |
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

## Resume here (WS1)

1. Wait for `art/build/world/passes/near/meta.json` and `frames/near` (70 tiles) and `frames/props` (17) to finish
   (`tools/art/world_pipeline.sh` logs in the session scratchpad; check counts with `ls art/build/world/frames/<L>`).
2. `~/.venvs/ochrebound/bin/python tools/art/world_export.py` (writes Unity `Art/World/` + `world_art.json`;
   remove stale layer folders there first if their tile counts disagree with `art/build/world/passes/<L>/tiles.json`).
3. `tools/unity.sh setup && tools/unity.sh build`, then `tools/unity.sh capture margin margin -ochre-character ishia`
   and `... margin margin_kai -ochre-character kai`; contact sheet + `tools/qa/montage.py`; camera_check.py on margin.
4. Review defects first: sky/cliffs/upper town visible above the near houses at gameplay scale; Hesper and Orrin
   read as people in shade; fore plants never cover the walking line; Comma's tail flick; dust restraint.
5. Commit the final world art (`unity/.../Art/World/`), update this ledger, then WS2.

Known blocker: live audio capture (WASAPI loopback) records silence on this machine; the Windows default output
is "Steam Streaming Speakers". Owner to confirm the playback device; sounds are verified offline with earshot.
