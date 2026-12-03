# The painted recesses (facade relief), 3 Dec 2026

Owner's standing goal: "giving 2D platformer games a 3D REALISTIC feeling". The street's openings were paint on one flat
sheet; now each has depth. Tool `tools/art/facade_relief.py` (spec `pockets.json`, review sheet `review/pockets.jpg`),
runtime `Runtime/Game/World/FacadeDepth.cs`, shaders `Shaders/FacadeRelief.hlsl` (the march, inside WorldLit) and
`Shaders/RevealedFace.hlsl` (the made face, shared with the walkway bridge's `OchreBridgeDepth`).

## What moves

| Opening | Plane | Back plane | Notes |
|---|---|---|---|
| The Door in its stone pillar | street (L4, panels 1 + 2) | 0.35 m | leaf + casing rigid; the painted reveal (left, over the arch) is a ramp; ivy over the right frame stays on the wall |
| The bakery oven's firebox | street (L4, panel 4) | 0.35 m | the fire and the back wall slide behind the brick arch; the loaves stay on the wall plane at the mouth |
| Mid-town arcade arch, west | mid-town (L3, scroll 0.48) | 0.9 m | its painted intrados is the ramp, the lit passage beyond the back plane |
| Mid-town tall arch | mid-town (L3) | 0.8 m | its shaded right jamb (painted) is the ramp; the bush across its foot stays in front |

Dropped: the bakery stall strip behind its post (a sliver of one interior: it would smear); the mid-town's lower arcade
(seen only through the walkway bridge's arches, which march their own depth).

## Decisions (each judged on renders, `D:/ochrebound-tools/um/live/relief/*`)

1. One rigid back plane per opening (a multiplane cel), never Depth Anything's continuous depth inside it: depth that
   varies inside a painted interior rubber-sheets it (the previous session's draft did). Depth Anything only chose where.
2. Crisp openings from SAM 2.1 with art-directed prompts (box, positive and negative points) on full-resolution crops;
   leaves (the door, the view through an arch) are their convex hull, so SAM's ragged inner edges never become ramps.
3. A ramp only where the painter drew a reveal: a gap under 7 cm between leaf and edge is the leaf's casing (a narrow
   steep ramp stretched the door's hinges into streaks).
4. Face vs back is decided by the slope across the hit (a frame's cut falls the whole depth within a texel, a painted
   reveal 2-5 m per metre), not by the hit's depth (the refined hit always lies on the surface: classifying by depth
   flipped pixels between brick and fire, the speckle seen on the first oven render).
5. A made face is the frame's stone: three taps along the edge (the frame's coursing), leaning 45 % toward the frames'
   median stone measured by the tool (a hinge pin or chip never streaks along the face), all the way where every candidate
   is leaves. Its paint goes into the 2D lights as the albedo (a light ratio recovered from another texel spiked at leaf
   edges: the remaining smudges).
6. Foliage inside a reveal is kept on its plane (carved out, it left stone-coloured patches); hole filling is per opening
   (the door's ivy notches stay frame).
7. Walls never move: one compare outside a plate's crop, one tap outside an outline; LiveStreetTests
   `OnlyTheRecessesMoveAndTheWallsStayPut` renders on/off in one frame and finds 0 differing pixels outside the crops.

## Material truth for the made faces (RevealedFace.hlsl), with the references consulted

- Shade colour: a face turned from the sun is lit by what fills shade in a sunlit street: warm bounce from sunlit paving
  under a soffit, cool skylight on a sill, a mix on a jamb, using the hour's own tints (`_OchreShHot` / `_OchreShCool`, the
  children's shadow tints). Plein-air practice: sunlit = warm, skylight-filled shade = cool and complementary, strong
  bounce from below can win ([Gurney, complementary shadows](https://gurneyjourney.blogspot.com/2014/09/complementary-shadows.html),
  [Will Kemp, shadows in sunlight](https://willkempartschool.com/the-secret-to-painting-realistic-shadows-in-sunlight/),
  [Draw Paint Academy, reflected light](https://drawpaintacademy.com/a-lesson-on-reflected-light/)).
- Sun on a face: only near the arris (the opening's other side shades the depth), only where the frame front is sunlit.
- Runoff: water running down a facade carries dirt and leaves it as streaks below drip edges and sills
  ([PCI Designer's Notebook: Weathering](https://www.pci.org/PCI_Docs/Publications/Ascent%20Magazine/2013/Summer/Designer's%20Notebook_Weathering.pdf),
  [Building Science Corp., water](https://www.buildingscience.com/documents/published-articles/pa-1904-how-look-house-building-scientist-part-4-water)):
  streak lanes seeded per face under the head, never two jambs alike.
- Rising damp: a darker band at the foot of a wall at ground level with a pale salt tide line at its top
  ([NSW Heritage, salt attack and rising damp](https://www.environment.nsw.gov.au/sites/default/files/salt-attack-and-rising-damp-guide.pdf),
  [Designing Buildings, rising damp](https://www.designingbuildings.co.uk/wiki/Rising_damp)); none where a fire burns.
- Soot: an oven without a flue vents through its mouth and blackens the front above it
  ([Masonry oven](https://www.wikiwand.com/en/Masonry_oven)): soot on the upper inner face and the floor near a real fire
  (`_OchreHearth1/2`, the forge and the oven; the Door's glow is not a fire), the fire's light on the lower faces.
- Lime: matte, chalky, sun-bleached where exposed ([Metropolis, lime in architecture](https://metropolismag.com/viewpoints/fea_lime/)):
  the arris worn pale, the sunlit upper face bleached, no specular anywhere.
- Frequencies: macro = the painted tone (kept), meso = coursing/tooling at 2.5 cm, micro = lime tooth at 5 mm, each faded
  before it reaches a pixel's footprint (no shimmer, no moire); a quarter-step dither keeps dark gradients from banding.
- Benchmark for the method (painted planes with real depth, never full 3D): Planet of Lana's mix of 2D and 3D layers
  ([Game Developer](https://gamedeveloper.com/business/exploring-the-art-and-animation-behind-hand-painted-odyssey-i-planet-of-lana-i-),
  [Creative Bloq](https://www.creativebloq.com/3d/video-game-design/why-ghibli-inspired-planet-of-lana-ii-is-working-against-unity-to-achieve-its-unique-2-5d-aesthetic)).
