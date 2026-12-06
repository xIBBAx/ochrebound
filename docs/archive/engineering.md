# VII. Engineering

<p align="center">
  <a href="../../README.md">Entrance</a> &nbsp;&middot;&nbsp;
  <a href="README.md">Archive Index</a> &nbsp;&middot;&nbsp;
  <a href="world.md">I. World</a> &nbsp;&middot;&nbsp;
  <a href="children.md">II. Children</a> &nbsp;&middot;&nbsp;
  <a href="prototypes.md">III. Prototypes</a> &nbsp;&middot;&nbsp;
  <a href="behind-the-ink.md">IV. Behind the Ink</a> &nbsp;&middot;&nbsp;
  <a href="cinematics.md">V. Cinematics</a> &nbsp;&middot;&nbsp;
  <a href="living-world.md">VI. Living World</a> &nbsp;&middot;&nbsp;
  <strong>VII. Engineering</strong> &nbsp;&middot;&nbsp;
  <a href="sound.md">VIII. Sound</a>
</p>

---

Shipping a multi-plane, hand-illustrated 2D game at native desktop sharpness inside a browser (without making players wait half a minute on a blank loading bar or crashing integrated-GPU laptops) required treating the Unity engine, custom HLSL shaders, and static edge shell as one system.

## System Architecture

<p align="center">
  <img src="../media/engineering/architecture_diagram.png" alt="Architecture diagram showing Ochrebound.Core engine-free C#, Ochrebound.Game Unity 6.6 URP 2D runtime, WebGL Shell on Cloudflare Workers, and the four-stage build and verification pipeline." width="100%" /><br />
  <sub><em><strong>Clean Assembly Split:</strong> Simulation, cloth, tier classification, settings domains, control rebinding, and save hardening live in engine-free C# (<code>Ochrebound.Core</code>), independent of Unity scenes.</em></sub>
</p>

---

## Measured Delivery & Memory Optimizations

<p align="center">
  <img src="../media/engineering/boot_timeline_diagram.png" alt="Bar chart comparing before and shipped production measurements: Post-Film Boot Wait 30.8s to 3.0s, WebAssembly binary 44.6 MB to 22.4 MB, and Street Sprite VRAM 96.5 MB to 19.7 MB." width="100%" /><br />
  <sub><em><strong>Verified Live Benchmarks:</strong> Profiled directly against production deployment <code>c4d5645a438b</code> at <code>ochrebound.ibrahimsultan.com</code>.</em></sub>
</p>

### 1. Streaming Raw `.wasm` Behind the Opening Film (`30.8 s → 3.0 s`)
- Instead of blocking download until after the teaser ends, the web shell (`tools/web/webgl_living.html`) begins fetching the raw `.wasm` binary (`22.4 MB`, compiled with `Il2CppCodeGeneration.OptimizeSize` and `DiskSizeLTO` down from `44.6 MB`) and 15 gzip-9 `.data` parts (`≤ 24 MiB` each, matching Cloudflare Workers Static Assets per-file limits and cached per content hash) while the sixty-second teaser plays.
- `WebAssembly.instantiateStreaming` runs in the background so post-film waiting shrinks to **~3.0 seconds** on warm or fast visits.

### 2. NPOT-m4 BC7 VRAM Budgeting (`96.5 MB → 19.7 MB`)
- Ten large street sprites whose dimensions were not multiples of four previously fell back to uncompressed RGBA32 in WebGL (`96.5 MB`).
- An automated editor import guard pads non-multiple-of-4 plates cleanly to BC7 block boundaries (`−76.8 MB` VRAM saved across 10 plates), while keeping the 5 hero character sheets explicitly mip-exempt so ink linework stays razor-sharp at every display DPI.

### 3. Domain-Isolated Settings & Compositor-Sandboxed Loader
- Changing one option (such as volume or key bindings) previously risked tearing down or freezing CSS loader animations.
- `SettingsDomain` (`Graphics`, `Audio`, `Accessibility`, `Controls`) isolates option mutations by bitmask so only the affected subsystem updates; the `Spinner` sandbox drives all three loader hosts (`#f0`, `#gold`, `#pause`) from one shared epoch on GPU-composited `transform` and `opacity` properties only (`17/17` live sandbox regression checks passing, including real OS tab-switching and offline-recovery tests).

### 4. Universal Four-Tier Hardware Adaptation (`Eco` → `Painterly High`)
- A shared hardware classifier runs in verified JS↔C# lockstep (`26/26` test vectors in `tools/web/tier_check.mjs`) covering discrete desktop GPUs, Apple Silicon Safari, Firefox without `deviceMemory`, low-memory integrated laptops, battery state, multi-tab contention, software renderers (SwiftShader), missing `EXT_texture_compression_bptc`, and `4K MAX_TEXTURE_SIZE` ceilings.
- At runtime, `PerformanceGovernor` monitors rolling frame times and steps quality down cleanly if background machine load spikes, while keeping a user-chosen `Painterly High` crisp at native display resolution.

