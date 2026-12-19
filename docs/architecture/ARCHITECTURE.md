# System Architecture

Concrete blueprint of Ochrebound's Unity 6.6 runtime, shader stack, input and settings isolation, and Cloudflare Workers web delivery shell.

## 1. End-to-End Delivery Pipeline

```mermaid
flowchart LR
    subgraph Unity["Unity 6.6 (6000.6.10f1)"]
        Core["Ochrebound.Core (noEngineReferences)"]
        Game["Ochrebound.Game (URP 2D, Input, Audio)"]
        Editor["Ochrebound.Editor (WebGLLiving, BC7)"]
        Core --> Game
        Game --> Editor
    end

    subgraph Pack["Static Packager (tools/web/webgl_site.py)"]
        Wasm["Raw .wasm (DiskSizeLTO)"]
        Data["15x gzip-9 .data parts (<= 24 MiB)"]
        Shell["webgl_living.html (Frame-0 + CSP SHA-256)"]
        Media["MSE opening film, OST, StreamingAssets"]
    end

    subgraph Edge["Cloudflare Workers Static Assets"]
        CF["ochrebound.ibrahimsultan.com (zstd/br + immutable Build)"]
    end

    subgraph Browser["Desktop Browser Runtime"]
        Gate["Frame-0 Mobile Gate (0 MB on phones/tablets)"]
        Title["Title Folio + Acrobat Loader (GPU CSS)"]
        Runtime["WebGL 2 Canvas (compileStreaming + CacheStorage)"]
        Gate --> Title --> Runtime
    end

    Editor --> Wasm
    Editor --> Data
    Wasm --> CF
    Data --> CF
    Shell --> CF
    Media --> CF
    CF --> Gate
```

## 2. Unity Assembly Boundaries

All C# code under `unity/Ochrebound/Assets/Ochrebound/` is split into five explicit `.asmdef` assemblies so simulation math stays fast, deterministic, and testable without booting Unity scenes:

| Assembly | Path | Engine Refs | Responsibility |
| :--- | :--- | :--- | :--- |
| `Ochrebound.Core` | `Runtime/Core/` | **None** (`noEngineReferences: true`) | `MovementModel`, `MovementTuning`, `WallContactModel`, `WindField`, `VerletRope`, `ClothMaterial`, `CameraFocusModel`, `QualityTiers`, `GameSettings`, `SettingsDomain`, `ArabicShaper`, `SaveStore`, `Economy`, `CinematicSession` |
| `Ochrebound.Game` | `Runtime/Game/` | URP 2D, Input System, Cinemachine, Timeline, TMP, UI | Runtime behaviours: `PlatformerController`, `CharacterAnimationDriver`, `ScarfRibbon`, `StitchStep`, `StitchInk`, `GameControls`, `SettingsService`, `WebOptions`, `WebSync`, `PerformanceGovernor`, `TextureBudget`, `CinemaPrintFeature`, `OchreShadowSystem`, `RenderHolds`, `World/*`, `Audio/*`, `Menu/*` |
| `Ochrebound.Editor` | `Editor/` | Editor-only (`Core` + `Game`) | Scene builders (`HeroFrameBuilder`, `HeroFrameLiving`, `NightBuilder`, `MenuBuilder`), art importers (`CharacterArtImporter`, `FacadeReliefImport`), `OchreboundBuild`, `WebShaderStripping`, `TypographyAudit` |
| `Ochrebound.Tests.EditMode` | `Tests/EditMode/` | Editor-only | 35 test files (`293` tests) covering `Core` math, `NightMode`, `SettingsDomain`, `ControlsRebind`, `HardwareTier`, `RenderHolds`, `Dye`, `FacadeReliefData`, and `FontCoverage` |
| `Ochrebound.Tests.PlayMode` | `Tests/PlayMode/` | Runtime + Input TestFramework | `LiveStreetTests` (`45`), `MenuLayersTests` (`14`), `ChapterOneTests` (`9`), `StitchFrameTests` (`5`), `SoundFolioTests` (`4`), `TextNeverCollides` (`5`); `PlayerFacingTests` and `ThresholdEndingTests` load the earlier Sunlit Margin scene and are not run |

## 3. Rendering Stack (URP 2D + HLSL)

The shipped Old Quarter (`HeroFrame_OldQuarter`) layers six painted parallax planes (`L0` sky through `L5` foreground occluders) with custom URP 2D shaders and a final full-frame print pass:

