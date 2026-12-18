# Assets, packages and tools: where they come from

Ochrebound is an independent open-source project by Ibrahim Sultan. Source code, shaders, scripts, and build tools are licensed under the MIT License while original Ochrebound artwork, story, films, and score remain All Rights Reserved (see [LICENSE](../LICENSE)). This file records the origin and license terms of every upstream package, font, audio recording, texture, and library not authored directly in this repository.

## Unity packages (resolved by the Package Manager, not vendored)

| Package | Version | Terms | Use |
|---|---|---|---|
| com.unity.cinemachine | 3.1.7 | Unity Companion License | gameplay camera, authored framing shots |
| com.unity.timeline | 1.8.13 | Unity Companion License | cinematic sequencing (`CinematicDirector`) |
| URP 2D, Input System, TextMeshPro, Test Framework | see `unity/Ochrebound/Packages/manifest.json` | Unity Companion License | rendering, input, type, tests |

## Character sources

| Source | Origin | Terms / notes |
|---|---|---|
| `art/incoming/ishia/*.glb`, `art/incoming/kai/*.glb` (+ owner `.blend` exports) | Owner-supplied 3D character maquettes (free tier; originals stored offline, checksums in `art/incoming/MANIFEST.md`) | Never committed. Personal non-redistributed originals (owner decision, 20 Nov 2026). |
| Hands, rig, weights, every animation pose | Written in this repo (`tools/art/sculpt_hand.py`, `tools/blender/maquette_rig.py`, `tools/anim/*`) | Repository code. No third-party animation data is redistributed. |
| Locomotion reference ranges | Published running biomechanics (Cavagna; Farley & Ferris; Weyand et al. 2000) and animation references (AnimSchool key poses; Cursa run basics), cited in `tools/qa/motion_gate.py` | Numbers only; no third-party motion data is used. |
| Quaternius Universal Animation Library 1 & 2 | https://quaternius.com/packs/universalanimationlibrary.html | CC0 (optional reference comparison; not committed). |

## QA tools

| Tool | Terms | How it is used |
|---|---|---|
| `sshh12/windows-computer-use-mcp` | MIT | Installed externally (`<tools-dir>/wcu-venv`, `mcp<2` pinned, not vendored). `tools/qa/playtest.py` drives its play/record engine against local Windows builds. |
| Published locomotion-QA methodology reference | MIT | Methodology study only (support-foot skate, hip pops, proportion-invariant checks: hand height vs head, limb inside torso); `tools/qa/dump_curves.py` and `tools/qa/motion_gate.py` are original repository code. |

## Milestone 1 Pillar plaques (retired)

The Milestone 1 *Sunlit Margin* prototype included three Pillar exterior plaques referencing external coding tools under strict nominative-use rules (unaltered marks, no implied endorsement, independence footnote). Those Milestone 1 plaques were retired when the shipped **Wander** edition moved to the illustrated Old Quarter (`HeroFrame_OldQuarter`). The live web build displays zero third-party company logos. See [docs/research/brands-and-legal.md](research/brands-and-legal.md) for the historical trademark checklist.

## Fonts (SIL Open Font License 1.1, shipped unmodified)

| Font | Files | Source | Licence file |
|---|---|---|---|
| Cormorant Garamond v4.002 | `CormorantGaramond-SemiBold.otf`, `-SemiBoldItalic.otf` | github.com/CatharsisFonts/Cormorant, release v4.002 (`Cormorant_Install_v4.002.zip`) | `Fonts/OFL-cormorant-garamond.txt` |
| Newsreader | `Newsreader16pt-Regular.ttf`, `-Italic.ttf`, `-Medium.ttf` | github.com/productiontype/Newsreader, `fonts/static/ttf` | `Fonts/OFL-newsreader.txt` |
| IBM Plex Sans 1.3.6 | `IBMPlexSans-Medium.ttf`, `-SemiBold.ttf` | github.com/IBM/plex, release `@ibm/plex-sans@1.3.6` | `Fonts/OFL-ibm-plex-sans.txt` (Reserved Font Name "Plex": unmodified files only) |
| Amiri 1.003 | `Amiri-Regular.ttf` | github.com/aliftype/amiri, release 1.003 | `Fonts/OFL-amiri.txt` |

TextMeshPro SDF atlases and the Arabic/Persian place-name plates are renderings of these fonts, not modified fonts. Fraunces and Literata (used before Milestone 1 WS5) were removed from the project.

## Clue textures

`Art/Clues/thumb_large.png`, `thumb_small.png`, `chalk_slot.png`: painted by `tools/art/paint_clues.py` (this repo).

## Cinematic reference plates

Built from this repo's own art. One outside texture:

| File | Asset | Authors | Licence | Source | Fetched |
|---|---|---|---|---|---|
| `<refs-dir>/polyhaven/weathered_planks_diff_2k.jpg` (used in `F03_Start_TwoPages_MarketCounter.png`, painted down) | Weathered Planks, diffuse, 2k | Dario Barresi (processing), Dimitrios Savva (photography) | CC0 1.0 | https://polyhaven.com/a/weathered_planks | 2026-11-22 |

