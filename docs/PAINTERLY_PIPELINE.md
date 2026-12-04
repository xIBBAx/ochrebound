# The painterly world: how the Sunlit Margin is drawn and lit

> **Historical Era-3 spec (22 to 23 Nov 2026):** Documents the painterly 2D revamp that evolved into the shipped Hero Frame Old Quarter (`docs/architecture/ARCHITECTURE.md`).

The owner's brief, *Ochrebound Painterly 2D Environment Revamp* (22 Nov), replaced the flat "MS Paint" look:
uniform outlines, chalk-white on every plane, a flat cobalt sky, pasted airbrush streaks, rigid boxes. This file
is how it is built now, so any new asset drops straight in.

## The boundary

Only **Ishia, Kai and the interactive doors** come out of 3D: owner-supplied 3D maquettes, rigged and rendered in Blender, then
painted into sprites. Everything else is 2D painterly:

- the sky, the far citadel and the mid aqueduct city, painted in 2D by `tools/art/plane_painter.py`;
- the near and play planes and the props, Blender blockouts repainted lineless as unlit diffuse plus a sun mask
  (`tools/art/paint.py`, world mode);
- the townsfolk, rooftop runners and the colossus, 2D cutout rigs from `tools/art/figure_painter.py`.

The heroes are baked sprites, so URP's 2D lights reach them exactly as they reach the world. One sun and one
ambient light everything, so no camera stacking is needed.

## Lighting bible

> Warm late-afternoon golden-ochre sunlight streams down from the upper left at about 35 degrees, casting cool
> indigo-violet ambient shadows across weathered limestone, with dusty amber haze separating the valley planes and
> crisp warm rims on the midground and the heroes.

The numbers live in `art/spec/world/lighting_bible.json`: sun direction and colour, ambient, rim, haze, sky and palette.

- The painters read it.
- `WorldPainterly.Lights` turns it into the scene's `SceneLighting`.
- The Blender sun in `tools/blender/render_world.py` is set to the same direction: Euler (36.87°, −55°, 0).

| Light | URP 2D blend style | Reaches |
|---|---|---|
| Ambient (indigo-violet), Global | 0, Multiply | everything lit |
| Sun (golden-ochre), Global | 2, Multiply with Mask **R** | the painted world by its sun term (`_MaskTex` R); sprites with no mask (the heroes) fully |
| Hero rim, point light following the traveller on the sun side | 3, Multiply with Mask **G** | only sprites with no mask: world masks are single-channel R, so their G is 0 |
| Lanterns, door lamps, the sunbeam on the drafting table | 0 | normal-mapped where the tile has `_NormalMap` |

`ProjectSetup` enforces blend styles 2 and 3 on every setup.

The finish is one URP volume (`WorldGrade`):

- Neutral tonemapping: URP's gentle highlight roll-off, standing in for the AgX the brief names, which URP lacks.
- A colour-script LUT (`Art/World/fx/grade_lut.png`) that pushes shadows toward indigo and highlights toward ochre.
- Light split toning.
- Restrained bloom.
- An 11 % vignette.

## Planes (sorting and depth)

One sorting layer (Default); order decides depth.

| Plane | Content | Scroll | Factor | Order | Lightness band | Material |
|---|---|---|---|---|---|---|
| 1 Sky | painted cerulean to apricot, cloud strata, CC0 clouds tinted warm, god rays | 3 % | 0.97 | −100, clouds −90 | 85–95 % | Sprite-Unlit |
| 2 Far | ridges in dusty haze, ochre strata cliffs, the plateau town, the Copyhouse on its crag | 15 % | 0.85 | −60 | 65–80 % | WorldLit_far |
| 2½ Giants | the colossus hauling its monolith, its dust | 25 % | 0.75 | −58 … −55 | (haze shader) | GiantHaze |
| 3 Mid | upper town, aqueduct (arches cut through to the far plane), Āsbād, hanji glasshouses, rooftop runners | 40 % | 0.60 | −50 (runners −49 …) | 40–65 % | WorldLit_mid |
| 4 Near | the lower town on its rock shelf | 75 % | 0.25 | −40 | - | WorldLit_near |
| (air) | sun shafts at the bible's angle | - | - | −38 | additive | GodRay |
| 5 Play | terraces (random ashlar), bridge, stairs, Pillars, stalls, props, workers | 100 % (floor-locked) | 0 | −10 … −3 | 20–85 % | WorldLit_play, Sprite-Lit, SpriteLitWind |
| 5 Townsfolk | merchants, shoppers, talkers, a carrier (Back-Active, behind the traveller) | 100 % | 0 | −40 … +30 in 8-wide bands per figure, all under the heroes' 10 | - | Sprite-Lit |
| 5 Heroes | Ishia, Kai | 100 % | 0 | 10 | full | SpriteLitDye |
| 6 Fore | dark, pre-blurred low walls, tufts, boughs and arch corners at the frame's edges | 118 % (cap 125 %) | −0.18, no vertical | 40 | 10–40 % | WorldLit_fore |

