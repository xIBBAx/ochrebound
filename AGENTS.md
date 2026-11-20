# Working on Ochrebound

How the pieces are built, where they live, and how to check them. Canon is [docs/STORY.md](docs/STORY.md);
cinematics are [docs/CINEMATIC_DIRECTION.md](docs/CINEMATIC_DIRECTION.md).

## Characters: maquette to painted sprite

Every frame of Ishia and Kai is rendered from one rigged maquette, painted by one compositor, so face,
costume, line weight and palette cannot drift between drawings.

| Step | Tool | Output |
|---|---|---|
| Owner-supplied Tripo H3.1 maquette (never edited) | `art/incoming/<id>/tripo_<id>.glb` | — |
| Orient, scale, weld, decimate, paint classes | `tools/blender/maquette_prep.py <id>` | `art/build/<id>/maquette/prep.blend` |
| Hands (three-joint fingers, opposable thumb) | `tools/art/sculpt_hand.py <id>` | `hand.npz` |
| Rig: measure joints, swap hands, skeleton, geodesic voxel weights | `tools/blender/maquette_rig.py <id>` (+ `tools/art/voxel_weights.py`) | `art/source/characters/<id>/<id>_rig.blend` |
| Animate (key poses, retargeted to the body) | `tools/anim/<id>_moves.py`, `tools/anim/retarget.py` | — |
| Render passes (Cycles, orthographic, registered) | `tools/blender/render_frames.py --moves <id>_moves` | `art/build/<id>/passes/` |
| Paint (gouache tones, ink, flatten generated grime, despeck) | `tools/art/paint.py` + `art/spec/style.json` | `art/build/<id>/frames/` |
| Atlas + registration for Unity | `tools/art/pack_unity.py <id>` | `unity/.../Art/Characters/<Id>/` |

Per-character numbers (height, class anchors, joint landmarks, weight rules, spectacles, coat panels) live
in `art/spec/characters/<id>_maquette.json`. Change the spec, rerun the step; never hand-edit outputs.

Checks: `tools/qa/pose_test.py` (deformation at the game angle and hand grips), `tools/qa/contact_sheet.py`
(every drawing on one ground line). Look at real frames before calling anything done.

## Engine

Unity 6000.3.28f1, URP 2D, driven only through `tools/unity.sh` (the Unity CLI):

```
tools/unity.sh setup                     # import art, build scenes, settings
tools/unity.sh test edit                 # EditMode tests (engine-free Core logic)
tools/unity.sh build                     # Windows player
tools/unity.sh capture gate2             # deterministic 60 fps route capture + telemetry.csv
tools/unity.sh capture gate2 gate2_kai -ochre-character kai
tools/unity.sh capture-select            # character select, scripted
```

`Ochrebound.Core` is engine-free (movement model, wind field, cloth) and unit-tested. `Ochrebound.Game` is the
Unity runtime; `Ochrebound.Editor` builds scenes and imports art. Ishia and Kai share one MovementTuning:
gameplay parity is absolute; personality lives in animation, silhouette and cloth.

## Git

Private repo `xIBBAx/ochrebound`. Editable binaries go through Git LFS. Never commit `art/build/`,
`captures/**/*.png`, Unity `Library/`, or the owner's maquette originals (`art/incoming/**/*.glb|.blend`,
kept on disk and in the owner's Drive; checksums in `art/incoming/MANIFEST.md`).