### 5. Frame-0 Desktop-First Mobile Gate
- Phones and tablets are intercepted on Frame 0 before Unity, `.wasm`, or `.data` chunks are requested (`0 MB` downloaded on mobile), presenting a handcrafted portrait/landscape parchment card with one-tap copy and native share actions.

<p align="center">
  <img src="../media/ui_mobile_gate.jpg" alt="Handcrafted Desktop Edition gate shown side by side in portrait and landscape mobile viewports before any WebGL asset downloads." width="94%" /><br />
  <sub><em><strong>Frame-0 Mobile Gate:</strong> Portrait and landscape layouts verified across 12 live handheld viewport checks.</em></sub>
</p>

---

## Shader Inventory (`HLSL` / URP 2D)

| Shader | Role |
| :--- | :--- |
| `WorldLit.shader` | Lit 2D painted planes with per-plane value bands, aerial valley mist, nocturnal Purkinje cooling (`NightVision.hlsl`), and URP 2D normal-mapped hearth bounce |
| `GiantLit.shader` | Stacked Top/Bottom RGB+Alpha video giant shader with strict `1.5 * _VideoTexel` midline UV clamping, depth-matched `NightAir.hlsl` sky haze, and 2.5D Titan relief parallax behind Unity's real 4K stone piers |
| `NightVision.hlsl`, `NightAir.hlsl`, `NightMoon.shader`, `OchreNightRain.shader` | Luminous midnight Purkinje moonlight cooling (`_OchreNight == 0` exact daytime identity), real-phase NASA LRO lunar disk, sky-matched distance mist, and drifting periwinkle valley mist ribbons |
| `FacadeRelief.hlsl` & `RevealedFace.hlsl` | Single-plane multiplane ray-march for the four recessed architectural openings with coursing albedo, runoff, damp, and soot |
| `CinemaPrint.shader` | Final screen-space film print: narrow non-clipping halation (tightened at night for warm lamps only), pinned density curve, 24 fps highlight-faded grain, and giant-laugh shadow |
| `OchreStitchHusk.shader` & `OchreStitchInk.shader` | Frame-0 two-pass charcoal afterimage husks and tapered indigo-black lightning seam for `StitchInk` |
| `SpriteLitDye.shader` | Four-tap filtered value-transfer cloth recolouring using RG16 paint-class + ink-coverage masks so pen lines are never tinted |
| `ShadowCoverage` & `ShadowComposite` | Single merged shadow pass so overlapping figure shadows never double-darken |

---

## Verification Boundaries: CI vs. Local vs. Live Production

We keep exact provenance between what runs automatically in GitHub Actions and what runs locally with a Unity license or real desktop GPU:

| Suite | Where It Runs | Scope & Verified Result |
| :--- | :--- | :--- |
| **GitHub Actions (`checks.yml`)** | Automated on every push & PR to `main` | `copy_audit.py` (`0` findings), `docs_media_audit.py` (`0` findings), `arabic_plates.py --check` (`8/8` current), `node tools/web/tier_check.mjs` (`26/26` JS↔C# tier parity). *(GameCI Unity runner activates when `UNITY_LICENSE` secrets are configured; otherwise skipped cleanly.)* |
| **Chroma Giant Matte QA** | Local (`tools/art/giant_matte.py qa`) | Generates 4-panel active-motion inspection sheets across all 15 chroma-screen giant and Titan clips (`border_px == 0`, strict green/magenta despill, 10 px RGB dilation, real 4K stone arch occlusion). |
| **Unity EditMode Tests** | Local (`tools/unity.sh test edit`) | `173/173` passing (`Ochrebound.Core`, `NightModeTests`, `SettingsDomain`, `HardwareTier`, `ControlsRebind`, `SaveHardening`, `CinemaPrint`, `StitchHusk`). |
| **Unity PlayMode & Live Street Tests** | Local Unity Editor | `45/45` passing (`5/5` `StitchFrameTests` + `40/40` `LiveStreetTests`, including `NightFallsOnTheWholeStreetAndTheDayComesBackWhole`, `RebindingStitchKey`, `EachSettingTouchesOnlyItsOwnDomain`, `OnlyTheRecessesMoveAndTheWallsStayPut`, stair/arch reversal tests). |
| **Real-GPU WebGL E2E** | Local real-GPU Chrome against WebGL build | `17/17` loader sandbox checks, `12/12` mobile gate checks, `0` console/page errors across High and Eco Night/Day street walks, Home round-trip, High Parapet active-motion bursts, and rapid Stitch chains. |

---

<p align="center">
  <a href="living-world.md">&larr; Exhibit VI: A Living World</a> &nbsp;&middot;&nbsp;
  <a href="sound.md">Next Exhibit: VIII. Sound &amp; Musical Identity &rarr;</a>
</p>
