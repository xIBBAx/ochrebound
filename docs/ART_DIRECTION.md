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
- **One print over everything (27 Nov 2026).** The painting, Ishia and Kai, and the giants' video are three media;
  the last pass on every game frame (`CinemaPrint.shader`, `CinemaPrintFeature` on the 2D renderer) prints them as one
  photographed place: a narrow film halation that only spills onto what is darker than the light beside it (no bloom:
  nothing pale is lifted, no white newly clips), a print density curve with its ends pinned, and fine print grain at
  24 changes a second that fades out in the highlights (still and at half strength with Reduced motion). The paper
  grain stays the world-anchored one above; this is the print's, not the paper's. The story's pressure is in it: when
  a giant laughs at the children a shadow passes over the street (the light dips, the contrast deepens, some colour
  drains, the shadows cool, the corners close in: heavier, never a grey wash): Orom-Bael's
  laugh at full weight, the King's and the Queen's at 0.6, in over 1.2 s and out over 2.4 s. `-ochre-noprint`
  (`?ochre-noprint` on the web) turns it off for A/B checks.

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

1. Owner-supplied 3D source maquette (built from the owner's own front view) is the body and face reference.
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

Chosen by measurement, not by eye (`tools/qa/type_eval.py`: each face's outlines rendered at 1000 px/em, then
scaled to the sizes the game draws at 720p and 1080p). Genuine upstream OFL files with their licences in
`unity/Ochrebound/Assets/Ochrebound/Fonts`; TextMeshPro SDF atlases built by `Editor/TypeBuilder.cs`.

| Role | Face | Measured | Used for |
|---|---|---|---|
| Display | Cormorant Garamond SemiBold (+ Italic), v4.002 | x-height 0.386 em, hairline 0.016 em (1 px needs a 64 px em) | titles, names, places, plaques, the Atelier's title |
| Text | Newsreader 16pt Regular / Italic / Medium | x-height 0.43 em, hairline 0.032 em (twice Cormorant's) | lines, notices, inspect lines, Atelier items, epithets, prompts |
| UI | IBM Plex Sans Medium / SemiBold, 1.3.6 | x-height 0.52 em, hairline 0.061 em | key hints, counts, small print, slot headings |
| Arabic / Persian | Amiri 1.003, shaped by HarfBuzz | contextual forms, lam-alef, stacked joins | the place cards (offline plates, see below) |

Newsreader was evaluated against Cormorant for text and won on the numbers: at 720p a Cormorant line at text size
has 0.3-0.4 px hairlines (they break to grey), Newsreader's stay at 0.5-0.8 px. Cormorant is kept for display sizes,
where its high contrast is a pleasure instead of a problem.

**Rules, all gated by `tools/qa/type_check.py` on every text in every scene (1437 checks, all passing):**
- Size: body height (descender to ascender) >= 18 px at 1080p and >= 12 px at 720p, the PC floor of the Xbox
  Accessibility Guidelines (XAG 101), scaled. Hairlines >= 0.5 px at 720p.
- Ink, never transparency: hierarchy is carried by `InkPalette` colours at full opacity (Ink, Soft, Muted). This project
  blends in linear light, where 15 % paper through dark ink drops it from ~10:1 to ~4.2:1. Reading text >= 4.5:1,
  display >= 3:1 against what is actually painted behind it (sampled from the sprite, lit by the scene light).
- Floating labels ("look", "the dyer") sit on a small paper tab, so they read over any painting.
- Everything fits: no overflow, inside its paper, no two texts of one slip or card overlapping, camera-held type on
  screen from 4:3 to 21:9 (`ScreenAnchor` keeps it in place and in scale when a camera zone changes the lens).
- Real weights: bold is Newsreader Medium and italics are the true italic faces (TMP's weight table), never faux.
- Static atlases pre-filled with every character the game writes (literals, item names, places.json); the gate
  proves every one is drawable. Fallbacks: Plex for symbols, then Cormorant (which alone has the ayn, ʿ).
- Arabic and Persian: TextMeshPro has no complex-script shaper, and Amiri's letterforms live in its OpenType layout
  (presentation-form shaping would join the letters but lose most of the calligraphy: measured glyph overlap 0.01-0.6
  against HarfBuzz). The town's names are therefore typeset offline by HarfBuzz with Amiri (`tools/art/arabic_plates.py`,
  language `ar` or `fa`) and drawn as mipmapped plates; the gate checks they are current, legible and in contrast.

## The two Titans (28 Nov 2026)

- **Orom-Bael, the Watching Ridge** (giant_T, northern ridge): noble and serene, smooth-browed, a knowing smile in his
  cold sleep, the Giants' aqueduct running along his spine. Calm loops; his laugh is warm recognition.
- **Ashkar-Dun, the Witness of the Scar** (giant_TA, the east, cams ~42-56): the first Titan painted for the game,
  revived. Weathered and scarred, pitted face, heavy brow, gap-toothed mouth, two stone hands gripping the rim. He rises
  out of solid stone: his ridge (`flipbooks/giant_TA/ridge.png`, `tools/art/east_ridge.py`) is painted from the far
  range's own gouache (Art/HeroFrame/L1.png), regraded in Lab to his lower body so ridge and Titan are one rock in one
  air; a cool cleft under him is the Scar; the foot dissolves into the valley haze and the ends taper into the air (no
  border texel, no hard edge, no dark fringe: colour bled under the soft edge). Parented to him: his plane, his parallax,
  sorted just in front of his base, behind his echo's dust and birds. Strict culling: no decoder until he is near the view.
- Rule: the two never mirror each other. One sleeps cold and smiles; one is awake and remembers.
- Neither Titan nor Giant ever shakes: when they act, only the human-scale town trembles (SeismicEmpowerment).

## Type (28 Nov 2026: zero stock or system faces)

- Cormorant Garamond SemiBold and SemiBold Italic only, self-hosted on the web (WOFF2 subsets, `tools/web/brand.py`),
  TMP SDF in Unity. Real punctuation: em dash, interpunct, curly apostrophes.
- The OCHREBOUND wordmark is drawn, not typed: the font's capitals hand-spaced pair by pair, a calligraphic swell, an
  engraved inline through the stems, an ink edge that bleeds a little into the paper (`menu/wordmark.svg`; raster copies
  by `tools/web/brand_raster.mjs`). Inks: iron-gall #2A1B12, walnut #583F30, rubric #9A3B22, vellum #F3E9DC.
- At most three sizes per page; no pills, boxes, glows or drop shadows around words.

## Stage B (29 Nov 2026): shadows, places, the loader, the air

- **Shadows by tier** (OchreShadowSystem, one merged coverage, so overlaps never darken twice): Eco = the contact ovals
  only; Laptop Cool = + the children's own drawings laid on the ground along the sun; Balanced = + the street's working
  figures and the hearths' throws (forge, oven, the Door's warmth: thrown away from the fire, enlarged on the wall);
  Painterly High = + the birds, a wider penumbra and the giant's laugh-shadow crossing the street. A shadow softens and
  lightens with the height of a jump; colour is indigo-ochre in the open, burnt umber by a fire, never black.
- **Places introduce themselves only on arrival**: a torn vellum ribbon in the open sky (upper third), the name in spaced
  iron-gall capitals (#24160E), a terracotta rubric rule drawn out to both sides from the place's own marginal sigil
  (door arch, anvil, well, steam, ...) with a clear gap on each side, the epithet in walnut italic beneath. In 0.55 s,
  held 3.2 s, out 0.8 s; between places nothing of the card is drawn.
- **The credit**: "IBRAHIM SULTAN / presents" set small above the engraved wordmark on the title, and alone on a ~1.85 s
  opening leaf before the teaser, on a firm vellum light so the Folio's hatching never runs through the letters.
- **The loader runner**: an ink silhouette sprinting with a red scarf streaming along the line of travel (lean ~28 deg,
  negative-space windows between limbs, feet planted on an ink horizon), 12 drawings stepped at 0.62 s, rotoscoped from
  a 2D sprint, never rendered from the game's rigs; a low ready crouch before the first step; one faint Kiln-Swift glide.
  Under Reduced Motion it stands still.
- **Air and nature** (NatureFX, all on world time, frozen by the pause, off on Eco): valley fog wisps, chimney smoke that
  curls and leans with the street's wind, fig leaves that tumble in three dimensions and scatter on a shockwave, forge
  embers, chalk dust drifting toward the Eastern Scar. Toward the Scar the air itself warms and dries a little (the film
  print, mids only, never toward white). Chalk-Moths settle at a still child's boots and scatter on the first step.

## 29 Nov 2026: the way home, the chimneys, the edges

- **The way home** (the laundry arch next to the Door, Panel 2): the children live up the alley behind it. Nothing marks it
  but a small inked W breathing on the sill while Ishia stands under the arch. W: each walks to the threshold, turns away
  from us (the turn_away drawings), steps over the sill and climbs the alley's stair (climb_up), drawn smaller tread by
  tread (to 0.55), and the shade under the houses takes them: their colour cools toward the alley's shadow and they fade
  out over the second half of the stair; never a pop. From the moment their feet cross the sill the arch's stone ring, the
  oil jar and the sticks against the jamb are drawn over them; on the street they are always in front of it. An inked S
  breathes on the sill once they have been home a couple of seconds; S brings them back down, Kai first, who steps aside
  so the two stand apart. Their shadows and Ishia's scarf go and come with them.
- **Chimney smoke**: every working chimney smokes (the terrace house, the forge, the kiln-bakery's two brick stacks). Wood
  smoke as it behaves: dark and sooty at the mouth, paling as it cools; quick while hot and slowing as it rises; each
  billow widening about four times; curling more the higher it gets; all plumes lean together with the street's wind and
  tear sideways for a moment on a giant's shockwave. Alpha-blended gouache, never additive glow. A far plume (the mid-town
  plane) is drawn at its distance, smaller and slower, and keeps to its chimney through the parallax.
- **Nothing a giant holds is ever cut**: the King's and Queen's mattes reach a full arm's length from the resting body
  (460 key px), so a fan, an ewer or a basket held out over the rail is whole; their hazed robes never survive beside the
  painted robe in the arcade's openings.
- **Things that hang belong to what they hang from**: the terrace's red rug is on the terrace's plane (it had slid away
  with the street plane, leaving a hollow frame).
- **The street's ends are the painting's own edges** (0.7 m inside them): the west end is past the print shop's front.
