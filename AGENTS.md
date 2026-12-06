# Working on Ochrebound

How the pieces are built, where they live, and how to check them. Canon is [docs/STORY.md](docs/STORY.md);
cinematics are [docs/CINEMATIC_DIRECTION.md](docs/CINEMATIC_DIRECTION.md).

## Characters: maquette to painted sprite

Every frame of Ishia and Kai is rendered from one rigged maquette, painted by one compositor, so face,
costume, line weight and palette cannot drift between drawings.

| Step | Tool | Output |
|---|---|---|
| Owner-supplied 3D maquette (never edited) | `art/incoming/<id>/tripo_<id>.glb` | - |
| Orient, scale, weld, decimate, paint classes | `tools/blender/maquette_prep.py <id>` | `art/build/<id>/maquette/prep.blend` |
| Hands (three-joint fingers, opposable thumb) | `tools/art/sculpt_hand.py <id>` | `hand.npz` |
| Rig: measure joints, swap hands, skeleton, geodesic voxel weights | `tools/blender/maquette_rig.py <id>` (+ `tools/art/voxel_weights.py`) | `art/source/characters/<id>/<id>_rig.blend` |
| Animate (key poses, retargeted to the body) | `tools/anim/<id>_moves.py`, `tools/anim/retarget.py` | - |
| Render passes (Cycles, orthographic, registered) | `tools/blender/render_frames.py --moves <id>_moves` | `art/build/<id>/passes/` |
| Paint (gouache tones, ink, flatten generated grime, despeck) | `tools/art/paint.py` + `art/spec/style.json` | `art/build/<id>/frames/` |
| Atlas + registration for Unity | `tools/art/pack_unity.py <id>` | `unity/.../Art/Characters/<Id>/` |

Per-character numbers (height, class anchors, joint landmarks, weight rules, spectacles, coat panels) live
in `art/spec/characters/<id>_maquette.json`. Change the spec, rerun the step; never hand-edit outputs.

Checks: `tools/qa/pose_test.py` (deformation at the game angle and hand grips), `tools/qa/contact_sheet.py`
(every drawing on one ground line). Look at real frames before calling anything done.

Locomotion is drawn densely with ground-locked feet (`tools/anim/locomotion.py`: heel, flat foot and ball each
move backward at exactly ground speed while planted) and the game picks walk drawings by distance travelled
(walk only, no sprinting or ducking), jumps by vertical speed (`CharacterAnimationDriver`). One pipeline per character:
`tools/art/char_pipeline.sh <id> run,walk,...` renders, paints (3 workers) and packs. After a paint.py or
style.json change, `tools/art/repaint.sh <id>` repaints every shipped clip from the saved passes (no render) and
repacks. The class page `<id>_<n>_m.png` is R = paint class, G = ink coverage (imported RG16, point filtered).

## Motion and camera QA (measure, don't eyeball)

Nothing about movement or the camera is "done" until all of these pass and the frames have been looked at:

