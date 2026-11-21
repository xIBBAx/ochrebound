# Art direction

Ochrebound looks like a living illuminated manuscript: gouache washes on cotton-rag paper, dip-pen ink,
warm sunlit and candlelit light. 3D exists only as a maquette for drawing; the player never sees CGI.

## The identity, in rules

- **Paper first.** One cold-press cotton-rag grain, anchored in world space (it never swims with the camera),
  under gameplay and cinematics alike.
- **Gouache, not gradients.** Light is painted in a few tones (light, mid, shadow, a lifted highlight), with
  shadows tinted per material (cool for cloth, warm for skin and scarf), never a smooth CGI falloff.
- **Ink with weight.** Silhouette lines heavier than interior lines; interior lines where materials meet or
  form folds sharply. No line on soft forms that do not need one.
- **Readable at play size.** A character is about 25% of a 1080p screen (camera orthographic size 3.0).
  Every pose must read as a silhouette at that size: hands visible and shaped, face in three-quarter view.
- **Restraint.** No bloom, no lens flares, no particle spam, no glow UI, no comic panels or speech bubbles.
  Motion has a reason; stillness is allowed.

## Characters

Designs follow the owner's reference sheets and docs/STORY.md. Where they differ, the story bible wins
(Kai wears round brass spectacles, not goggles).

| | Ishia Sahar, 14 | Kai Sahar, 16 |
|---|---|---|
| Height | 1.50 m | 1.64 m |
| Silhouette | curly mass of hair, goggles, scarf tails, puffed bloomers | upright, long open coat to mid-calf, scroll tube |
| Palette | teal tunic with gold embroidery, vermilion knitted scarf, cream, brown leather | deep-indigo coat, cream shirt and waistcoat, rust scarf, brass |
| Moves | leads with head and hands, brakes late, bounces | settles before acting, looks first, absorbs landings |
| Cloth | scarf tails simulated in-engine (wool: trails on a sprint, whips on reversals) | coat panels driven from the legs with lag (swings slower than he does) |

Gameplay is identical for both; personality lives in drawing, acting and cloth.

## How a character frame is made (and why it cannot drift)

1. Owner-made maquette (Tripo H3.1 from the owner's own front view) is the body and face reference.
2. Hands are re-sculpted (three-joint fingers, opposable thumb): generated hands are fused mittens.
3. One rig, one orthographic camera at 65 degrees (25 degrees toward the viewer), one ground line, one scale
   (256 px per metre in the final frame): registration is by construction.
4. The painter (tools/art/paint.py, art/spec/style.json) turns render passes into gouache tones and ink, pulls
   each material toward its own flat colour (baked shading and grime from the generated texture fade, real
   pattern like embroidery stays), and erases detached specks the way an artist's cleanup pass would.

Defect-first review at gameplay size and speed is the gate: a frame that looks good in Blender but reads
badly at 270 px in motion is a failed frame.

## Wardrobe dyes (how a garment changes colour without a single new drawing)

The painter also writes, for every drawing, a class page: R is the paint class of each pixel (skin, scarf,
tunic, coat...), G is how much of that pixel is ink. The shader `Ochrebound/Sprite-Lit-Dye` recolours a class at
runtime, so a dyed scarf moves, folds and catches light exactly like the original in every clip, by construction.

- **Value transfer, not a tint.** The cloth keeps its painted values (and 35 % of its painted hue variation) but
  takes the dye's real colour: `c' = W·(Y(c) − Y(ink)·k) + 0.35·(c − ink·k) + ink·k`, with
  `W = (dye − 0.35·class) / Y(class)`. A plain multiply cannot turn a red scarf indigo (red cloth has almost no blue
  to scale up; the old multiply produced a muddy olive and was replaced for that reason).
- **The line is never dyed.** paint.py composited `paint·(1 − k) + ink·k`; the formula above re-dyes only the paint
  share, exactly, with no division. Edge pixels that are part cloth lighten beside a bright dye, as painted lines do.
- **Soft, stable edges.** Class ids are point sampled (exact), four taps over the bilinear footprint, so the dyed
  boundary filters like the colour texture and does not shimmer in motion.
- **Measured on every drawing.** `tools/qa/dye_check.py` runs the shader's formula on every drawing of every
  shipped clip for every dye and every outfit: coverage, mask leakage, ink, line legibility, shading, clipping,
  fidelity to the named colour, distinctness, and separation from what each garment touches.

## Type

Fraunces (display, names and titles), Literata (text and italic epithets); both SIL OFL 1.1, licences in
unity/Ochrebound/Assets/Ochrebound/Fonts. Ink-brown on paper; never pure black on pure white.