## Meadow Light air (22 Nov 2026)

| Asset | Source | Licence | Use |
|---|---|---|---|
| Clouds with Transparency (`FX_CloudAlpha01, 02, 04, 05, 07, 09, 10`) | WickedInsignia, https://opengameart.org/content/clouds-with-transparency (`fx_cloudalphas.zip`, sha256 `83514a391c765819...`) | CC0 | re-toned sunlit white with periwinkle undersides (`Art/World/fx/clouds`) |
| `Ochrebound/SpriteLitWind` (`Shaders/SpriteLitWind.shader`, `Shaders/WindSway.hlsl`) | derived from URP 17 `Sprite-Lit-Default.shader`; vertex sway is original | Unity Companion License (base); sway: ours | GPU wind on grass, awnings, drying sheets, banners, dyer's cloths |
| `Ochrebound/SpriteHaze`, `Ochrebound/SpriteAdditive` | written for Ochrebound | ours | aerial value stack per depth; sun shafts, motes, wind ribbons |
| Sky gradient, sun shaft, mote and bird textures (`Art/World/fx`) | generated for Ochrebound (`numpy`) | ours | sky, light, and air |
| Citadels, Presshouse masonry, bridge piers, Drafting Tower masonry, carved motto, foliage, props | modelled in `tools/blender/build_world.py`, `margin_kit.py`, `workers.py` | ours | Milestone 1 Meadow Light pass |

## Painterly 2D environment revamp (23 Nov 2026)

Everything below is authored by this repo's own tools; technical references were consulted for technique only and no external code or art was copied.

| Asset | Source | Licence | Use |
|---|---|---|---|
| Sky, far citadel plane, mid aqueduct city, foreground framing, colour-grading LUT (`Art/World/sky.png`, `far/`, `mid/`, `fore/`, `fx/grade_lut.png`) | painted by `tools/art/plane_painter.py` (`numpy`/OpenCV) | ours | planes 1, 2, 3, 6 and shared grade |
| Townsfolk, rooftop runners, colossus, monolith, rope (`Art/World/actors/`) | painted by `tools/art/figure_painter.py` | ours | 2D cutout rigs (`CutoutRig`) |
| Near and play planes, props, workers | `tools/blender/build_world.py`, `render_world.py`, `tools/art/paint.py` | ours | planes 4 and 5 |
| `Ochrebound/WorldLit` (`Shaders/WorldLit.shader`) | URP 17 2D includes (`Lit2DCommon`, `CombinedShapeLightShared`, `Normals2DCommon`) with custom value band and mist | Unity Companion License (includes); band: ours | painted planes under directional sun |
| `Ochrebound/GiantHaze`, `Ochrebound/GodRay` (`Shaders/`) | written for Ochrebound | ours | colossus haze and backlit rim; crepuscular rays |
| Colossus footfall (`Audio/giant_step/fs-191657_*.ogg`) | Public-domain source, recorded in the studio ledger | CC0 | `GiantStride` low distance-scaled sub thud |
| Place bed: water (`StreamingAssets/ambience/water.m4a`) | Public-domain source, recorded in the studio ledger | CC0 | 2-26 s looped by `tools/audio/ambience_loops.py`; heard by the well in Old Kiln Square |
| Place bed: fire (`StreamingAssets/ambience/fire.m4a`) | Public-domain source, recorded in the studio ledger | CC0 | 10-25 s (steady crackle, no strike) looped; the forge and the two ovens, banked at night |
| Place bed: breeze (`StreamingAssets/ambience/breeze.m4a`) | Public-domain source, recorded in the studio ledger | CC0 | 10-70 s looped; the open air on the High Parapet |
| Techniques consulted (no code or art copied) | Cyanilux ("Sun Beams / God Rays Shader Breakdown"); RetroStyle Games ("2D Parallax Background Art"); Makko ("Layered Backgrounds, Play Space, and Parallax"); Unity manual ("Normal map or mask map in URP") | - | god-ray shape, value bands, scroll ratios, mask-map lighting |

## Stage B (29 Nov 2026): nature, loader runner, place cards, smoke, laundry arch

