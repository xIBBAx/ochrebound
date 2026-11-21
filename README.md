# Ochrebound

A hand-animated 2D platform adventure. Two orphans, Ishia and Kai, find a way to talk to another world's
tools, learn them properly, and teach their town to build with what they understand.

*To the world, for the world.*

This repository is private and in Milestone 1: the characters, the movement, one living Stage 0 exterior,
and the foundations everything later stands on. Start with [docs/STORY.md](docs/STORY.md) for the world,
and [AGENTS.md](AGENTS.md) for how the pieces are built.

## Milestone 1, as delivered (21 Nov 2026, Unity 6.6)

The way in: Title, Character Select (Ishia or Kai, with the Atelier beside them to try dyes on), the opening
"The Unchecked Page", then the Sunlit Margin, a painted paper town with three Pillars (Claude's open, Codex's and
OpenCode's not yet), clues, place cards that teach the town's Arabic and Persian names, and a wardrobe paid for with
Inkmarks earned in the town. Gameplay is identical for both characters; personality lives in drawing and acting.

Everything is verified by measurement, not by eye or by recording:

| What | How it is checked | Result |
|---|---|---|
| Rules, saves, flow, cinema, dyes, Atelier | EditMode tests (`tools/unity.sh test edit`) | 74 / 74 |
| The opening in the real scene | PlayMode tests (`tools/unity.sh test play`) | 3 / 3 |
| Motion of every drawing | `tools/qa/motion_gate.py` on dumped curves | 98 / 98 |
| Every dye on every drawing and outfit | `tools/qa/dye_check.py` | 158 / 158 |
| Every text in every scene (size, contrast, fit, glyphs) | `tools/unity.sh typeaudit` + `tools/qa/type_check.py` | 1466 / 1466 |
| Painted edges along the opening's camera path | `tools/qa/opening_check.py` | pass |
| Dev-only hooks absent from the release build | `tools/qa/release_check.py` | pass |
| Every player-facing line (placeholders, stock phrases) | `tools/qa/copy_audit.py` | 128 lines, 0 findings |
| Frame time, GTX 1660 Ti + i7-10750H, 1080p, whole route | `Ochrebound.exe -ochre-script margin -ochre-perf FILE` | mean 2.81 ms, p99 5.38 ms, 0 frames over 16.7 ms |

The full record, with every workstream's evidence and the corrections made along the way, is
[docs/MILESTONE_1_EXECUTION_STATUS.md](docs/MILESTONE_1_EXECUTION_STATUS.md). A browser preview built from the same
files: `tools/web/build_preview.py`.

An independent personal project; not affiliated with or endorsed by Anthropic, OpenAI or Anomaly. Fonts are SIL OFL
1.1 (licences in `unity/Ochrebound/Assets/Ochrebound/Fonts`); sources and licences of every asset are in
[docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md).