| Gate | Command | Checks |
|---|---|---|
| Motion (drawings) | `cd tools/anim && blender -b ../../art/source/characters/<id>/<id>_rig.blend -P ../qa/dump_curves.py -- --moves <id>_moves` then `python3 tools/qa/motion_gate.py` | support-foot skate (px at gameplay scale), pelvis bounce / leg length, duty factor, arm-swing span, hand height, trunk lean, limb-in-torso, hip pops, jump push-off and arc, crouch clearance |
| Camera | `tools/unity.sh capture camtest camtest -ochre-character <id>` then `python3 tools/qa/camera_check.py captures/camtest` | lens size constant, zero vertical camera motion on flat jumps, head in frame at the apex, no turnaround jitter |
| Motion (build) | `motion_gate.py --capture <id>=captures/<dir>` | foot drift as the build actually draws it, from telemetry |
| Live playtest | `<tools-dir>/wcu-venv/Scripts/python.exe tools/qa/playtest.py --character <id>` | real scan-code keystrokes into the real build (select screen, run, jumps, turnarounds, run stop, crouch); frames, montage, telemetry in `captures/playtest_<id>/` |
| Montage | `python3 tools/qa/montage.py captures/<dir> out.png --modes run,air,...` | character-centred frames per animation mode, labelled with the drawing |
| Type | `tools/unity.sh typeaudit` then `python3 -I tools/qa/type_check.py` | every text in every scene (and the Atelier and inspect lines with real content, both characters): XAG size floor at 1080p/720p, hairlines, contrast against the sampled backing, glyph coverage, overflow, fits its paper, no collisions, on screen 4:3-21:9; every literal drawable; Arabic plates current (report in `captures/qa/type_report.json`) |
| Arabic plates | `python3 -I tools/art/arabic_plates.py` (`--check` to verify) | the place names shaped by HarfBuzz with Amiri from `art/spec/world/places.json` |
| Opening (PlayMode) | removed 27 Nov 2026 | "The Unchecked Page" opened the Sunlit Margin, the Milestone-1 game the owner dropped (26 Nov: "I have dropped it; you can delete those ones"); its tests (`OpeningTests`) went with it. The live game is the Hero Frame street; its opening is the website's film |
| Opening edges | `python3 -I tools/qa/opening_check.py` | no painted layer shows a cut edge (or a missing tile) anywhere along the recorded camera path, at 4:3, 16:9 and 21:9 |
| Release build | `python3 -I tools/qa/release_check.py` (after `tools/unity.sh build`) | the dev world-stage hook is compiled out of the release player and present in the editor |
| Copy | `python3 -I tools/qa/copy_audit.py` | every player-facing line: placeholders, stock marketing phrases, shouting, duplicates; the whole script in `captures/qa/copy_audit.json` |
| Docs and media | `python3 -I tools/qa/docs_media_audit.py` | relative links, showcase images, manifest parity, anti-slop prose/em-dash budget, and Unity `.meta` pairing |
| Performance | `Builds/Windows/Ochrebound.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -ochre-script margin -ochre-perf FILE` | the scripted route in real time, uncapped; per-frame dt and Unity's CPU/GPU frame timings, GPU name in the header; nothing is captured |
| Dyes | `python3 tools/qa/dye_check.py` | the shader's dye formula on every drawing of every shipped clip, every dye and outfit: coverage, leakage, ink never dyed, line legibility, shading, clipping, fidelity to the named colour, distinctness, garment separation (report in `captures/qa/dye_report.json`) |

No recordings (owner, 21 Nov): the capture, playtest and montage rows are not run during Milestone 1; the
capture-free gates (motion on dumped curves, dyes, EditMode tests, build) are the evidence.

The live playtest uses `sshh12/windows-computer-use-mcp`, installed in `<tools-dir>/wcu-venv` (pinned to
`mcp<2`: the package's unpinned dependency pulls MCP SDK 2.x, which breaks its server). It is also registered as
the `windows-computer-use` MCP server for local coding-agent sessions. The build writes the same
telemetry columns in live play with `-ochre-telemetry FILE`.

## Engine & Web Delivery

Unity 6.6 (`6000.6.10f1`), URP 2D, driven through `tools/unity.sh` (Unity CLI) and `OchreboundBuild.WebGLLiving` for web builds:

```
tools/unity.sh setup                     # import art, build scenes, settings
tools/unity.sh test edit                 # EditMode tests (Core, NightMode, SettingsDomain, HardwareTier, ControlsRebind)
tools/unity.sh build                     # Windows player
python3 -I tools/art/giant_matte.py      # Isolated chroma-screen matte + despill + packed RGB+Alpha giant video pipeline
node tools/web/tier_check.mjs            # JS <-> C# GPU/browser tier classifier parity
tools/web/webgl_site.py                  # Package WebGL build -> dist (raw wasm, gzip .data parts, strict CSP)
npx --yes wrangler@4 deploy --config wrangler.jsonc   # Deploy to https://ochrebound.ibrahimsultan.com/
```

Camera: Cinemachine 3.1 (`CameraRigBuilder`): `CM_Gameplay_Wide` keeps one orthographic size for the whole level
and follows `CameraFocus`, whose height snaps to the platform she stands on (flat-ground jumps cannot move it);
authored framing cameras are separate virtual cameras enabled by `CameraZone` or the director.

`Ochrebound.Core` is engine-free (movement model, wind field, cloth, quality tiers, settings domains, camera focus) and unit-tested. `Ochrebound.Game` is the
Unity runtime; `Ochrebound.Editor` builds scenes, imports art, and enforces WebGL BC7/mipmap budgets. Ishia and Kai share one MovementTuning:
gameplay parity is absolute; personality lives in animation, silhouette and cloth.

## Git

Public open-source repo `xIBBAx/ochrebound` with `main` as the single active branch (MIT source code; All Rights Reserved original artwork, story, films, and score in `LICENSE`). Editable binaries go through Git LFS (`docs/media/**` stays directly in Git). Never commit `art/build/`,
`captures/**/*.png`, Unity `Library/`, `.wrangler/`, or the owner's maquette originals (`art/incoming/**/*.glb|.blend`,
kept on disk and in the owner's Drive; checksums in `art/incoming/MANIFEST.md`).
