# Source Art and Specifications (`art/`)

Authored source files, character turnarounds, Blender rigs, and JSON specifications that feed the art pipelines. Do not confuse this folder with `unity/Ochrebound/Assets/Ochrebound/Art/`, which holds packed runtime Unity sprites and atlases.

## Structure

| Path | Contents |
| :--- | :--- |
| `art/incoming/` | Canonical orthographic character turnarounds (`ishia/`, `kai/`) and `MANIFEST.md` checksums. Original source `.glb` maquettes are kept offline and never committed. |
| `art/soundtrack/` | Key art for the soundtrack's jackets ([notes](soundtrack/README.md)). |
| `art/source/` | Blender character rigs (`characters/ishia/`, `characters/kai/`) and world source scenes (`world/margin_stage0.blend`). |
| `art/spec/` | Single-source JSON specifications (`style.json`, `characters/*.json`, `world/places.json`, `world/lighting_bible.json`, `world/plane_looks.json`, `world/night_lights.json`, `world/margin_stage0.json`). |

## Rules

- Edit JSON specs in `art/spec/` and re-run the pipeline (`tools/art/char_pipeline.sh`, `tools/art/repaint.sh`, or `tools/art/arabic_plates.py`) rather than hand-editing generated Unity outputs.
- `art/build/` is gitignored and used only for intermediate renders and painted frames.
- See [ArtDirection/README.md](../ArtDirection/README.md) for painted street plates and working direction ledgers, and [docs/ART_DIRECTION.md](../docs/ART_DIRECTION.md) for visual rules.