| Component | Files | Behavior |
| :--- | :--- | :--- |
| **Six-plane parallax and value bands** | `World/ParallaxLayer.cs`, `Shaders/WorldLit.shader`, `Shaders/GiantHaze.shader` | Floor-locked play plane (`1.0x`), foreground capped `<= 1.25x` to prevent motion sickness; value/mist bands separate valley depth |
| **Ray-marched facade recesses** | `World/FacadeDepth.cs`, `Shaders/FacadeRelief.hlsl`, `Shaders/RevealedFace.hlsl` | Uses per-opening SAM masks and depth ramps (`_ReliefTex`: R depth, G floor-to-head, B foreground, A rigid back-plane depth) with explicit-LOD ray marching (`WebGL 2`-safe) so recessed doorways, kiln fireboxes, and arches shift solidly behind their stone frames |
| **Merged painterly ground shadows** | `Rendering/OchreShadowSystem.cs`, `Resources/Shaders/OchreShadowCoverage.shader`, `OchreShadowComposite.shader` | Accumulates all character, worker, and giant shadow coverage into one single-channel RT using `BlendOp Max` (preventing dark overlap doubling), then composites once over paving with a gouache tint |
| **Class-masked wardrobe dyes** | `DyeApplier.cs`, `Shaders/SpriteLitDye.shader` | Point-samples RG16 class/ink masks (`R` garment class, `G` ink coverage) over 4 bilinear taps to recolor garments via value transfer without ever tinting ink outlines |
| **Film print post-process** | `Rendering/CinemaPrintFeature.cs`, `Rendering/CinemaPrint.cs`, `Shaders/CinemaPrint.shader` | Full-frame URP 2D pass: quarter-res prefilter and narrow halation bleed (spills only onto darker pixels), pinned density curve, giant-laugh dread shift, `StitchInk` seam split, and 24 Hz mid-tone film grain (WebGL 2-safe, zero compute shaders) |
| **Night of the Basin** | `World/NightOfTheBasin.cs`, `World/NightStorm.cs`, `Shaders/NightVision.hlsl`, `Shaders/NightAir.hlsl`, `Shaders/NightMoon.shader`, `Resources/Shaders/OchreNightRain.shader` | Purkinje moonlight cooling (`_OchreNight`, exact identity at `0`), real-phase NASA LRO crescent Moon, starry vault, drifting luminous periwinkle valley mist, 55 layered High Parapet candlelit village windows, warm golden hearth/lantern pools, empty night stalls, and nocturnal curfew wildlife |
| **Isolated chroma-matted colossi** | `World/GiantActor.cs`, `World/GiantDirector.cs`, `Shaders/GiantLit.shader`, `tools/art/giant_matte.py` | Moving King (`#00FF00`), Queen (`#FF00FF`), Orom-Bael (`#FF00FF`), and Ashkar-Dun (`#00FF00`) clips are despilled offline with 10 px RGB edge dilation and packed into Top/Bottom RGB+Alpha H.264 MP4s (`border_px == 0`, strict midline UV clamping in `GiantLit.shader`). King and Queen render at order `-84` strictly behind `Plane L2`'s punched 4K stone piers (`-83..-80`) and `Mend (king_deck)` (`-78`) and in front of `Arch View` (`-85`), eliminating baked-stone drift and haloing in both Day and Night |
| **Adaptive quality and VRAM budget** | `Performance/HardwareProfiler.cs`, `PerformanceGovernor.cs`, `TextureBudget.cs`, `Core/Performance/QualityTiers.cs` | Classifies hardware into `Eco`, `Laptop Cool`, `Balanced`, or `Painterly High` in exact lockstep with `tools/web/menu/tiers.js`; steps down safely on sustained frame spikes; applies `globalTextureMipmapLimit = 1` on low-VRAM tiers while keeping hero sheets exempt; draws without MSAA when the web canvas is supersampled 2x or more (`TierResolver.MsaaUnder`, `OchreCanvasScale`) |

```mermaid
flowchart TB
    L0["Plane L0 (-103..-94): Sky, Night Wash, Twinkling Stars, Real-Phase Moon"]
    L1["Plane L1 (-93..-87): Far Mountains, Orom-Bael & Ashkar-Dun (-89), Palace Front & Eastern Ridge"]
    AV["Arch View (-85): Parallax Valley Panorama Seen Through Punched L2 Arches"]
    G["King & Queen (-84): Stacked RGB+Alpha Chroma-Matted Loops (Zero Baked Stone)"]
    L2["Plane L2 (-83..-77): Punched 4K Stone Aqueduct Piers, Mend (king_deck) (-78), Nocturnal Valley Mist"]
    L3["Plane L3 (-60..-58): Mid-Terrace Town, Lit Windows, Drifting Valley Mist"]
    L4["Plane L4 (-30..+15): Walkable 60 m Bridge Street, Ishia & Kai, Hearth & Lantern Pools, Fireflies"]
    L0 --> L1 --> AV --> G --> L2 --> L3 --> L4
```

