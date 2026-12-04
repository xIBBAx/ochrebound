<div align="center">

<img src="docs/media/hero_street.jpg" alt="Ochrebound — Ishia and Kai standing on the sunlit bridge of the Old Quarter between the presshouse and the glowing Door, beneath the aqueducts, the King, and the sleeping mountain Titan Orom-Bael." width="100%" />

<br />

<img src="docs/media/wordmark_hero.jpg" alt="Ibrahim Sultan presents OCHREBOUND — To the world, for the world." width="68%" />

<p>
A hand-animated 2D platform adventure set in the sunlit Old Quarter of the Ochre Basin.<br />
Two orphans, Ishia and Kai, live beneath towering aqueducts and mountain-scale colossi in a craft town built on open street ledgers — learning tools properly and teaching their neighbors to build with what they understand.
</p>

<h3><a href="https://ochrebound.ibrahimsultan.com/">Enter the Basin &mdash; Play Live at ochrebound.ibrahimsultan.com</a></h3>

<p>
<sub>Playable <strong>Wander</strong> edition &middot; Windows, macOS, and Linux desktop or laptop browsers &middot; Physical keyboard or controller</sub><br />
<sub>Unity 6.6 URP 2D &nbsp;&middot;&nbsp; WebGL 2 &nbsp;&middot;&nbsp; HLSL &nbsp;&middot;&nbsp; Cloudflare Workers</sub>
</p>

<p>
<a href="docs/archive/world.md">The World Atlas</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/children.md">Ishia &amp; Kai</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/prototypes.md">Worlds That Came Before</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/behind-the-ink.md">Behind the Ink</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/cinematics.md">Cinematics</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/living-world.md">A Living World</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/engineering.md">Engineering</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/sound.md">Sound</a>
</p>

</div>

---

## A World Between the Pages

Every visit begins on a quiet sepia ink-and-wash Title Folio, opens through a sixty-second animated teaser, and steps onto a four-panel hand-painted street where nothing is static: pressmen pull wooden levers, anvil sparks shower beside the smith, bread glows inside the brick kiln, smoke leans with the valley wind, and colossal figures lean across the aqueducts overhead.

<p align="center">
  <img src="docs/media/title_folio.jpg" alt="Ochrebound sepia ink-and-wash Title Folio offering Story, Wander, and Options over an iron-gall illustration of the Basin and Orom-Bael." width="100%" /><br />
  <sub><em>The Title Folio — iron-gall and walnut wash on cotton-rag parchment, kept intentionally quiet so the painted street arrives with full colour.</em></sub>
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_street_walk.gif" alt="Live gameplay capture of Ishia and Kai walking past the blacksmith forge and carpenter's bench in the sunlit Old Quarter." width="100%" /><br />
      <sub><strong>The Sunlit Street</strong> — Ground-locked walk cycles past the forge and carpenter's bench, directional stone relief (<code>FacadeRelief.hlsl</code>), swaying awnings, and live cloth physics.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_stitch_ink.gif" alt="Live gameplay capture of Ishia chaining StitchInk teleports across the bridge, leaving charcoal ink husks and an indigo-black lightning seam." width="100%" /><br />
      <sub><strong>Noor's Thimbles (<code>StitchInk</code>)</strong> — Frame-0 charcoal ink husks, a tapered indigo-black seam across the page's grain, and zero-pop scarf carry through rapid chained presses.</sub>
    </td>
  </tr>
</table>

> **What is playable today vs. the wider story:** The live web edition is the playable **Wander** experience of the Old Quarter (`HeroFrame_OldQuarter`): explore all four panels, step through the laundry arch into Ishia and Kai's home, climb the dye-makers' stair to the High Parapet vista, cycle all four Hours of the Quarter, inspect landmarks, wake Comma at the presshouse, frame postcards in the Viewfinder, and record places in the Field Ledger. The multi-act narrative chapters, Listening Desk lessons, and Copyhouse finale remain documented in the story canon and are not yet playable.

---

## Ishia and Kai

Both children share identical movement responsiveness — gameplay parity is absolute; personality lives in silhouette, cadence, and cloth.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/children/ishia_canonical_sheet.jpg" alt="Ishia Sahar canonical character reference sheet showing front, side, back, and close-up facial studies in teal embroidered tunic, brass goggles, and vermilion scarf." width="100%" /><br />
      <sub><strong>Ishia Sahar, 14</strong> — Leads with head and hands, notices every altered sign and blank page, and wears her mother's knitted vermilion scarf. <a href="docs/archive/children.md">Read the full character exhibit &rarr;</a></sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/children/kai_canonical_sheet.jpg" alt="Kai Sahar canonical character reference sheet showing front, side, back, and facial studies in deep-indigo cut-down drafting coat and rust scarf." width="100%" /><br />
      <sub><strong>Kai Sahar, 16</strong> — Watchful, dryly protective, measures every plank before stepping, and wears his father's cut-down indigo drafting coat. <a href="docs/archive/children.md">Read the full character exhibit &rarr;</a></sub>
    </td>
  </tr>
