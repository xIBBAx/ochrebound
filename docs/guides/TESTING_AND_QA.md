# Testing and QA

Verification gates for Ochrebound, split by what runs in GitHub Actions (no Unity license required) and what runs locally with Unity `6000.6.10f1` or a browser.

## Title and first walk

Use a packaged release in a fresh desktop browser profile. Record the commit, build identifier, device, refresh rate, viewport, pixel ratio and graphics settings. Keep screen recording and video editors out of timing runs. [17 December results](../../CHANGELOG.md#what-changed-under-the-hood) include the remaining native 4K misses.

1. **Boot.** Time navigation to menu readiness separately from activation to movement. Visit again with the same cache. Check the tab title, console, content security policy and layout shifts.
2. **Framing.** Open Wander by day and at night. At 2560 × 1187 and at 125% scale, watch the left edge of the print shop, the bridge and the distant roofs from the title until the children can walk. Repeat at 16:9 and 16:10. Check for an exposed edge, a backwards camera step or a canvas resize.
3. **Input.** Hover the five footer actions, then move through them by keyboard. Check the dots beside the links, keyboard focus and the space for eight place marks. Hover must stay quiet. Activate a menu item once and check for a single mark and cue. Verify Sound Folio, an early Escape, a normal return, reopening, and reduced motion.
4. **Recovery.** Interrupt the title and Folio in a test browser. Check that Ishia appears, control returns and the interrupted press never fires later. Repeat while saving a postcard. Verify the optional film both from the footer and with the saved film preference.
5. **Timing.** Start cold with pointer, Enter and Space at each hour under test. Check the first 1,800 ms of draws and browser animation frames. Require p99 at most 18.5 ms, peak at most 24 ms and movement in 1,480 to 1,600 ms. Record each failure even if a retry passes.
6. **GPU.** At native 3840 × 2160 with 4× MSAA, measure at least 360 valid GPU frames each for the title, idle camera and street, in daylight and at night. Record each median against 14.7 ms. A passing median cannot establish that the first walk met the frame limits.

## 1. Fast Checks (Run in GitHub Actions `checks` Workflow)

Every push to `main` and every pull request runs the `content` job in `.github/workflows/checks.yml`:

| Gate | Command | What It Checks |
| :--- | :--- | :--- |
| Documentation, links, media, and `.meta` pairing | `python3 -I tools/qa/docs_media_audit.py` | Relative links across all Markdown docs, showcase image integrity/size/SHA-256 uniqueness/alt text, `MANIFEST.json` parity, low em-dash budget, banned AI-slop clichés, personal paths, vendor names, and Unity `.meta` pairing under `unity/Ochrebound/Assets/` |
| Player-facing copy audit | `python3 -I tools/qa/copy_audit.py` | Scans C# runtime strings, `.unity` scenes, and `art/spec/world/places.json` for placeholders, stock marketing phrases, shouting, and accidental duplicates |
| Arabic and Persian plates | `python3 -I tools/art/arabic_plates.py --check` | Verifies HarfBuzz + Amiri rendered place-name plates match `art/spec/world/places.json` (`8/8` current) |
| Hardware tier parity (JS <-> C#) | `node tools/web/tier_check.mjs` | Runs `26` GPU/browser fixtures against both `tools/web/menu/tiers.js` and `Ochrebound.Core.Performance.QualityTiers` logic to enforce exact lockstep classification |

## 2. Unity Test Suites (Local or GameCI)

The `unity` job in `.github/workflows/checks.yml` runs automatically when `UNITY_LICENSE`, `UNITY_EMAIL`, and `UNITY_PASSWORD` secrets are configured. Locally, run via `tools/unity.sh`:

```bash
tools/unity.sh test edit   # EditMode suite (35 files, 293 tests)
tools/unity.sh test play   # PlayMode suite (graphical Editor recommended for WaitForEndOfFrame tests)
```

### EditMode Coverage (`unity/Ochrebound/Assets/Ochrebound/Tests/EditMode/`)

- **Engine-free Core:** `MovementTests`, `WallContactTests`, `WindAndClothTests`, `CameraFocusTests`, `HardwareTierTests`, `SettingsDomainTests`, `SettingsTests`, `ProgressionTests`, `EconomyInvariantTests`, `SaveHardeningTests`, `ArabicShaperTests`, `AtelierTests`, `CinemaTests`, `FilmCatalogTests`, `ParityTests`, `WorldStageTests`
- **Controls, Night, and Rendering:** `ControlsRebindTests` (21 tests covering 13 play actions, atomic swaps, secondary arrow/Tab yielding, reserved-key rejection, JSON persistence), `NightModeTests` (lunar phase math, meteor shower calendar, luminous night shaders, empty night stalls, chroma-matted giant night loops, valley mist), `VistaWindowTests` (the High Parapet's 87 lit windows: each on a window of the painting, none in the sky behind its cut-out skyline), `StreetWindowTests` (the street's 20 lit windows: each on its panel's window with a dark opening for the shaped light, the panels read from the scene, the baked list in agreement, a household behind every lit window), `TownNightTests` (the quarter's night house by house: never all dark, one lamp out at a time, nobody in bed at nightfall on any day of the year, the bakers up before every dawn, the better lamps up later, the player's night playing its arc and holding, figures at the window never appearing inside the glass), `RenderHoldsTests` (a held renderer stays off the screen whatever its own switch does, holders compose, letting go switches nothing on), `StitchHuskTests`, `CinemaPrintTests`, `FacadeReliefDataTests`, `DyeTests`, `FontCoverageTests`

### PlayMode Coverage (`unity/Ochrebound/Assets/Ochrebound/Tests/PlayMode/`)

- `StitchFrameTests`: Verifies `StitchStep` and `StitchInk` frame-0 teleport timing, husk capture, and zero-pop scarf carry (`5/5` tests).
- `LiveStreetTests`: End-to-end Old Quarter street assertions (`45` tests), including `TheHighParapetHoldsTheStreetThroughEveryHourAndPicture`, `TheStreetAndHomeKeepTheirPictureThroughEveryHourAndQuality`, `NightFallsOnTheWholeStreetAndTheDayComesBackWhole`, `EachSettingTouchesOnlyItsOwnDomain`, and `RebindingStitchKeyMovesStitchAndUpdatesGlyphs`.
- `MenuLayersTests` (`14`), `ChapterOneTests` (`9`), `SoundFolioTests` (`4`) and `TextNeverCollides` (`5`): the menus' layers and Back, Chapter 1 on a sandboxed story, the Sound Folio, and text that never overlaps at five screen sizes.
- `PlayerFacingTests` and `ThresholdEndingTests`: load the earlier Sunlit Margin scene and are not part of the live game's gate.

## 3. Full Local Gate Script (`tools/verify_all.sh`)

Runs setup, Unity EditMode and PlayMode suites, typography audit, dye check, motion gate, opening edge check, Arabic plates, copy audit, Windows build, and release check in one pass:

```bash
tools/verify_all.sh --quick   # Skip scene setup and Windows build
tools/verify_all.sh           # Full suite including setup, build, and release_check.py
```

Key numeric art and build gates invoked by `verify_all.sh` or directly:

| Gate | Command | Checks |
| :--- | :--- | :--- |
| Typography | `tools/unity.sh typeaudit && python3 -I tools/qa/type_check.py` | XAG size floor (720p/1080p), hairlines `>= 0.5 px`, contrast `>= 4.5:1` body / `>= 3:1` display, glyph coverage, zero overlap across `4:3` to `21:9` |
| Dyes | `python3 tools/qa/dye_check.py` | Evaluates `SpriteLitDye` formula across every shipped drawing and dye for coverage, ink protection, shading, and contrast |
| Motion | `python3 tools/qa/motion_gate.py` | Support-foot skate, pelvis bounce, duty factor, arm swing, trunk lean, hip pops, jump arcs |
| Border clipping | `python3 tools/qa/border_clip_audit.py` | Verifies no giant or flipbook silhouette is flat-cut at any frame edge |
| Chroma giant matte QA | `python3 -I tools/art/giant_matte.py qa G1` | Generates 4-panel active-motion QA sheets (raw chroma, alpha matte, despilled over midnight sky, occluded behind 4K stone aqueduct) enforcing `border_px == 0` |
| Release guard | `python3 -I tools/qa/release_check.py` | Confirms `DevWorldStage` dev hooks are compiled out of release players |

## 4. Web Shell and Live GPU Checks

- **Loader sandbox audit:** `node tools/web/loader_check.cjs` tests the GPU-composited `acrobat.js` / `tricks.*.css` loader under strict CSP, verifying zero animation freezes across option changes and state transitions (`17/17` checks).
- **Tab-switch visibility testing gotcha:** Playwright's CDP automation flags can spoof `document.visibilityState === "visible"` even when switching browser tabs. Verify real OS tab-switch suspend/resume behavior (`Ctrl+T` / `Ctrl+W`) in plain Chrome with raw WebSocket `Runtime.evaluate`, not Playwright's default automation mode.
- **Live mobile gate and controls checks:** Verify handheld viewports render `#mobile-gate` at Frame 0 with zero WebGL `.wasm`/`.data` downloads, and verify Windows touchscreen laptops (`any-pointer: fine`) bypass the gate cleanly.
