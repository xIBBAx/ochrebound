<div align="center">

<img src="docs/media/hero_street.jpg" alt="Ochrebound — The sunlit Old Quarter of the Ochre Basin, with Ishia and Kai standing between the presshouse and the Door beneath the aqueducts and the sleeping Titan." width="100%" />

<br />

<h1>OCHREBOUND</h1>

<p><em>To the world, for the world.</em></p>

<p>
A hand-animated 2D platform adventure set in the sunlit Old Quarter of the Ochre Basin.<br />
Two orphans, Ishia and Kai, find a way to talk to another world's tools, learn them properly, and teach their town to build with what they understand.
</p>

<p>
<strong><a href="https://ochrebound.ibrahimsultan.com/">Play Live at ochrebound.ibrahimsultan.com</a></strong><br />
<sub>Built for Windows, macOS, and Linux desktop or laptop browsers &middot; Physical keyboard or controller</sub>
</p>

<p>
<sub>Unity 6.6 URP 2D &nbsp;&middot;&nbsp; WebGL 2 &nbsp;&middot;&nbsp; HLSL &nbsp;&middot;&nbsp; Cloudflare Workers</sub>
</p>

</div>

---

## Inside the Old Quarter

The playable **Wander** edition opens from a sepia ink-and-wash Title Folio into an animated opening teaser, then steps directly onto the four-panel painted street of the Old Quarter (`HeroFrame_OldQuarter`).

<p align="center">
  <img src="docs/media/title_folio.jpg" alt="Ochrebound sepia ink-and-wash Title Folio with Story, Wander, and Options." width="100%" /><br />
  <sub><em>The Title Folio — an iron-gall and walnut wash study of the Basin on parchment, deliberately distinct from the painted street behind it.</em></sub>
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_street_walk.gif" alt="Ishia and Kai walking past the blacksmith forge and carpenter's bench in the sunlit Old Quarter." width="100%" /><br />
      <sub><strong>The Sunlit Street</strong> — Ground-locked locomotion past the forge and carpenter's bench, directional stone relief (<code>FacadeRelief.hlsl</code>), swaying awnings, and live cloth physics.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_stitch_ink.gif" alt="Ishia chaining StitchInk teleports across the bridge, leaving charcoal ink husks and an indigo-black lightning seam." width="100%" /><br />
      <sub><strong>StitchInk Teleportation</strong> — Frame-0 charcoal ink husks, a tapered indigo-black lightning seam, directional impact slash, and zero-pop <code>ScarfRibbon</code> carry across rapid chains.</sub>
    </td>
  </tr>
</table>

- **Painted four-panel street and colossi:** Illustrated 2D plates composited with parallax facade relief, warm cinema film grain, animated craftspeople, chimney smoke, and the helping and laughing Giants woven into the distant mountain haze across the aqueducts.
- **Ground-locked movement and depth climbs:** Dense walk cycles driven by real ground distance so feet never skate, paired with short jumps, depth climbs through the laundry arch into Ishia and Kai's home (`HomeArch` / `HomeFilm`), and a climb up the dye-makers' stair onto the High Parapet overlook (`DepthClimbPath`).
- **Atmosphere, framing, and keepsakes:** Switch **Hour of Day** live between *Golden Afternoon*, *Early Morning*, *Amber Dusk*, and *Silver Overcast*; shape **Basin Wind** moods; compose still frames through the interactive **Viewfinder**; export signed PNGs with **Keep a Postcard**; and read street notes in the **Field Ledger**.

---

## Evolution of the Street

Ochrebound went through multiple full visual and technical rebuilds before settling on the shipped look. Every frame below is an unaltered capture from the repository's actual milestones and build archives.

### 1. From Blockout and Procedural Facades to Illustrated Plates

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_01_gate1.jpg" alt="Stage 1 Gate 1 prototype showing ochre stone rectangles on blank parchment." width="100%" /><br />
      <sub><strong>Stage 1 &middot; Gate 1 Blockout</strong> — Ochre stone rectangles over raw parchment to prove locomotion, jump arcs, and ground-lock curves before any environment art.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_02_sunlit_margin.jpg" alt="Stage 2 Sunlit Margin prototype with flat procedural architecture and dialogue reading No print anywhere. It's too clean to be real." width="100%" /><br />
      <sub><strong>Stage 2 &middot; Sunlit Margin</strong> — Flat procedural facades and noticeboards. Even the in-game dialogue summed up the problem: <em>"No print anywhere. It's too clean to be real."</em></sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_03_early_plates.jpg" alt="Stage 3 early painted Hero Frame integration showing a dark opaque cloud over the Titan and unfinished sky under the right bridge arch." width="100%" /><br />
      <sub><strong>Stage 3 &middot; First Painted Plates</strong> — Breakthrough in tone, but rough seams remained: an opaque cloud masked the sleeping Titan and untrimmed sky bled through the right bridge arch.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_04_final_street.jpg" alt="Stage 4 final shipped Old Quarter at Amber Dusk showing the dye-makers' stair, glowing bakery oven, bookbinder, Queen, and Titan." width="100%" /><br />
      <sub><strong>Stage 4 &middot; Shipped Old Quarter</strong> — Complete four-panel street with <code>FacadeRelief.hlsl</code> directional masonry lighting, mountain-integrated colossi (Titan, King, Queen), multi-hour grading, and full under-arch depth.</sub>
    </td>
  </tr>