</table>

---

## The Living Basin

Beyond walking the street, the Old Quarter opens vertically and inwardly: behind the laundry arch sits the siblings' sunlit room; up thirteen stone treads beside the dye vats rises the High Parapet overlooking the entire valley; and a single key shifts the light across four distinct hours of day.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/world/vista_high_parapet_day.jpg" alt="Ishia and Kai standing side by side on the High Parapet looking out over terracotta roofs, the Great Aqueducts, King, Queen, Orom-Bael, and Ashkar-Dun." width="100%" /><br />
      <sub><strong>The High Parapet</strong> — Climb the dye-makers' stair (<code>W</code>) to look out over terracotta roofs, both aqueduct tiers, and all four colossi.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/world/home_interior_room.jpg" alt="Inside Ishia and Kai's home behind the laundry arch: Kai lounging on the bed while Ishia sketches the aqueducts on a woven rug." width="100%" /><br />
      <sub><strong>Behind the Laundry Arch</strong> — Step over the threshold (<code>W</code>) into three silent living-room films while the street's score plays on.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/living/hours_4up_grid.jpg" alt="Four live lighting states at The Shared Bridge: Golden Afternoon, Early Morning with Orom-Bael sheltering the valley, Amber Dusk, and Silver Overcast." width="100%" /><br />
      <sub><strong>Hour of the Quarter (<code>H</code>)</strong> — Cycle live between Golden Afternoon, Early Morning, Amber Dusk, and Silver Overcast.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/living/feature_field_ledger.jpg" alt="Live Field Ledger overlay showing 7 of 8 walked places stamped with individual marginal sigils and ochre thumbprints." width="100%" /><br />
      <sub><strong>The Field Ledger (<code>L</code>)</strong> — Places introduce themselves only on arrival and press an ochre thumbprint into your street book.</sub>
    </td>
  </tr>
</table>

---

## The Illustrated Archive

This repository preserves the full creative and technical record of Ochrebound across eight curated exhibits — from forgotten early prototypes and rejected giant passes to normal maps, storyboards, and original score waveforms.

<table>
  <tr>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/world.md"><img src="docs/media/world/panel4_eastern_scar.jpg" alt="The World Atlas exhibit preview showing Mirek's bookstall, Walled-Up Arch, and distant colossi." width="100%" /></a><br />
      <strong><a href="docs/archive/world.md">I. The World Atlas</a></strong><br />
      <sub>Four-panel panorama, landmarks, Home, High Parapet, and the four Colossi.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/children.md"><img src="docs/media/children/ishia_turnaround_ortho.jpg" alt="Ishia and Kai exhibit preview showing full orthographic turnaround." width="100%" /></a><br />
      <strong><a href="docs/archive/children.md">II. Ishia &amp; Kai</a></strong><br />
      <sub>Orthographic turnarounds, 3D maquettes, rig repairs, and sprite atlases.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/prototypes.md"><img src="docs/media/prototypes/era3_meadow_vs_painterly.jpg" alt="Worlds That Came Before exhibit preview comparing Meadow Light and Procedural Painterly tiles." width="100%" /></a><br />
      <strong><a href="docs/archive/prototypes.md">III. Prototype History</a></strong><br />
      <sub>Gate 1, Sunlit Margin, Meadow Light, cutout giants, and rejected passes.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/behind-the-ink.md"><img src="docs/media/pipeline/facade_relief_pockets.jpg" alt="Behind the Ink exhibit preview showing FacadeRelief masks and depth ramps." width="100%" /></a><br />
      <strong><a href="docs/archive/behind-the-ink.md">IV. Behind the Ink</a></strong><br />
      <sub>Six-plane parallax, normal maps, facade relief, occluders, and typography.</sub>
    </td>
  </tr>
  <tr>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/cinematics.md"><img src="docs/media/cinematics/opening_shipped_sheet.jpg" alt="The Cinematic Archive exhibit preview showing the 8-beat opening teaser storyboard." width="100%" /></a><br />
      <strong><a href="docs/archive/cinematics.md">V. Cinematic Archive</a></strong><br />
      <sub>Shipped teaser, deleted v1 cuts, Door film, dialogue-free studies, Home films.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/living-world.md"><img src="docs/media/living/inspect_presshouse_comma.jpg" alt="A Living World exhibit preview showing Presshouse inspection slip and King pouring water." width="100%" /></a><br />
      <strong><a href="docs/archive/living-world.md">VI. A Living World</a></strong><br />
      <sub>Motion gallery of every live feature captured directly from production.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/engineering.md"><img src="docs/media/engineering/boot_timeline_diagram.png" alt="Engineering exhibit preview showing measured boot, WASM, and VRAM optimization bars." width="100%" /></a><br />
      <strong><a href="docs/archive/engineering.md">VII. Engineering</a></strong><br />
      <sub>Engine-free C# core, HLSL passes, WebGL LTO, BC7 budgets, and verification.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/sound.md"><img src="docs/media/audio/ost_waveform_lufs.png" alt="Sound and Musical Identity exhibit preview showing mastered waveform profiles." width="100%" /></a><br />
      <strong><a href="docs/archive/sound.md">VIII. Sound &amp; Score</a></strong><br />
      <sub>Original themes, LUFS mastering, seamless WebAudio handover, and CC0 foley.</sub>
    </td>
  </tr>
