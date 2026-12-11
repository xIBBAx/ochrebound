# Credits

**Ochrebound** is made by [Ibrahim Sultan](https://ibrahimsultan.com): story, world, art direction, design, code and
release. It was built on a laptop with a GTX 1660 Ti.

## Engine and hosting

| Tool | Used for |
| :--- | :--- |
| Unity 6.6 (URP 2D, WebGL 2) | The game, its editor tools and its tests |
| Blender | Rigging Ishia and Kai and rendering their drawings' passes |
| Cloudflare Workers | Serving the web build at ochrebound.ibrahimsultan.com |
| Mintlify | The Field Guide at docs.ochrebound.ibrahimsultan.com |
| FFmpeg | Film, loop and music cuts |

## Image, video and model tools

| Tool | Used for |
| :--- | :--- |
| ChatGPT Images | The painted street panels and their extensions, the loader's redrawn runner, Sound Folio jackets |
| Nano Banana 3 (Google AI Studio) | Giant, near-plane and night paintings in the graphics pass, Sound Folio jackets |
| Google Flow | The living loops (street workers, the King, the Queen, Orom-Bael) and the opening film |
| Google Lyria | The score, OCHRE-01 to OCHRE-07, picked, looped and mastered with `tools/audio` |
| Tripo3D | The 3D maquettes of Ishia and Kai that the Blender rigs are built on |
| Mixamo | Motion for the loader's parkour runner |
| SAM 2.1, Depth Anything V2, LaMa | Masks, depth and fills in the art pipeline (`tools/art`) |

Every generated picture was cut, graded, layered and placed by the pipeline in `tools/art` and checked in the
running game before it shipped.

## Engineering

| Tool | Used for |
| :--- | :--- |
| Claude (Claude Code) | Pair programming on the C#, HLSL, web page, tools, tests and docs |
| Gemini | Second-opinion reviews of changes before release |

## Third-party assets

Fonts, CC0 sounds and textures, and libraries are listed with their licences in
[docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md).

## Licences

Code: [MIT](LICENSE). Art, story, characters, films, music and the Ochrebound name: [All Rights Reserved](ASSET_LICENSE.md).
