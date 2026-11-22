# Storage cleanup, 22 Nov 2026 (owner-authorised)

## D: drive (where the project lives)

| | Free |
|---|---|
| Before | 15G (15042945024 bytes) |
| After | 113G (120906928128 bytes) |
| **Reclaimed** | **99G** |

Measured with `df -B1 /mnt/d` before and after.

### What was removed (all git-ignored build output or reproducible intermediates)

| What | Size | Why it was safe |
|---|---|---|
| `art/build/world_v1_rejected_2026-11-21`, `world_v2_staircase_cliffs`, `world_v3_tall_near`, `world_v4_pre_ws2` | about 80 GB | Render passes and painted frames of superseded or rejected world designs. Nothing in the repo references them, and no process was writing to them. |
| PNG frame dumps in `captures/{margin,gate1,gate2,gate2_kai,camtest,camtest_kai,select}` | about 16 GB | Each run already had its MP4 (`captures/margin.mp4` was encoded first). The telemetry CSV/JSON that the QA tools read are kept. |
| JPG screencast frames in `captures/repair/{before,after}/web_*/video` | about 2.8 GB | Encoded first to `screencast.mp4` at normal speed (frames.txt timing) in each run folder. |
| `art/build/prologue/passes` and `preview` | 1.9 GB | Intermediate EXR passes. The painted prologue planes are in Unity and `art/build/prologue/frames`; the films replace the prologue. |
| `art/build/world/passes/props_before_*` (two backups) and `frames_meadow_test` | 0.26 GB | Old backups and test output. |

### Kept on purpose

- **`art/build/world/passes` (about 51 GB).** The saved Cycles passes. They let the town be repainted in any palette in about an hour of CPU instead of hours of GPU re-rendering, and the Meadow Light look is still being polished. It is the next candidate if space is needed again.
- **`art/build/{ishia,kai}` (3.4 GB).** The character passes for repaints and dyes.
- **`/mnt/d/ochrebound-web` (6.9 GB).** The WebGL build copy of the Unity project, its Library, and the baseline efb0893 builds used for before/after evidence.
- **`unity/Ochrebound/Library`.** The working Unity cache.
- **Everything else:** every generated film and insert MP4, all source art, Tripo models, Blender files, scripts, docs and git history.

## Cloudflare

- **Deleted.** Only `ochrebound-seedance-refs` was deleted, with `wrangler pages project delete ochrebound-seedance-refs`, after all 13 hosted PNGs were verified locally by SHA-256 (`cinematic/seedance/{plates,refs}` and `pages_refs`) and nothing in the game or tools referenced the URLs.
- **Listings.** Before: ochrebound-seedance-refs, lampstill, ibrahim-sultan, jhanki. After: lampstill, ibrahim-sultan, jhanki.
- **Checked by fetching.** The old image URLs now answer HTTP 530 (no project behind them). lampstill, ibrahim-sultan and jhanki .pages.dev still answer 200.
- **Catbox.** The earlier anonymous uploads cannot be deleted: Catbox only deletes files that belong to an account's userhash, and these had none. They are not removed.

## WSL (its virtual disk is on C:, not D:)

- **The disk file.** WSL's disk is `C:\Users\<you>\AppData\Local\wsl\{fc36e752-5914-41eb-9f53-9a5ba718c5b5}\ext4.vhdx` (Ubuntu, WSL 3.0.5). It is a 204.8 GB file, while Linux uses only about 102 GB of it. C: is at 99% (5.5 GB free).
- **Cleaned inside Linux:**
  - npm cache (11 GB) and cached npx tools (2.4 GB);
  - pip (0.7 GB) and uv (2.3 GB).

  Linux used space went from 118.1 GB to 102.2 GB, about 16 GB.
- **Not touched:** other projects' caches and the earshot audio models.
- **Not done.** The space only returns to Windows when the .vhdx is compacted, and that needs WSL shut down, which ends this session. The steps are in the session report and below:

  ```
  # PowerShell as Administrator, after closing Claude Code:
  wsl --shutdown
  diskpart
    select vdisk file="C:\Users\<you>\AppData\Local\wsl\{fc36e752-5914-41eb-9f53-9a5ba718c5b5}\ext4.vhdx"
    attach vdisk readonly
    compact vdisk
    detach vdisk
    exit
  # optional, so it shrinks by itself from now on (WSL 2.x/3.x):
  wsl --manage Ubuntu --set-sparse true
  ```
