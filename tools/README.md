# Tools (`tools/`)

Build, art-pipeline, animation, web-packaging, and automated QA scripts for Ochrebound.

## Subdirectories

| Directory | Purpose | Key Entry Points |
| :--- | :--- | :--- |
| `tools/web/` | WebGL static shell (`webgl_living.html`), site packager, GPU tier parity, loader sandbox, boot performance benchmark, and `detect-gpu` benchmarks | `webgl_site.py`, `tier_check.mjs`, `loader_check.cjs`, [`bench/README.md`](web/bench/README.md), `menu/tiers.js`, `menu/acrobat.js` |
| `tools/qa/` | Automated checks for docs/media/links/meta, player copy, motion curves, dyes, typography, border clipping, and release builds | `docs_media_audit.py`, `copy_audit.py`, `motion_gate.py`, `dye_check.py`, `type_check.py`, `border_clip_audit.py`, `release_check.py` |
| `tools/art/` | Character paint/pack scripts, six-plane plate processing, `FacadeRelief` maps, isolated chroma-screen giant matting, night sky/moon textures, acrobat loader generation, and Arabic plates | `arabic_plates.py`, `paint.py`, `pack_unity.py`, `char_pipeline.sh`, `repaint.sh`, `facade_relief.py`, `giant_matte.py`, `arch_view.py`, `night_sky.py`, `night_moon.py`, `shadow_tricks.py`, `plate_layers.py` |
| `tools/art/menuworld/` | The world round the title page: the solid room and lane, the paintings fitted to it, the standing street, the traced light, and what moves | [`README.md`](art/menuworld/README.md), `rest.sh`, `street/scene.py`, `street/ship.py`, `life.py`, `pack.py` |
| `tools/anim/` | Procedural locomotion curves, retargeting, and character acting moves (Ishia and Kai) | `locomotion.py`, `ishia_moves.py`, `kai_moves.py`, `retarget.py` |
| `tools/blender/` | Maquette preparation, rigging, orthographic frame rendering, and world blockout renders | `maquette_prep.py`, `maquette_rig.py`, `render_frames.py`, `render_world.py` |
| `tools/cinematic/` | Teaser cutting, audio mixing, and opening film assembly | `cut_opening.sh`, `mix_opening.py`, `teaser_cut.py`, `assemble.py` |
| `tools/audio/` | The score: measuring, the night theme's master, the Sound Folio's envelopes, web copies, jackets and machine parts ([docs/AUDIO.md](../docs/AUDIO.md)); nocturnal ambience, CC0 foley sourcing and trim helpers | `analyze_music.py`, `ingest_night_track.py`, `bake_envelopes.py`, `web_recordings.py`, `build_soundtrack_covers.py`, `night_bed.py`, `source_freesound.py` |
| `tools/installer/` | Windows Inno Setup packaging | `build_installer.sh`, `ochrebound.iss` |
| `tools/mcp/` | Local Unity editor automation helper | `unity_mcp.py` |

## Root Wrappers

- `tools/unity.sh`: Drives Unity `6000.6.10f1` via `tools/unity_cli.ps1` (`setup`, `test edit`, `test play`, `typeaudit`, `build`, `capture`).
- `tools/verify_all.sh`: Runs the full local verification suite (`--quick` skips scene setup and Windows build).
- `tools/requirements.txt`: Python package requirements for pipeline scripts.

## Common Commands

```bash
# CI content and hygiene checks (no Unity license required)
python3 -I tools/qa/docs_media_audit.py
python3 -I tools/qa/copy_audit.py
python3 -I tools/art/arabic_plates.py --check
node tools/web/tier_check.mjs

# Boot benchmark (setup and commands in tools/web/bench/README.md)
cd tools/web/bench && npm ci && npm test

# Unity CLI tests and local verification
tools/unity.sh test edit
tools/verify_all.sh --quick
```

See [docs/guides/TESTING_AND_QA.md](../docs/guides/TESTING_AND_QA.md) and [docs/guides/BUILD_AND_DEPLOY.md](../docs/guides/BUILD_AND_DEPLOY.md) for full details.
