# Milestone 1: execution checkpoint (resume from here)

Branch `m1/repair-m1`. The owner's directive of 22 Nov ("Final production, storage recovery & Milestone 1 completion")
is in force. **Story boundary:** the game ends when the Claude Code Pillar door opens. Nothing beyond it.

## Done and verified
- **Storage.** D: went from 15.0 GB to 120.9 GB free; Cloudflare `ochrebound-seedance-refs` is deleted
  (docs/STORAGE_CLEANUP_2026-11-22.md). WSL caches were cleaned (−16 GB inside the disk). C: still needs the owner to
  compact the .vhdx.
- **Videos.** All 13 generated videos are inventoried, hashed and decode-checked, each with a role
  (`cinematic/edit/VIDEO_USAGE_MANIFEST.json`). The masters stay untouched in `/mnt/d`. Inserts B to E were never
  generated, so they are rebuilt locally.
- **Earlier work.** EditMode 82/82, PlayMode 17/17, motion gate 104/104 and dye QA 158/158 passed before the meadow
  revamp. Re-run them after the current changes.

## In progress, in this order
1. The cinematic edit (`tools/cinematic/assemble.py`) into `cinematic/edit/out/`: prologue master, Ishia branch, Kai
   branch, archive clips, all 1280x720 H.264.
2. Sound for the edit: real CC0 recordings, no dialogue.
3. Unity: the prologue video player (first run, skip, replay); the branch film after the choice; Recollections
   (archive) on the title and pause menus; WebGL streaming from StreamingAssets.
4. The door endpoint: the Claude Code Pillar door opens, the camera holds, fade to the end card (return to title /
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

## Next concrete action
Write `tools/cinematic/assemble.py` and render `cinematic/edit/out/prologue_master.mp4`.