</table>

Browse the full index in [docs/archive/README.md](docs/archive/README.md).

---

## Worlds That Came Before

Ochrebound did not arrive in its final look on the first pass. It was rebuilt across four distinct visual eras before settling on the illustrated Old Quarter — every frame below is a real capture from the repository's milestone history.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_01_gate1.jpg" alt="Stage 1 Gate 1 blockout showing ochre stone rectangles on blank parchment." width="100%" /><br />
      <sub><strong>Stage 1 &middot; Gate 1 Blockout (20 Nov)</strong> — Ochre stone rectangles over raw parchment to prove ground-locked strides and jump arcs before environment art existed.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_02_sunlit_margin.jpg" alt="Stage 2 Sunlit Margin prototype with flat procedural facades and dialogue reading No print anywhere. It's too clean to be real." width="100%" /><br />
      <sub><strong>Stage 2 &middot; Sunlit Margin (21 Nov)</strong> — Flat procedural facades and noticeboards. Even the in-game dialogue diagnosed the look: <em>"No print anywhere. It's too clean to be real."</em></sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_03_early_plates.jpg" alt="Stage 3 early painted Hero Frame street with an opaque dark cloud masking the Titan and unfinished sky under the right bridge arch." width="100%" /><br />
      <sub><strong>Stage 3 &middot; First Painted Plates (25 Nov)</strong> — Breakthrough in atmosphere, but rough seams remained: an opaque cloud obscured Orom-Bael and untrimmed sky bled through the right bridge arch.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_04_final_street.jpg" alt="Stage 4 final shipped Old Quarter at Amber Dusk showing the dye-makers' stair, brick kiln oven, bookbinder, Queen, and Titan." width="100%" /><br />
      <sub><strong>Stage 4 &middot; Shipped Old Quarter</strong> — Complete four-panel street with <code>FacadeRelief.hlsl</code> stone depth, mountain-integrated colossi, multi-hour lighting, and full under-arch parallax.</sub>
    </td>
  </tr>
</table>

<p align="center"><sub>See the complete chronological history — including the forgotten Meadow Light rebuild, procedural 2D cutout colossus, discarded <code>StitchPixels</code> mosaic, and rejected giant passes — in <a href="docs/archive/prototypes.md"><strong>Worlds That Came Before &rarr;</strong></a></sub></p>

---

## Behind the Ink

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/pipeline/parallax_6plane_exploded.jpg" alt="Six-plane parallax decomposition splitting Hero Frame Panel I from L0 Sky through L4 Play Street to the assembled composite." width="100%" /><br />
      <sub><strong>Six-Plane Parallax</strong> — Every illustrated panel separates into depth-sorted layers (<code>L0</code>–<code>L5</code>) with matched tangent-space normal maps and foreground occluders.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_acrobat_loader.gif" alt="Shipped Shadow Ishia 7-trick parkour loader performing a speed vault, front flip, and twist flip beneath the breathing Titan." width="100%" /><br />
      <sub><strong>Composited Parkour Loader</strong> — 431 SDF-inked silhouette drawings across 7 vaults and flips running on a single CSS GPU compositor timeline, staying fluid even while WebAssembly compiles.</sub>
    </td>
  </tr>
</table>

<p align="center"><sub>Explore SAM-masked facade depth, parallax gap-fill audits, and three-channel character atlases in <a href="docs/archive/behind-the-ink.md"><strong>Behind the Ink &rarr;</strong></a></sub></p>

---

## Measured Engineering & Delivery