## 4. Movement, Transitions, and Invariants

- **Gameplay parity:** Ishia and Kai share one `MovementTuning` asset (`PlatformerController.cs` + `MovementModel.cs`). Personality lives strictly in animation cadence, silhouette, coat lag, and `ScarfRibbon` Verlet cloth (`VerletRope.cs` driven by `GlobalWindField`).
- **Noor's Thimbles (`StitchStep.cs` + `StitchInk.cs`):**
  - Triggered on `Q`, Left Click, or Gamepad `RB` (`never Shift`, to prevent Windows Sticky Keys prompts on repeated presses).
  - Resolves immediately on the `Update()` press frame (never queued behind `FixedUpdate` or an animation gate); chained presses interrupt cleanly without ghost steps after input stops.
  - The child's real sprite is never hidden: `StitchInk` leaves a charcoal/ochre ink husk (`OchreStitchHusk.shader`) captured from the exact departing sheet page, snaps a crackling midpoint-displaced seam (`OchreStitchInk.shader`), and carries `ScarfRibbon` without velocity pops.
- **Title transitions.** Wander leaves the HTML title for the street already in view. Sound Folio covers the title with the pencil drawing before control passes to Unity. Escape during the cover reverses the animation and restores focus. Reduced motion shortens the turn.
- **High Parapet framing:** On the overlook terrace (`VistaOverlookZone.cs`), Ishia and Kai face away over the Basin (side-on only while walking); `border_clip_audit.py` enforces zero flat-cut giant silhouettes.
- **High Parapet hold (`Rendering/RenderHolds.cs`):** while the parapet's painting stands in, the view holds the street's renderers off the screen through `Renderer.forceRenderingOff`, which only `RenderHolds` writes. The street's own systems keep switching `enabled` (the night's stalls, the porter's sacks, grass by tier) without ever drawing over the terrace, and letting go on the way down leaves each renderer as its owner set it. `StreetModel3D`'s tier hide is a hold of its own, so the two compose.

## 5. `SettingsDomain` Isolation and Bidirectional `GameControls`

```mermaid
flowchart TD
    UI["Web Title Options (webgl_living.html) or Pause Ledger (OptionsLedger.cs)"]
    Store["localStorage (ochre.options) <-> WebOptions.cs / WebSync.cs"]
    Service["SettingsService.cs (Changed SettingsDomain Bitmask)"]

    UI --> Store
    Store --> Service

    Service -->|"Audio (1)"| Audio["AudioBus / StreetMusic / WebMusic"]
    Service -->|"Graphics (2)"| Gfx["PerformanceGovernor / TextureBudget / CinemaPrint"]
    Service -->|"Display (4)"| Disp["Window / Fullscreen (Desktop)"]
    Service -->|"Controls (8)"| Ctrl["GameControls (13 Play Actions + Live Glyphs)"]
    Service -->|"Hud (16)"| Hud["UI Scale / PlaceCards / InkHud"]
    Service -->|"World (32)"| World["SceneLighting (SunHour) / GlobalWindField (WindMood)"]
    Service -->|"Accessibility (64)"| A11y["ReducedMotion / SoundCaptions"]
```