| Asset | Source | Licence | Use |
|---|---|---|---|
| Kenney "Particle Pack" (80 sprites), cells `smoke_01`, `smoke_02`, `smoke_07` | https://opengameart.org/content/particle-pack-80-sprites (`kenney.nl/assets/particle-pack`) | CC0 | filtered by `tools/art/nature_templates.py` into `Resources/Nature/smoke_sheet.png` |
| "Random Nature Assets - LeafA.png" | https://opengameart.org/content/random-nature-assets-leafapng | CC0 | repainted by `tools/art/nature_templates.py` into `Resources/Nature/leaf.png` |
| Loader runner sprint (`tools/web/menu/runner.png`, `Resources/Menu/runner.png`) and ready crouch (`runner_ready.png`) | Rotoscoped by `tools/art/shadow_spinner.py` from owner-supplied motion and stance references (`ArtDirection/spinner/sources/`) | ours | 12-drawing ink sprint and ready stance on web and Windows loaders |
| Kiln-Swift (`tools/web/menu/swift.png`) | cut from the game's own ink birds (`B_bird_0..6`) | ours | faint glide across the gold wait screen |
| Place ribbon and sigils (`Resources/Menu/place_ribbon.png`, `place_sigils.png`) | drawn by `tools/art/place_ribbon.py`, `tools/art/place_sigils.py` | ours | vellum strip and eight marginal sigils of the place cards |
| `Ochrebound/ShadowCoverage`, `ShadowComposite`, `CanopyDapple`, `NatureParticle` (`Resources/Shaders/`) | written for Ochrebound (URP 17 includes, Unity Companion License) | ours | merged figure shadows, fig leaf light, nature particles |
| Chimney smoke billows (`Resources/Nature/smoke_billows.png`) | `tools/art/smoke_puffs.py` | ours | `World.ChimneySmoke`, four working chimneys |
| Laundry arch stone ring, oil jar, sticks (`Art/HeroFrame/Panel2/O_home_arch*.png`) | cut from shipped Panel 2 street by `tools/art/home_arch.py` (masking aided by SAM 2.1 tiny, Meta, Apache-2.0, `onnx-community` export) | ours | `World.HomeArch` foreground occluders |

## Night of the Basin (Dec 2026)

| Asset | Source | Licence | Use |
|---|---|---|---|
| Lunar surface face (`Art/Night/moon_face.png`, `tools/art/night_moon.py`) | NASA Lunar Reconnaissance Orbiter (LRO) WAC global mosaic, NASA/GSFC/Arizona State University (see `Art/Night/CREDITS.json`) | Public domain | Real-phase lunar disk rendered by `Ochrebound/NightMoon` |
| Nocturnal sky, stars, shooting stars, valley mist, and layered candlelit windows (`Art/Night/`, `tools/art/night_sky.py`, `Resources/Shaders/OchreNightRain.shader`, `Resources/Shaders/OchreNightPane.shader`) | Authored for Ochrebound | ours | Luminous midnight sky vault, 87 High Parapet vista windows, 20 street windows lit through their painted openings, and drifting valley mist |
| Isolated chroma-matted giant and Titan loops (`tools/art/giant_matte.py`, `StreamingAssets/giants/`) | Authored for Ochrebound | ours | Stacked Top/Bottom RGB+Alpha video loops composited behind the 4K stone aqueduct and mountain ridges |
| Quiet nocturnal ambience bed (`Resources/Audio/night_bed.ogg`, `tools/audio/night_bed.py`) | Mastered from public-domain field recordings | CC0 sources | Archived night ambience |

## The Sound Folio (10 Dec 2026)

| Asset | Source | Licence | Use |
|---|---|---|---|
| Night theme (`Resources/Audio/night_theme.ogg`, `audio/ost/ochrebound_night_theme.ogg`, `audio/ost/masters/`) | Original score, mastered by `tools/audio/ingest_night_track.py` | ours | The street by night; OCHRE-03 |
| Beyond the Cloud Citadel, Ochre and Stone (`Resources/Audio/cloud_citadel.ogg`, `ochre_and_stone.ogg`) | Original score: the opening film's, the Field Guide's | ours | OCHRE-04, OCHRE-06 |
| Lofi Again (`Resources/Audio/lofi_again.ogg`) | Public-domain source, recorded in the studio ledger | CC0 | Lo-Fi Ambient; OCHRE-07 |
| Jacket key art (`art/soundtrack/key`) and machine parts (`StreamingAssets/soundtrack/parts`) | Authored for Ochrebound from the game's and its film's own stills (`art/soundtrack/README.md`) | ours | The jackets and machines |
| Jackets and their layers (`Resources/Soundtrack/Covers`, `StreamingAssets/soundtrack/jackets`) | `tools/audio/build_soundtrack_covers.py` (depth read with Depth Anything V2 small, Apache-2.0, not shipped) | ours | The Sound Folio |
| `Ochrebound/UI/LivingJacket` (`Resources/Shaders/OchreLivingJacket.shader`) | written for Ochrebound | ours | A jacket on show, alive |

## Living-world sound effects

The [sound production credit](AUDIO_CREDITS.md) is Ibrahim Sultan. The decoded release bank is drawn from original designed and generated material and [CC0 field recordings](https://creativecommons.org/publicdomain/zero/1.0/). The acquisition ledger holds the individual recording and license records.

## Web page libraries

| Library | Terms | How it is used |
|---|---|---|
| `@pmndrs/detect-gpu` 6.0.32 | MIT | `tools/web/vendor/detect-gpu` (unmodified, see `SOURCE.txt`): hardware probe and local GPU benchmark tables |