</table>

### 2. Teleportation — Pixel Mosaic vs. StitchInk

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_stitch_cells.jpg" alt="Discarded StitchPixels teleport turning Ishia into square pixel blocks." width="100%" /><br />
      <sub><strong>Before &middot; <code>StitchPixels</code></strong> — An early square cell-mosaic breakup clashed visually with hand-inked linework and gouache surfaces.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_stitch_ink.jpg" alt="Shipped StitchInk teleport leaving charcoal husks of Kai and Ishia linked by a dark lightning seam." width="100%" /><br />
      <sub><strong>Shipped &middot; <code>StitchInk</code></strong> — Replaced with two-pass charcoal ink husks (<code>OchreStitchHusk</code>), an organic ink-and-indigo lightning seam (<code>OchreStitchInk</code>), and a locked trailing scarf.</sub>
    </td>
  </tr>
</table>

### 3. Loading Stage — Vector Prototype vs. Composited Parkour

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_loader_early.jpg" alt="Early rigid-limb vector acrobat prototype leaping toward a plain stone pillar." width="100%" /><br />
      <sub><strong>Before &middot; Articulated Vector Rig</strong> — Stiff procedural limbs and geometric props felt disconnected from Ishia's animated silhouette.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_acrobat_loader.gif" alt="Shipped Shadow Ishia 7-trick parkour loader performing a speed vault, front flip, and twist flip beneath the breathing Titan." width="100%" /><br />
      <sub><strong>Shipped &middot; 7-Trick Shadow Ishia</strong> — 431 SDF-inked silhouette drawings across 7 vaults and flips driven on a single CSS GPU compositor timeline, staying smooth even while WebAssembly compiles.</sub>
    </td>
  </tr>
</table>

---

## Interface, Controls & Platform Craft

All 13 play actions can be rebound from either the **Web Title Options** ledger or the **in-game Pause Options** ledger. Rebinding stays synchronized bidirectionally between `localStorage` (`ochre.options`) and Unity's `SettingsService`, swaps conflicting keys atomically, blocks OS/browser-reserved keys (`Esc`, `F1–F12`, `Shift`, `Caps Lock`, `Num Lock`, `Meta`), and updates in-world glyphs immediately.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/ui_controls_web.jpg" alt="Web Title Options Controls ledger demonstrating atomic key swap between Jump and Stitch ahead." width="100%" /><br />
      <sub><strong>Web Title Ledger</strong> — Rebind before launching the engine; assigning an occupied key swaps both bindings cleanly.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/ui_controls_ingame.jpg" alt="In-game Unity Pause Options Controls ledger over the sepia-frozen Old Quarter." width="100%" /><br />
      <sub><strong>In-Game Pause Ledger</strong> — Identical parchment layout inside Unity WebGL with live two-way sync back to the web shell.</sub>
    </td>
  </tr>
</table>

<p align="center">
  <img src="docs/media/ui_mobile_gate.jpg" alt="Handcrafted Desktop Edition gate displayed on phones in portrait and landscape orientations." width="100%" /><br />
  <sub><em><strong>Frame-0 Mobile Gate</strong> — Handheld browsers receive an editorial parchment card in portrait or landscape before a single megabyte of WebGL data downloads, with one-tap copy and share actions for opening on desktop.</em></sub>
</p>

### Default Controls

| Action | Default Keyboard | Alternate | Controller |
| :--- | :--- | :--- | :--- |
| Walk left / right | `A` / `D` | `←` / `→` | Left stick / D-pad |
| Jump | `Space` | — | `A` / `Cross` |
| Climb / Enter | `W` | `↑` | D-pad Up |
| Come down / Leave | `S` | `↓` | D-pad Down |
| Look, read | `E` | — | `X` / `Square` |
| Stitch ahead | `Q` | Left click | `RB` / `R1` |
| Rest, gaze | `R` | — | — |
| Beckon | `C` | — | — |
| Hour of Day | `H` | — | — |
| Viewfinder | `V` | — | — |
| Field Ledger | `L` | `Tab` | — |
| Keep a Postcard | `P` | — | `Y` / `Triangle` |
| Pause *(fixed)* | `Esc` | — | `Start` / `Options` |

---

## Measured Engineering & Delivery

