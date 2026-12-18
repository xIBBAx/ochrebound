<div align="center">

<img src="docs/media/hero_street.jpg" alt="Ochrebound: Ishia and Kai on the sunlit bridge of the Old Quarter, beneath the aqueducts, the King, and the sleeping mountain Orom-Bael." width="100%" />

# Ochrebound

A painted 2.5D exploration game you play in the browser (Wander is open now; story chapters are in production). Two orphans, Ishia and Kai, live in the Old Quarter of the
Ochre Basin, under the giants who keep their city. Made by [Ibrahim Sultan](https://ibrahimsultan.com) on a laptop
with a GTX 1660 Ti.

### [Play in your browser at ochrebound.ibrahimsultan.com](https://ochrebound.ibrahimsultan.com/)

Desktop or laptop, keyboard or controller, nothing to install. [Project page](https://ibrahimsultan.com/ochrebound) · [Field Guide](https://docs.ochrebound.ibrahimsultan.com) · [Credits](CREDITS.md)

<a href="https://github.com/xIBBAx/ochrebound/actions/workflows/checks.yml"><img src="https://github.com/xIBBAx/ochrebound/actions/workflows/checks.yml/badge.svg" alt="Checks" /></a>
<a href="LICENSE"><img src="https://img.shields.io/badge/code-MIT-9A3B22.svg" alt="Code: MIT" /></a>
<a href="ASSET_LICENSE.md"><img src="https://img.shields.io/badge/art%20%26%20story-All%20Rights%20Reserved-5C4738.svg" alt="Art and story: All Rights Reserved" /></a>

</div>

## What is in Phase 1

Choose **Wander** to explore the Old Quarter. Walk the length of the street, step through the laundry arch
to visit the siblings' home, or climb the dye-makers' stair to the High Parapet. Stay for all five hours
of light and watch the windows go dark across the valley.

**Sound Folio** plays each piece of the score on its own machine. **Opening film** plays the 62-second film and dissolves into the live title. A five-second choir teaser plays on a first visit and returns after 14 days.
**Story Chapters** stays locked while the story is in production.

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/media/live_stitch_ink.gif" alt="Live capture: Ishia stitching ahead across the bridge, leaving charcoal ink husks and an indigo seam." width="100%" /><br />
      <sub>Stitch (<code>Q</code>): she cuts ahead along the page and leaves ink husks behind.</sub>
    </td>
    <td width="50%" valign="top">
      <img src="docs/media/night_parapet_r7.jpg" alt="Night from the High Parapet: Ishia and Kai under a crescent moon, the King, the Queen, Orom-Bael and Ashkar-Dun above the lit windows of the valley." width="100%" /><br />
      <sub>Night of the Basin from the High Parapet (<code>H</code> cycles the hours).</sub>
    </td>
  </tr>
</table>

The world, the characters and every chapter are written up in the [Field Guide](https://docs.ochrebound.ibrahimsultan.com)
and the [Illustrated Archive](docs/archive/world.md).

## Measured

Profiled against the live site on a GTX 1660 Ti laptop in Chrome. How each was done is in
[Engineering](docs/archive/engineering.md) and the Field Guide's [web pages](docs/web/boot.mdx).

| | Before | Now | How |
| :--- | :--- | :--- | :--- |
| Wait after the opening film | 30.8 s | 2.8 s | Raw `.wasm` streamed and compiled while the film plays; `.data` in gzip parts cached per build |
| WebAssembly | 44.6 MB | 22.8 MB (8.2 MB on the wire) | IL2CPP `OptimizeSize`, `DiskSizeLTO`, high stripping; the edge compresses it |
| Street sprite VRAM | 96.5 MB | 19.7 MB | BC7 on odd-sized painted plates, mipmaps off where they never minify |
| Late frames | up to 35 % | under 1.1 % | Frame caps actually applied; Painterly High holds 72 fps by day |
| Phones | full download | 0 MB | A card on the first frame asks for a computer before any engine file is requested |

377 Unity tests: 295 EditMode and 82 PlayMode in the live game. One of them holds Ishia's cloth scarf within
5 mm of her drawn neck on every frame of a rapid stitch. Another climbs to the High Parapet, turns every hour and
every picture setting, and fails if a single piece of the street draws over the view.

## Controls

`A` `D` walk, `Space` jump, `W` climb or enter, `S` come down, `E` look, `Q` stitch, `H` hour, `L` field ledger,
`V` viewfinder, `P` postcard, `Esc` pause. All of them can be rebound; controllers work.

## Build and test

You need Unity `6000.6.10f1`, Git LFS, Python 3.12 and Node 22. Setup is in [Development](docs/guides/DEVELOPMENT.md),
the web release in [Build and Deploy](docs/guides/BUILD_AND_DEPLOY.md), the suites in [Testing and QA](docs/guides/TESTING_AND_QA.md).

```bash
git lfs install && git clone https://github.com/xIBBAx/ochrebound.git
cd ochrebound

# checks that run without a Unity licence (also in CI)
python3 -I tools/qa/docs_media_audit.py
python3 -I tools/qa/copy_audit.py
node tools/web/tier_check.mjs

# Unity EditMode tests
tools/unity.sh test edit
```

The code is laid out in [Architecture](docs/architecture/ARCHITECTURE.md). The craft is also packaged as an MIT
skill for coding agents: [`skills/ochrebound-2d-webgl-craft`](skills/ochrebound-2d-webgl-craft/SKILL.md).

## Licence and credits

Code, shaders and tools are [MIT](LICENSE). The art, story, characters, films, music, covers and the Ochrebound
name are [All Rights Reserved](ASSET_LICENSE.md). The tools used to make the game are in [CREDITS.md](CREDITS.md),
third-party assets in [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md). Before a pull request, read
[CONTRIBUTING.md](CONTRIBUTING.md); security reports go by [SECURITY.md](SECURITY.md).
