# Paint that breathes: depth, light, night, fog and matted characters

The art law: every effect is a hidden aid to the painting. The final surface must still read as gouache and ink, never as a
3D render or a glossy shader.

## Depth from planes

- Four to six painted planes (far sky, mountains, the far city, the near city, the street, a near foreground) with parallax
  factors that fall with distance. Move the camera; each plane moves by its own factor. Never slide one plane by itself:
  viewers read it instantly as cardboard.
- Big camera moves (a crane up a stair to a vista) go through something near the lens (a tree's crown, an arch) that covers
  the frame while one painted set gives way to another. The far planes stay the same objects throughout.
- Anything that belongs to a plane rides that plane's transform: haze among the far roofs, mist at an aqueduct's feet,
  glows in far windows. Parented elsewhere, it slides against the paint when the camera moves.
- Keep motion calm: slow idle drift, spring-damped responses, nothing that bounces. Reduced Motion stops drift and keeps the
  picture.

## Light that respects the painting

- A shared scene-lighting controller drives ambient light, the sun, rim lights on the characters and every shader global,
  so a change of hour glides everything together.
- Relief without geometry: separate the recesses of a facade (doorways, ovens, arches) into back planes from the painting
  itself, and light them with a normal-aware pass so the sun and lamps fall into them believably.
- Lights only lift what the painting already shows. A light that adds a highlight the painter did not draw reads as CG.

## Night is a curve, not a filter

The common failure: mixing every colour toward one blue-tinted luminance. Values collapse into one band and the scene reads
as a flat veil. What works:

1. Shift toward a scotopic (rod) luminance for colour, but put that value through an S-curve so lit tops, faces and recesses
   stay apart.
2. Keep a good share of the paint's own colour, cooled.
3. Add a small silver lift on the brightest paint: the moon catching roofs, leaves and copings.
4. Exclude warm light: where a lamp's light is warmer than the moonlight (red over blue in the light buffer), let the paint
   keep its colour. Self-lit fireboxes stay warm too.
5. Check it on full-size frames. Thumbnails exaggerate flatness; compare value statistics (spread, highlight percentile).

## Fog that separates instead of veiling

- Layer it: low curling mist on the ground (two sheets drifting against each other), haze among the far roofs, valley mist at
  the far plane's feet. Densest low, clear above.
- Draw mist as lit sprites. The moonlight tints it, and every lamp already in the scene warms the mist around it: real light
  scattering with no new shader and no extra pass.
- Halos only on small flames. A halo on something that already glows in the painting (an oven mouth, a lit door) blows out to
  white; let the lit mist carry its warmth.
- Tile with periodic noise so sheets wrap without a seam; drift by moving transforms (no per-frame allocation).
- Thin it on low tiers (one sheet), stop the drift under Reduced Motion, and keep characters and play-critical edges in front
  of it.

## Matted video characters without torn edges

Giant characters filmed or generated as video, placed into a painting:

1. Key offline, not live. A live chroma key tears on motion blur and compression noise.
2. Dilate colour outward into the matte's edge (edge padding), so filtering never pulls key colour into the figure.
3. Pack colour and alpha into one video: colour on top, alpha below, decoded together so they never drift apart.
4. Composite in a shader that reads both halves at the same time; premultiply.
5. Check the edges at 1:1 on fast motion frames, not on a still.

## Generated material

If any art or film comes from a generator, check it frame by frame at 1:1 (faces, hands, text), cut only the clean moments,
and remove visible marks at the cut. Keep the request, the source and the chosen frames in a ledger next to the clip.