Every optimization below was profiled and verified against the live deployment at [`ochrebound.ibrahimsultan.com`](https://ochrebound.ibrahimsultan.com/):

| Area | Before | Shipped | How |
| :--- | :--- | :--- | :--- |
| Post-film startup wait | `30.8 s` | `3.0 s` | Raw `.wasm` streaming-compiled behind the opening film; gzip-9 `.data` parts cached per build hash |
| WebAssembly binary size | `44.6 MB` | `22.4 MB` | `Il2CppCodeGeneration.OptimizeSize` + `DiskSizeLTO` with zero runtime frame regression |
| Street sprite VRAM | `96.5 MB` | `19.7 MB` | `−76.8 MB` saved via NPOT-m4 BC7 compression across 10 street sprites; 5 hero sheets kept mip-exempt |
| Loader animation stability | Froze on option change | `0` stalls | `SettingsDomain` bitmask isolation (`Graphics` / `Audio` / `Accessibility` / `Controls`) + sandboxed `Spinner` |
| Hardware adaptation | Single fixed quality | 4 adaptive tiers | `Eco` / `Laptop Cool` / `Balanced` / `Painterly High` classifier in JS↔C# lockstep (`26/26` cases) + runtime governor |
| Automated verification | Manual smoke checks | Full CI + live E2E | `156` EditMode tests, PlayMode integration checks, `17/17` loader checks, `13/13` live control-rebind checks |

---

<details>
<summary><strong>Architecture &amp; Repository Layout</strong></summary>

<br />

- **Engine & Simulation:** Unity 6.6 (`6000.6.10f1`) with URP 2D. `Ochrebound.Core` is engine-free C# (movement tuning, ground-locked stride math, wind field, cloth simulation, quality tiers, settings domains, camera focus) and fully EditMode unit-tested. `Ochrebound.Game` hosts the Unity runtime; `Ochrebound.Editor` manages scene building, asset import, and WebGL BC7/mipmap budgets.
- **Shaders (HLSL):** `CinemaPrint`, `FacadeRelief`, `OchreStitchHusk`, `OchreStitchInk`, and `SpriteLitDye`.
- **Web Shell & Edge Delivery:** Self-hosted static shell (`tools/web/webgl_living.html`) packaged by `tools/web/webgl_site.py` with computed SHA-256 Content-Security-Policy script hashes, self-hosted Cormorant subsets, and Cloudflare Workers Static Assets (`wrangler.jsonc`).

```text
unity/Ochrebound/        Unity 6.6 project (Core, Game, Editor, Tests, Resources, Art)
tools/web/               WebGL living shell, site packager, tier parity, and loader checks
tools/art/               Character paint/pack pipeline, loader acrobatics, typography, and marks
tools/qa/                Automated motion, dye, typography, copy, and release verification gates
ArtDirection/            Plate direction, character sheets, acrobatics, and relief ledgers
docs/                    Story canon, art direction, cinematic notes, licenses, and showcase media
wrangler.jsonc           Cloudflare Workers Static Assets deployment configuration
```

Further reading: [docs/STORY.md](docs/STORY.md) · [docs/ART_DIRECTION.md](docs/ART_DIRECTION.md) · [docs/CINEMATIC_DIRECTION.md](docs/CINEMATIC_DIRECTION.md) · [AGENTS.md](AGENTS.md)

</details>

<details>
<summary><strong>Local Development, Packaging &amp; Verification</strong></summary>

<br />

### Prerequisites
- Unity `6000.6.10f1` with WebGL Build Support
- Python 3.12 (`numpy`, `pillow`, `scipy`, `uharfbuzz`, `freetype-py`, `fonttools`)
- Node.js 22+ and Cloudflare Wrangler 4 (for packaging verification and edge deployment)

### Test & Verify
```bash
# Unity EditMode tests (Core, SettingsDomain, HardwareTier, ControlsRebind, StitchHusk)
tools/unity.sh test edit

# Cross-platform GPU/browser hardware tier parity (JS <-> C# lockstep)
node tools/web/tier_check.mjs

# Player-facing copy audit and HarfBuzz/Amiri Arabic plate verification
python3 -I tools/qa/copy_audit.py
python3 -I tools/art/arabic_plates.py --check
```

### Package & Deploy WebGL
```bash
# Package a built Unity WebGL player into static edge assets (generates CSP hashes & verifies font coverage)
python3 -I tools/web/webgl_site.py \
  --build <path-to-unity-webgl-build> \
  --out ../ochrebound-web/dist \
  --template webgl_living.html \
  --film web_cinematic/opening_cinematic.mp4 \
  --title ArtDirection/hero_frame/plate_clean.png \
  --menu-music audio/ost/ochrebound_menu_theme.ogg \
  --streaming-dirs giants,home

# Deploy packaged static assets via Cloudflare Workers
npx --yes wrangler@4 deploy --config wrangler.jsonc
```

</details>

---

## Licensing & Attribution

An independent personal project by Ibrahim Sultan; not affiliated with or endorsed by Anthropic, OpenAI, or Anomaly. Fonts are licensed under SIL OFL 1.1 (`unity/Ochrebound/Assets/Ochrebound/Fonts`). Full third-party asset sources, attributions, and licenses are documented in [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md).