- **Strict domain isolation (`Core/Settings/GameSettings.cs`):** Changing any single option notifies only listeners subscribed to its `SettingsDomain` flag. Changing volume never re-resolves the quality tier or stalls the loader; changing graphics never resets audio or key bindings.
- **Deterministic control rebinding (`Runtime/Game/Input/GameControls.cs`):**
  - Covers 13 play actions (`left`, `right`, `jump`, `climb`, `descend`, `interact`, `stitch`, `rest`, `beckon`, `hour`, `viewfinder`, `ledger`, `postcard`) plus Reset. Pause stays fixed on `Esc` / `Start` so players cannot lock themselves out of menus.
  - Persists as a deterministic logical slot-id JSON map (never Unity's ephemeral runtime action GUIDs) shared bidirectionally between `webgl_living.html` (`ochre.options.bindings`) and `GameControls.cs`.
  - Handles atomic conflict swaps when binding an already-assigned key, yields secondary defaults (Arrow keys and `Tab`) when claimed as a primary key, rejects OS/browser reserved keys, renders AZERTY/QWERTZ physical labels, cancels cleanly on window blur, and updates live world/HUD key glyphs via `InputGlyphTracker.cs`.

### Pages, focus and Back (`Core/Ui/OptionsNav.cs`, `Core/Ui/UiRules.cs`, `Game/Menu/MenuUi.cs`)

- **Options focus by zone:** the leaf names, the leaf's lines and the footer are separate zones. Left and Right on the names turn the leaf and the focus stays there; Down or Enter go to the first line that can be changed; Up from the first line goes back to the names. Left and Right on a line only step its value. Fixed lines are passed over. The web page mirrors the same rules, and its page focus follows the zone.
- **Hover follows a moving pointer only (`HoverGate`):** after a key or the pad moves the focus, a page rebuilt or slid under a resting pointer cannot take it back. This was the cause of RIGHT on PERFORMANCE dropping into the list.
- **Backdrops (`MenuUi.Backdrop`, `OutsideDismiss`):** the Options, the Field Ledger and the Sound Folio's full-size jacket close when a press begins and ends on the dimmed backdrop, with either button. A drag that starts on the card never closes it, the card catches presses on its own paper, and nothing behind a page can be clicked through it. Unsaved Options are asked about first. The Folio Reader and the Listening Desk keep their click-to-continue, and Back leaves them.
- **One Back per key-down (`BackLatch`, `UiInput.TakeBack`):** Esc, Backspace or the pad's East close only the topmost page. Closing the Viewfinder, a folio, the Desk or the Options can never also pause or close the page under it on the same press.
- **One clock (`TimeHolds`, `WorldTime`):** the pause, the Viewfinder's Freeze and the older pause each hold the world's clock and let go of their own hold. `Time.timeScale` has one writer, and a destroyed holder lets go by itself.
- **Held directions repeat (`NavRepeat`):** one step on the press, then a steady repeat for keys, the D-pad and the stick.
- **The browser's Esc:** in full screen the browser takes Esc to leave it. The page tells the game (`MenuRoot.PagePause`) and the street pauses as the Esc meant.

## 6. Web Shell, Composited Loader, and Mobile Gate

- **Zero-stall GPU loader (`tools/web/menu/acrobat.js`, `tricks.*.css`, `shadow_tricks.py`):** 431 SDF-inked frames across 7 parkour tricks run strictly on CSS compositor `transform` and `opacity` timelines synchronized to one clock, staying smooth even during heavy WebAssembly compilation. `Spinner` lives in a sandboxed overlay isolated from option updates.
- **Desktop startup.** [The title controller](../../tools/web/title.js) starts Unity behind the title. [The web shell](../../tools/web/webgl_living.html) streams WebAssembly and inflates 13 gzip parts. Wander uses the prepared street. The film has its own button and a saved preference.
- **First walk.** The street prepares its lighting passes before entry. The browser rechecks the display interval after partial early readings. Giant video textures update only when a new drawing arrives. [Reproduction steps](../guides/TESTING_AND_QA.md#title-and-first-walk) separate download time, frame pacing and GPU cost.
- **Title input.** Selection, focus and activation have separate jobs. The browser keeps keyboard focus visible and plays the mark and cue on activation. During a stall the input guard rejects queued actions but permits delivery of a completed postcard.
- **Frame-0 mobile gate (`#mobile-gate` in `webgl_living.html`):** Layered detection checks `(pointer: coarse) && (hover: none) && !(any-pointer: fine)`, `navigator.userAgentData.mobile`, mobile/tablet UAs, and iPadOS desktop UA. Desktop and Windows touchscreen laptops bypass cleanly (`?force-desktop=1` URL override for testing); phones and tablets get the phone edition with `0 MB` of WebGL assets downloaded.
- **Phone edition (`webgl_living.html` Basin, `menu/mobile.js`, `menu/mobile.css`, stills from `tools/web/mobile_art.py`):** one open page, not a card: the Old Quarter plate and wordmark, one sentence, the 38-second trailer (YouTube) and a copy-the-desktop-link action, then two ordinary-link pages, Sound Folio (`#sound-folio`) and Films & Art (`#films-and-art`), with working Back, reload and deep links. Jackets are still pictures on touch (no tilt, depth shader or drag-to-change-track); tracks change with Previous, Next and the named list, and "View cover" opens a full-size still in a native `<dialog>`. Nothing plays or downloads media until it is asked for.