Every figure below was profiled against the live deployment at [`ochrebound.ibrahimsultan.com`](https://ochrebound.ibrahimsultan.com/):

| Area | Before | Shipped | How |
| :--- | :--- | :--- | :--- |
| Post-film startup wait | `30.8 s` | `3.0 s` | Raw `.wasm` streaming-compiled behind the opening teaser; 14 gzip-9 `.data` parts cached per build hash |
| WebAssembly binary size | `44.6 MB` | `22.4 MB` | `Il2CppCodeGeneration.OptimizeSize` + `DiskSizeLTO` with zero runtime frame regression |
| Street sprite VRAM | `96.5 MB` | `19.7 MB` | `−76.8 MB` saved via NPOT-m4 BC7 compression across 10 street plates; 5 hero sheets kept mip-exempt |
| Loader animation stability | Froze on option change | `0` stalls | `SettingsDomain` bitmask isolation (`Graphics` / `Audio` / `Accessibility` / `Controls`) + sandboxed `Spinner` |
| Hardware adaptation | Single fixed quality | 4 adaptive tiers | `Eco` / `Laptop Cool` / `Balanced` / `Painterly High` classifier in JS↔C# lockstep (`26/26` cases) + runtime governor |
| Desktop-first mobile gate | Full WebGL download | `0 MB` downloaded | Frame-0 parchment Desktop Edition card in portrait and landscape with copy/share actions |

<p align="center"><sub>Full shader breakdowns, local test vs. CI boundaries, and browser hardening notes live in <a href="docs/archive/engineering.md"><strong>Engineering &rarr;</strong></a></sub></p>

---

## Controls, Architecture & Local Development

All 13 play actions can be rebound in either the Web Title Options ledger or the in-game Pause Options ledger, synced bidirectionally via `localStorage` (`ochre.options`) and Unity's `SettingsService`, with atomic conflict swapping and OS/browser reserved-key protection.

<details>
<summary><strong>Default Controls Reference (13 Rebindable Actions + Pause)</strong></summary>

<br />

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

</details>

<details>
<summary><strong>Architecture &amp; Repository Layout</strong></summary>

<br />

- **Engine & Simulation:** Unity 6.6 (`6000.6.10f1`), URP 2D. `Ochrebound.Core` is engine-free C# (locomotion math, wind field, cloth simulation, hardware tiers, settings domains, control rebinding, save hardening) tested in EditMode. `Ochrebound.Game` hosts runtime scenes and behaviours; `Ochrebound.Editor` handles scene construction, import rules, and WebGL texture budgets.
- **Shaders (HLSL):** `CinemaPrint`, `FacadeRelief`, `RevealedFace`, `OchreStitchHusk`, `OchreStitchInk`, `WorldLit`, and `SpriteLitDye`.
- **Web Shell & Edge Delivery:** Self-hosted static shell (`tools/web/webgl_living.html`) packaged by `tools/web/webgl_site.py` with SHA-256 Content-Security-Policy script hashes and deployed to Cloudflare Workers Static Assets (`wrangler.jsonc`).

```text
unity/Ochrebound/        Unity 6.6 project (Core, Game, Editor, Tests, Resources, Art)
tools/web/               WebGL living shell, packager, tier parity, and loader checks
tools/art/               Character paint/pack pipeline, loader acrobatics, typography, marks
tools/qa/                Automated motion, copy, typography, docs media, and release audits
ArtDirection/            Plate direction, character sheets, acrobatics, and relief ledgers
docs/                    Story canon, art direction, licenses, and the Illustrated Archive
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
- Node.js 22+ and Cloudflare Wrangler 4

### Verification Commands
```bash
# Unity EditMode tests (local — requires Unity 6000.6.10f1)
tools/unity.sh test edit

# Cross-platform GPU/browser tier classifier parity (JS <-> C# lockstep; also runs in GitHub Actions)
node tools/web/tier_check.mjs

# Player-facing copy audit, HarfBuzz/Amiri plates, and archive media audit (no Unity license needed)
python3 -I tools/qa/copy_audit.py
python3 -I tools/art/arabic_plates.py --check
python3 -I tools/qa/docs_media_audit.py
```

### Package & Deploy WebGL
```bash
# Package a built Unity WebGL player into static edge assets (computes CSP hashes & validates fonts)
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

## Attribution & Fonts

An independent personal project by **Ibrahim Sultan**. Display, body, UI, and Arabic/Persian typography use unmodified SIL Open Font License 1.1 upstream releases (`unity/Ochrebound/Assets/Ochrebound/Fonts`: Cormorant Garamond, Newsreader, IBM Plex Sans, and Amiri). Third-party audio and asset provenance are documented in [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md).
