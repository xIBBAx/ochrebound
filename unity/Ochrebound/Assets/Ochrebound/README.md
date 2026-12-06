# Ochrebound Unity Assets (`unity/Ochrebound/Assets/Ochrebound/`)

All game-specific C# assemblies, HLSL shaders, scenes, runtime art, fonts, audio, and tests for Ochrebound (Unity `6000.6.10f1`, URP 2D).

## Folder Map

| Path | Role |
| :--- | :--- |
| `Runtime/Core/` | `Ochrebound.Core.asmdef` (`noEngineReferences: true`): movement math, wind field, Verlet cloth, camera focus, quality tiers, `SettingsDomain`, save store, Arabic shaper |
| `Runtime/Game/` | `Ochrebound.Game.asmdef`: Unity gameplay behaviours, `GameControls` (13-action rebinding), `StitchStep` / `StitchInk`, `ScarfRibbon`, `CinemaPrintFeature`, `OchreShadowSystem`, `PerformanceGovernor`, `TextureBudget`, `World/*`, `Audio/*`, `Menu/*` |
| `Editor/` | `Ochrebound.Editor.asmdef`: scene builders (`HeroFrameBuilder`, `HeroFrameLiving`, `NightBuilder`, `MenuBuilder`), art/relief importers, `OchreboundBuild` (WebGL BC7 + `DiskSizeLTO`), `WebShaderStripping`, `TypographyAudit` |
| `Shaders/` | Core URP 2D HLSL shaders and includes (`FacadeRelief.hlsl`, `RevealedFace.hlsl`, `NightVision.hlsl`, `NightAir.hlsl`, `NightMoon.shader`, `GiantLit.shader`, `ArchView.shader`, `CinemaPrint.shader`, `WorldLit.shader`, `SpriteLitDye.shader`, `SpriteLitWind.shader`, `GiantHaze.shader`, `UI/*`) |
| `Resources/` | Runtime-loaded shaders (`Resources/Shaders/OchreShadow*.shader`, `OchreStitch*.shader`, `OchreBridgeDepth.shader`, `OchreMountainAtmo.shader`, `OchreNightRain.shader`), menus, nature textures, nocturnal audio bed, story JSON, and build stamp |
| `Art/` | Packed runtime sprites, character sheets (Ishia/Kai color + RG16 `_m` dye/ink maps), six-plane Hero Frame street plates (`L0`..`L5`), normal/relief maps, and flipbooks |
| `Scenes/` | Shipped `HeroFrame_OldQuarter.unity` plus boot and legacy milestone scenes |
| `Settings/` | URP 2D renderer assets, input settings, and volume profiles |
| `Fonts/` | Unmodified SIL OFL 1.1 fonts (Cormorant Garamond, Newsreader, IBM Plex Sans, Amiri) and TextMeshPro SDF atlases |
| `Audio/` | Imported runtime music and CC0 foley clips (provenance in `audio/MANIFEST.json`) |
| `Tests/EditMode/` | `Ochrebound.Tests.EditMode.asmdef` (23 test files, 173 tests including `NightModeTests`) |
| `Tests/PlayMode/` | `Ochrebound.Tests.PlayMode.asmdef` (`StitchFrameTests` 5/5, `LiveStreetTests` 40/40, `PlayerFacingTests`, `ThresholdEndingTests`) |
| `link.xml` | Preserves JS-invoked assemblies under `ManagedStrippingLevel.High` |

## Core Invariants

1. **Keep `Runtime/Core/` engine-free.** Never add `UnityEngine` references to `Ochrebound.Core.asmdef`.
2. **Pair every `.meta` file.** Every tracked file and directory under `Assets/` must keep a matching `.meta` file (checked in CI by `tools/qa/docs_media_audit.py`).
3. **Never hand-edit generated art outputs.** Update specs in `art/spec/` and re-run `tools/art/` scripts.
4. **Respect WebGL shader and texture budgets.** Keep live street shaders WebGL 2-safe (no compute, explicit LOD in varying-exit loops) and keep hero sheets mip-exempt (`ignoreMipmapLimit = true`).

See [docs/architecture/ARCHITECTURE.md](../../../../docs/architecture/ARCHITECTURE.md) and [docs/guides/TESTING_AND_QA.md](../../../../docs/guides/TESTING_AND_QA.md) for architecture and test commands.