Adjacent background scroll rates differ by at least about 1.5×. The value bands are set per plane in
`art/spec/world/plane_looks.json` (saturation, contrast, lift, brightness, haze, base mist).

`tools/art/plane_preview.py OUT.png X,X --grey` renders the stack at gameplay framing, without Unity and in
greyscale, to check the separation.

## Systems

| System | Where |
|---|---|
| UV-masked wind sway (anchor, bend exponent, gust along x, flutter), one global wind vector | `Shaders/SpriteLitWind.shader`, `WindSway.hlsl`, `WindService` |
| Additive scrolling-noise god rays | `Shaders/GodRay.shader`, `WorldFx` |
| Painted world under the lights plus value band and base mist | `Shaders/WorldLit.shader` |
| Giant: vertical haze along its body plus backlit rim toward the sun | `Shaders/GiantHaze.shader` |
| Anti-nausea parallax (floor-locked play plane, foreground ≤ 1.25×) | `ParallaxLayer`, `WorldBuilder` |
| Shared lighting controller | `SceneLighting`, `WorldPainterly.Lights` |
| Giant footfall: dust plume, monolith skid, low rumble (`giant_step`), cloth nudge (`WindSway.Nudge`), camera micro-shake (`CameraNudge`, off with Reduced motion) | `GiantStride` |
| 2D skeletal figures (one skeleton, skins swap) | `CutoutRig`, `Townsfolk`, `RooftopRunner`, `WorldLife` |

## Asset production checklist (2D)

1. **Paint unlit.** Paint brushwork, pigment, cracks and local colour, with no baked directional highlight. The sun's
   n·l and cast shadows go in a separate single-channel mask (R = 1 sunlit, 0 in shade): `<name>_m.png`.
2. **Use no outlines on the environment.** Read forms by value, temperature and edge quality: loose far, firm near.
3. **Respect the value band.** Paint in the full range; `plane_looks.json` holds each plane in its band. Check with
   `plane_preview.py --grey`.
4. **Tiles are 1024 px, painted with a margin and cropped.** Noise and brushwork are sampled in world metres, so
   neighbours match. Keep one-off landmarks out of anything that repeats.
5. **Use the plane's pixels per metre.** Far 96, mid 112, play/near 192 (Blender), foreground 64 (pre-blurred); props
   are 192. `world_art.json` carries it per plane, and `WorldBuilder` imports with it.
6. **Normal maps are optional.** They come from Blender's normal pass, so Laigter is not needed; add one only where a
   lantern or lamp should model the surface. Import them as Normal Map and they go to `_NormalMap`.
7. **Import masks as Single Channel (Red), sRGB off.** `WorldPainterly.Import` sets this and wires `_MaskTex`.
8. **Figures** are parts on the shared skeleton (`figure_painter.py`): top-lit and flip-safe, no outlines, one draw
   band each.
9. **Licences:** every outside source is recorded in `docs/ASSET_LICENSES.md` (CC0 only).

Rebuild: `tools/art/plane_painter.py sky far mid fore lut`, `figure_painter.py`, the Blender render plus
`world_repaint.sh frames_painterly`, then `world_export.py --src frames_painterly --keep-meta --look painterly
--layers near,play,props --no-sky`. Finish with `WorldBuilder.Build` in the editor.
