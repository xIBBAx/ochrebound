# Art Direction Plates and Ledgers (`ArtDirection/`)

High-resolution painted plates, reference sheets, relief depth work, acrobatics sources, and production ledgers used to construct the shipped Old Quarter (`HeroFrame_OldQuarter`).

## Relationship to Other Art Folders

| Folder | Role |
| :--- | :--- |
| `ArtDirection/` (here) | Authoring plates, layered paint experiments, relief/mask sources, acrobat frames, and per-feature art ledgers (`LEDGER.md`) |
| `art/` | Structured JSON specs (`art/spec/`), character turnarounds (`art/incoming/`), and Blender rigs (`art/source/`) |
| `unity/Ochrebound/Assets/Ochrebound/Art/` | Packed, imported runtime textures, sprites, normal maps, and flipbooks consumed directly by Unity |
| `docs/media/` | Curated, compressed showcase stills and GIFs for GitHub documentation (tracked in Git, not LFS) |

## Key Subdirectories

- `raw_plates/`, `panel3/`, `panel4/`, `fill/`, `far/`, `vista/`: Painted four-panel street elevations, gap fills, sky/ridge studies, and High Parapet vista plates.
- `relief/`, `bridge/`, `occluders/`: Inputs for `tools/art/facade_relief.py`, `bridge_depth.py`, and foreground occlusion cutouts.
- `giants/`, `titan/`: Valley colossi (Orom-Bael, Ashkar-Dun, King, Queen) studies and border-clipping ledgers.
- `characters/`, `acrobat/`, `spinner/`: Character studies and Shadow Ishia loader trick frames (`tools/art/shadow_tricks.py`).
- `menu/`, `nature/`, `refs/`: Title Folio sources, leaf/smoke references, and public-domain references (`refs/public_domain/SOURCES.md`).
