# The King, the Queen and the Titan (24 Nov 2026)

Owner direction (24 Nov): the cruel upper city's big people are the KING, the QUEEN and an UGLY TITAN behind the far
mountains. By default they help their own city's people; now and then one of them notices Ishia and Kai (or one of the
old quarter's workers), turns to them and laughs, then goes back to helping with a different action. Nothing repeats
back to back. The Titan sits veiled in the far air and comes clear all at once when it laughs. Visual only: no audio.

## Requests (each made once)

| What | Tool / chat | Input | Output |
|---|---|---|---|
| King painted over the far view at cam 28.6 | Initial painted plate pass | G1_input_send.png + style_ref.png | G1_chatgpt1.png |
| King's clean twin (same painting, no king) | same chat | (follow-up) | G1_clean1.png |
| Queen painted over the far view at cam 39 | Initial painted plate pass | G2_input_send.png + style_ref.png | G2_chatgpt1.png |
| Queen's clean twin | same chat | (follow-up) | G2_clean1.png |
| Titan painted into the game view at cam 22 | Initial painted plate pass | ArtDirection/titan/T_view22.png + style_ref.png | titan/T_chatgpt1.png |
| Titan's clean twin | same chat | (follow-up) | titan/T_clean1.png |
| King loops (Omni 1.2 Flash, 8 s, first = last frame) | Motion loop pass (1080p, seamless loop) | giant_G1_key.png | G1_idle (6 s), G1_laugh, G1_help_water, G1_help_bread, G1_help_shade, G1_laugh_ear |
| Queen loops | Motion loop pass | giant_G2_key.png | G2_fan, G2_laugh, G2_help_water, G2_help_fruit, G2_help_shade, G2_laugh_lorgnette |
| Titan loops | Motion loop pass | titan/titan_T_key.png | T_help_boulder, T_help_cloud, T_help_shade, T_laugh_stare, T_laugh_roar |

Helping actions: the King pours a bucket into the aqueduct's channel, tips a basket of bread down to the deck, steadies a
pennant pole then shades his people with his palm; the Queen pours from a golden ewer, sets down a basket of fruit,
shades her people with her open fan and scatters petals; the Titan lifts a fallen boulder off the mountain pass, pushes
a rain cloud away from the city, shades the city with his palm. Laughs: the King points down and laughs / cups an ear
and slaps the parapet; the Queen points with her fan and laughs behind it / peers through a lorgnette and cackles; the
Titan leans out and points / throws his head back roaring, rocks tumbling off the ridge.

## Pipeline (tools/art/giants.py)

- `pair NAME`: the clean twin registered onto the painting (SIFT affine); the giant = strong change between the two
  (allowing the redraw's 3 px nudges), biggest body plus the pieces seen through the arches, holes filled; the painting
  registered onto the game's own view (similarity); colour map painted plate -> game palette fitted away from the giant.
- `flip3 NAME`: every Flow loop stabilised and colour-locked onto the painting, the giant matted per frame against the
  twin (half size), the matte median-filtered over neighbouring frames (no edge flicker), moved into the game's view,
  occluded only by the game's own piers/decks within 9 px of the resting silhouette (a hand reaching over the parapet
  stays in front), the Titan's lower body faded into the valley mist, then 12 fps keys + optical flow (OpenCV DIS) to
  the next key, RG at half size.

## Motion research: optical-flow blending vs crossfade vs raw 24 fps

Measured by `flip3` on every loop: the blended midpoint of each key pair against the TRUE in-between frame of the
24 fps clip (mean absolute error, 0-255, premultiplied). Flow blending (GiantLit: key pushed forward along the flow,
next key pulled back, mixed) beats a plain crossfade on slow loops (King bread 1.54 vs 2.19, water 1.40 vs 1.60, shade
0.59 vs 0.66, idle 0.58 vs 0.71); on the fast laugh it is level (1.62 vs 1.55). Raw 24 fps keys would double the
texture memory (keys are block-compressed at 1 byte/px, flow RG16 at a quarter of the texels), so the shipped books are
12 fps keys + flow, displayed continuous at any frame rate.

The street's workers (24 fps books) get the same blend (tools/art/flowbook.py): each loop's frames padded onto one
shared canvas, DIS flow frame -> next frame (the last -> the loop's first), stored RG8 at a QUARTER of the frame size,
+-16 px. Measured first on the 12 fps proxy (frames i and i+2 predict i+1, mean abs error 0-255, premultiplied):

| Book | flow (quarter, 8-bit) | flow (full res) | crossfade | hold |
|---|---|---|---|---|
| baker | 2.27 | 2.22 | 3.24 | 4.21 |
| carpenter | 1.54 | 1.45 | 2.75 | 3.36 |
| smith | 3.31 | 3.06 | 4.51 | 5.30 |
| press | 1.39 | 1.37 | 2.05 | 2.53 |
| scribe | 0.93 | 0.93 | 1.42 | 1.86 |
| potter | 1.55 | 1.54 | 1.97 | 2.60 |

The quarter-size flow costs a sixteenth of the texels of full resolution for at most 0.25 more error. End to end, the
shipped PNGs decoded as GiantLit decodes them (v up) move each frame onto the next: frame->next error baker 4.32 ->
1.91, carpenter 2.62 -> 0.99, press 2.58 -> 1.25, scribe 2.30 -> 1.06, potter 2.93 -> 1.49, smith 5.01 -> 2.68.

## Runtime

- `GiantLit.shader`: WorldLit's light and plane grade + flow blending + an upper-body look (rotation about the neck and
  a lean, eased in above the parapet line so the stone-hidden part never moves) + a veil of far air.
- `GiantActor`: plays the director's choice; springs (critically damped) for the look; the Titan's air clears fast when
  it laughs and closes slowly after.
- `GiantDirector`: shuffle bag of helping loops per giant (never twice in a row); one giant at a time notices someone
  (Titan weight 0.35); a 0.4-1.0 s lag before the turn; laugh variants never repeat back to back; 14-30 s of quiet
  between notices; targets: the children (wherever they are) or, 30 % of the time, a worker on screen.
- `TitanEcho`: the Titan's laugh felt at its size, a pure function of the time since the laugh began (stills = play):
  13 of the painting's ink birds burst off the range around its face (staggered 0.2-1.1 s, startled burst then steady
  flight, each its own flap rate, glides once clear, smaller and fainter as they go) and five slow sheets of warm rock
  dust roll up off the rock over ~10 s. Visual only.
- `ParallaxLayer` now runs after Cinemachine (DefaultExecutionOrder 100): before, the layers could read the previous
  frame's camera and trail it by Factor x its step (a speed-dependent background jitter while walking).

## Sorting contract (back to front, Hero Frame scene; sorting orders from HeroFrameBuilder / HeroFrameLiving)

| Order | What | Layer (scroll) |
|---|---|---|
| -103 .. -100 | sky plane L0, panels 1 .. 4 | 0.04 |
| -99 | painted drifting clouds (SkyDrift) | 0.04 |
| -97 | translucent high cloud wisps | 0.04 |
| -93 .. -90 | the far range L1, panels 1 .. 4 | 0.12 |
| -89 | **the Titan**: its face rises out of the range itself (veiled; Depth Anything relief, rim, breathing) | 0.12 (its own layer at the range's depth) |
| -88 / -87 | its laugh's rock dust / startled birds (TitanEcho) | 0.12 |
| -85 | the sky-ships | 0.12 |
| -84 | the ink-bird flock that wheels behind the aqueduct (L2 - number of panels) | 0.24 |
| -83 .. -80 | far city L2 (aqueduct, palace), panels 1 .. 4 | 0.24 |
| -79 | **the King, the Queen** (cut by the game's own piers below the parapet) | 0.24 |
| -78 | the painting's ink birds, far walkers on the deck | 0.24 |
| -63 .. -60 / -55 | mid-town L3 panels (+ under-bridge lane) / balcony and market folk, laundry_b | 0.48 |
| -33 .. -30 | street plane L4 panels 1 .. 4 (bridge, arches, walls) | 1.0 |
| -29 | Panel 4's kiln chimney smoke | 1.0 |
| -25 .. -19 | workers' flipbooks, porter and sacks, laundry_a, awning span | 1.0 |
| 7 / 9 / 10 | the children's contact shadows / Kai / Ishia (in front of him) | 1.0 |
| 40 | dark foreground leaves L5 | 1.22 |
| 500 | paper grain over the camera | camera |

Contract rule: a plane's panels take planeOrder - 2, - 1 and planeOrder (later panel over the seam's feather), so anything
placed at planeOrder + k is in front of every panel of its plane. Before this, panels took + 1 and + 2 and TIED with
what was placed there: the King and Queen (-79) with L2's panel 2, the ink birds (-78) with L2's panel 3, the painted
clouds (-99) with L0's panel 2 and the Titan (-98) with L0's panel 3 (equal orders draw in an undefined order).

25 Nov 2026, Panel 4 (Old Kiln Square): the fixed "- 2, - 1, 0" left a fourth panel at planeOrder + 1, tied again with
the clouds (L0 + 1), the Titan (L1 + 1), the King and Queen (L2 + 1) and the kiln smoke (-29, L4 + 1); the builder logged
it as an error, but the rebuild script cleared the console before reading it. The builder now counts the panels: the last
takes planeOrder and each earlier one a step behind (four panels: - 3, - 2, - 1, 0), and TitanEcho's "dread" picks the
range's panels from up to 8 orders below the Titan (was 3, which would have dropped panel 1); the far ink-bird flock
behind the aqueduct takes L2 - number of panels (was L2 - 3, which now tied with L2's panel 1).

The Titan moved onto the range's own depth (scroll 0.12, was its own 0.07 layer behind the range): the painted plate placed its
face rising out of the mountain massif above the old quarter (T_chatgpt1.png); behind the range plane, which reaches the
top of the view there, 81 % of its box was covered and only its crown showed, as a grey smudge in the sky. Its local
position was shifted by (0.93 - 0.88) x (22 - 7.614) m so the view at cam 22 is exactly the painting's.

The torn sky (tools/art/sky_debris.py, also a living_extras step): the far range plane's top edge had 8 free-floating
opaque flecks (2,671 px: white specks drifting in the sky) and 9 enclosed pockets in its painted clouds (1,363 px: the
"cloud bites" at the top of the view around cams 10-13, where the sky plane showed through in another tone). Flecks
cleared, pockets closed with the cloud's own surrounding paint.

Fixes in the previous pass: ParallaxLayer runs after Cinemachine (no one-frame trail while walking); Kai keeps to his own side of
Ishia (a step behind while she walks away from him, leading at her pace while she walks back his way: they never pass
through each other); sprite holes (ships, birds, smoke, balcony and market folk, laundry) repainted from the painting
itself on every plane behind them (tools/art/sprite_holes.py).

## Solid bodies and the Titan's mist (24 Nov, later)

- Walk frames showed the giants as see-through ghosts: the twin matte goes soft wherever a robe is close to the haze
  behind it, so the mountains showed through the Queen's skirt and the Titan's shoulders, and the Titan's "hidden"
  state (alpha 0.2) printed a pale face over the mountains in every frame. GiantLit now pulls a soft matte interior to
  solid (`_Solid`, smoothstep 0.05-0.45 on coverage, premultiplied colour rescaled), only the outermost edge stays soft.
- The Titan is never half-there: hidden, the valley mist is closed over it (`_Reveal` 0); laughing, the mist parts from
  its thinnest places along cloud noise (`_OchreCloudTex`), so it appears "all of a sudden" and stands solid, rising out of
  a noisy cloud waist (`_MistEdge`, uv 0-0.17, below the chin so the laughing mouth stays clear).
- Kai / Ishia: Companion reads her stick (he sets off on the same step) and PlatformerController.Filter eases her to a
  stop 0.85 m from a Kai pinned at a street end (um/kai_test.cs: min 0.850 m, 0 steps closer; it was 0.6 m).

## 25 Nov 2026: the King's laugh that walked through the aqueduct

Owner: "the King laughs and comes close while the bridge stays awkwardly rigid, overlapping in the wrong visual
relationship: that class of overlap must never happen anywhere." Root cause, measured by `giants.py audit` (share of
the clip's own piers that the giant's matte covers, every 4th frame): `G1_laugh_ear` (Flow, 24 Nov) walked the King
THROUGH the upper arcade and stood him in front of it, leaning on the lower tier (79.6 % of the piers covered at
frame 40, 50.1 % mean); every other King loop stays behind it (idle 1.8 %, laugh 4.1 %, help_shade 7.4 %; help_water
and help_bread only where the water and loaves fall over the parapet). The game made it worse: flip3 let the game's
piers hide him only within 19 px of his resting silhouette and only where the clip's own pier still showed.

| Request | Tool | Input | Output | Audit |
|---|---|---|---|---|
| King laugh, strict depth, two takes ("stands BEHIND the aqueduct for the entire video... never comes closer") | Motion loop pass (strict depth), 8 s, first = last frame, 1080p upscaled download | giant_G1_key.png | take 1 "Giant king laughs behind aqueduct" (kept as G1_laugh_lean.mp4), take 2 "Giant king reacting and laughing" (kept as G1_laugh_ear.mp4) | 6.1 % / 4.0 %, 8.0 % / 4.0 % |

Take 2 (cups his ear, slaps the parapet: a puff of dust, startled birds) is the new `G1_laugh_ear`; take 1 (leans out on
both forearms and laughs) is a third laugh, `G1_laugh_lean`. The rejected clip is kept in rejected/.

## 25 Nov 2026: the Queen's fruit loop that held the basket in front of the arcade

`giants.py audit G2`: `G2_help_fruit` (24 Nov) held the basket out in FRONT of the upper arcade's piers (31.7 % of the
piers covered at frame 68). Regenerated in Flow (project "Nov 23 - 16:12", Omni 1.2 Flash, 8 s, first = last frame
giant_G2_key.png, two takes, strict-depth prompt: "stands BEHIND the aqueduct... anything she holds stays ABOVE the top
of the parapet, never in front of the arches or piers"; 1080p upscaled downloads). Take 1 "Giant queen sharing fruit"
(basket onto the parapet, fruit dropped over the far side, a basket lowered down the far side on a cloth): piers
covered max 2.4 %, mean 1.9 % -> the new `G2_help_fruit`. The rejected clip is kept in rejected/.
Take 2 "Queen sharing fruit over aqueduct" (basket set on the parapet, apples and grapes dropped over its edge, the fan
back at the end): max 4.2 %, mean 2.0 % -> a second fruit loop, `G2_help_fruit2` (more variety between laughs).

All giant loops (King 7, Queen 7, Titan 5) are now Flow's 1080p upscaled exports of the same generations (matched frame
by frame to the 720p originals by tools/art/flow1080.py; the 720p files are kept in giants/720p and titan/720p).

## 25 Nov 2026 (session ad20f0ac): seams, parity, depth, polish

- Shipped loop seams (`tools/qa/book_seams.py`, the packed videos in StreamingAssets/giants, colour weighted by
  coverage): 17 of 19 loops close within their own 95th-percentile step. G1_idle 1.19x already ends on its best frame
  (Flow dropped 1 of 144 frames; the 0.35 s fade to the rest drawing carries it). T_laugh_stare 1.30x: its last step is
  an upscaler jump; the loop now ends on frame 181 (0.87x) - stream-copied, no re-encode, and recorded in giants.py
  TRIM so a rebuild reproduces it.
- Offline colour parity, the rest PNG vs the video's decoded frame 0 (BT.709 limited range, as tagged): mean luma
  difference -1.1 to -1.2 / 255 (encode rounding), mean |difference| 1.3-1.6 / 255.
- All 19 videos: H.264 High, yuv420p, BT.709 tagged, no audio track, 0.8-3.6 MB each (46 MB in all).
- Polish (visual only): the three giants never begin moving together (StartStagger: the King and Queen early and
  apart, the Titan late); the Titan's helping moves set off a smaller echo (45 % of the birds, 60 % strength) as well
  as its laughs; while it laughs, the far range it rises from loses its sun (brightness -13 %, saturation -24 %,
  1.4 s in, 4.5 s out after the laugh) and the town stays warm. Nothing changes at rest, so the opening frame is the same.
- QA: `-ochre-giants-qa` (or `?ochre-giants-qa` on the web) makes the giants notice and laugh every few seconds.

### Play-mode proof (25 Nov 2026, the owner's GUI editor, DX12; um/live/giant_proof.cs -> tools/qa/giant_proof_report.py)

Ishia walks to the spot that puts the giant just right of centre (solved from its layer's parallax factor), the giant
is made to notice her, she walks back and forth (+-2.5 m) while it tracks and laughs; every rendered frame logged.

| Run | What happened (s) | Eyes turn after | Look follows Ishia | Video fade jumps | Kai min spacing |
|---|---|---|---|---|---|
| King | help_bread -> notice 3.55 -> laugh_ear 4.2 -> settle 10.8 -> help_shade -> idle -> help_water (and, in a first run, a second notice by the director itself -> laugh_lean / laugh_ear: never the same laugh twice) | 0.83 s | corr 0.61 | 0 | 1.155 m |
| Queen | help_fruit -> notice 5.6 -> laugh_lorgnette 7.1 -> settle (fan) -> help_fruit2 -> help_water -> fan | 0.60 s | look -0.027..+0.103 (both ways) | 0 | 1.155 m |
| Titan | help_cloud -> notice 2.9 -> laugh_stare 4.6 -> settle (help_shade) -> help_boulder; mist fully parted (1.0) while it laughs, the far range's dread on | 0.89-0.90 s | corr 0.97 (first run) | 0 | 0.988 m |

- Rest drawing vs the video's own frame 0, same game frame (parity_a/b.cs, the King, video paused on frame 0): torso
  median brightness difference +0.07 / 255 (R +0.55, G +0.65, B +0.85 mean, compression detail at edges): no step.
- Switch stalls, a run without stills: frame time p50 6.9 ms, p99 8.0 ms, max 19.2 ms, 0 frames over 40 ms; the
  worst frame around any rest <-> video switch 11.7 ms.
- A sky-ship parked straight behind the King's (and the Queen's) chest changes 0 px of the frame (check25b.cs): the
  solid bodies hide it; its sails show only beyond their outlines.
- FOUND AND FIXED in the proof: while the Titan's mist closed back over it, its whole drawing box showed as a hard-
  edged rectangle of fine cloud-noise dapple, and its laughing face sat on a straight pale line. Its matte is the
  massif it is painted into (most of the box), so a partial reveal exposed the box. GiantLit (Titan path only): the
  box's margins fade along low-frequency cloud noise (never a straight edge), the mist parts in large soft banks (one
  low octave, +-0.28 transition) instead of a fine dapple, and the waist is deeper (to 0.32 of its height). Re-run:
  the face rises out of the range with soft mist edges and re-veils with no rectangle.

**Owner order, 25 Nov 2026 (~07:45 UTC, strict): "the titan should always be shown ... keep it visible all the time,
giants and titans."** The Titan no longer veils itself away at rest: GiantActor keeps its reveal at 1 always, with only
the far air's light haze over it (veil 0.10 at rest, 0.04 while it laughs); its waist still dissolves into the valley
mist along soft cloud banks. The King and Queen were never hidden (their rest drawing always stands under the video).

## 25 Nov 2026 (session e5c13219): the Titan made physically whole

Found in the live WebGL stills (Workers ff87c385): a dark rain cloud and a loose brown fist floating in the sky by the
Titan (game_0), a pale band under its face ending in a straight line across the sky, a sail-shaped cloud tip stuck to
its right shoulder, and its chin and both hands dissolved away. Root causes, measured:

- All five Flow loops broke depth at the source: `help_boulder` (a hand over the near roofs), `help_cloud` (a dark rain
  cloud and a hand in front of the houses), `help_shade` (a hand over the aqueduct), `laugh_roar` (rocks falling in front
  of the arcade, a hand out over it), `laugh_stare` (a hand pointing out over the roofs). The matte's region cut kept
  only what lay above his ridge, so the cloud and the fist floated free. `titan_audit.py` (changes outside his own
  envelope, his key matte grown 40 px, in his column): old `help_cloud` 28,242 px, old `laugh_roar` 26,234 px.
- The coverage fade started at his mouth (rows 96 -> 136 of 160, a horizontal gradient): chin and hands gone, and the
  shader tinted the half-transparent band pale (`mistTint`), so it read as a pale strip with a straight lower line.

| Request | Tool | Input | Output | Audit (px outside his envelope, max) |
|---|---|---|---|---|
| 5 Titan loops, strict depth ("hands never in front of the aqueduct, houses, roofs or tree") | Motion loop pass (strict depth), Omni 1.2 Flash, 8 s, first = last frame, 120 credits | titan_T_key.png | rock, pat, breath (rejected: a hand or the breath streak still crossed the aqueduct), grin, roar | rock 15,461 / pat 9,527 / breath 8,305 / grin 57 / roar 4,327 (the head rising, never in front) |
| 4 helping loops, hands perfectly still | same project, 96 credits | titan_T_key.png | shelter, watch, hum, listen | 0 / 5 / 0 / 0 |

Shipped (1080p upscaled exports; 720p kept in titan/720p; every rejected clip in titan/rejected, the three rejected 25 Nov takes as T_take25_*):
helping `help_shelter` (hunches his shoulders round the pass like a wall against the wind), `help_watch` (turns his head
along the mountain road, two kind nods), `help_hum` (eyes shut, a slow lullaby, one deep breath), `help_listen` (tilts his
head to the town, a small smile); laughs `laugh_grin` (eyes slide down to them, a slow cruel grin, shoulders shaking) and
`laugh_roar` (throws his head back and roars, rising out of the massif to the chest, hands still). Nothing of him ever
rises above his resting outline except the roaring head (21 px); no shoulder moves above it (max -3 px).

giants.py video (Titan): `body_only` (only matte pieces touching his resting core), `titan_gate` (his outline descends
from the crown like the massif: a grey opening of the outline drops any bump narrower than 82 px, so a redrawn cloud tip
on a shoulder is cut; the head band keeps 40 px of headroom), `titan_tidy` (cracks closed, holes filled, slivers on the
shoulder slopes opened away), `titan_body` (the convex hull of his lower massif so the band his hands rest on is whole;
coverage solid past chin and hands, then an uneven cloud-bank fade that only ever lifts the boundary and is 0 at least
8 px above the box's lower edge), `near_roofs` (the painting's terracotta roofs between his mouth and his box's bottom:
his mist bank ends above them, so he never carries the old quarter's tiles). GiantLit: no pale tint on any edge (the
far-air veil only), no top margin (his box's top IS the screen's top: StreetFraming pins the camera's height), waist 0 on
the bottom rows whatever the noise and clear by 0.32 of his height at worst, head-only look (`_LookRadius` 0.45: the
massif never tilts). TitanEcho: helping moves no longer kick up dust or birds (`ShiftStrength` 0); only his laughs do.

### Proofs, 25 Nov 2026 (session e5c13219)

- Play mode (GUI editor, DX12), every Titan loop on its own video, frames with and without the Titan
  (um/live/titan_loops.cs -> tools/qa/titan_footprint.py --rect): 0 straight edges in 30 frame pairs; his footprint
  29.6k-31.6k px in every loop (never fades); no piece of him apart from his body (the specks round him while he roars are
  TitanEcho's birds). Waist: the video keeps him solid down to <= 0.296 of his height in the face columns, the shader's
  drifting waist is clear from 0.262 at worst; his roaring mouth's lowest row is at 0.316.
- Rest drawing vs every video's first frame (tools/qa/rest_video_parity.py, as GiantLit composites them): mean luma
  offset -0.15 to -2.63/255 (King laugh_lean the largest; the Titan's -0.15 to -1.34), an H.264 rounding bias the
  0.35 s crossfade carries; loop seams of the trimmed Titan loops 0.82-1.04x their own p95 step (book_seams.py).
- Ship behind the King and the Queen, camera SOLVED to put each giant mid-frame (um/ship_behind2.cs; the old check25b
  framed a camera where the King was off screen): only the sails beyond their outlines change, nothing through the body.
- Kai / Ishia (um/kai_test.cs): minimum 0.850 m at the same height, 0 steps closer.
- Live web (real GPU Chrome): Play answers in 127 ms (the film's own frame; it sat 5 s on a frozen title before), film
  plays 19.82 s with no frozen span, 0 black frames, no pop through the gold; framing exact at 4:3, 16:9, 21:9, bars at
  32:9 and portrait; walk p50 6.9 ms, 0 frames over 50 ms, 0 console errors, every asset and all 20 giant videos 200.

## 25 Nov 2026 (session e5c13219, later): the King's and Queen's cut props, the full-walk proof

Found at 1:1 in the live walk (walk_l02): the Queen's golden ewer sliced by a straight vertical line with a step above it.
Measured on every packed video (coverage in the outer 3 px of each box, and the frames themselves): the King's and
Queen's matte region was their key matte grown by a SQUARE 241 px kernel, so whatever they hold out further than 120 px
(the ewer, the fan, a loaf, the basket) was cut along straight lines; a few green specks sat at box edges; some loops
reached the box's top or side rows. giants.py video (King and Queen only; the Titan path is unchanged):
- the region is the key matte grown by a ROUND 361 px kernel (180 px reach): the ewer and the fan are whole;
- giant_tidy: the body (pieces touching the resting core) plus real held or falling pieces (120+ px within 60 px of the
  body); specks and any piece the region's rim cuts are dropped;
- box_guard: coverage is 0 on every box border row and column and 1 from 10 px inside, so nothing can end on a box line;
- _bleed (the colour under zero coverage) computes its wide passes small: 1.8 s -> 0.2 s a frame at the new box sizes.

Full walk, Play mode (um/live/titan_walk.cs -> tools/qa/titan_walk_report.py): Ishia stops every 1.0 m along the whole
street, right then back (77 stops); at each, frames off -> on -> off for the Titan (pixels his only where the frame with
him differs from both frames without him while those two agree). 0 straight edges in 77 captures; no piece of him apart
from his body (the flags were his glimpses between the Door tree's leaves, TitanEcho's birds, a near pigeon, a ship's
rigging). His visible share of his own footprint never reaches 0: lowest 6.7 % at cam 15.75, behind the Door's tree
canopy (13.5-16.5 m), 27-34 % behind the near roofs at 17.5-19.5 m, otherwise 50-100 %; his renderer and reveal are never
switched off or faded (GiantActor sets _Reveal 1 always; only the far air's 0.10 haze).
Waist, every column of his body that reaches the mist and every second frame of all six loops: the bank never rises
above 0.316 of his height; under his mouth he is solid down to 0.23 (the roaring mouth's lowest row is 0.309); the
shader's drifting waist is clear from 0.262.

## 25 Nov 2026 (session 1693e70c): solid robes, a clean Titan edge

- King and Queen below the aqueduct's deck: the drawings' coverage there is solid (> 92 % of pixels fully opaque in the
  rest drawings and the videos alike), but the hem extension seen through the arches was painted as if through fog:
  lightness spread 3.7 -> 2.7 (King) and 4.0 -> 2.0 (Queen) against 6.8 / 7.8 on the same robe above the parapet, plus a
  cold cast. It read as a ~65 % see-through ghost behind crisp stone at the same depth (the live audit's D-02/D-03).
  `tools/art/giant_dehaze.py` restores the spread row by row (gain from a line fit, capped 2.2, ramped in over the 30 rows
  the deck's stone hides) and takes the cast back toward the robe above; the same transform on the rest drawing and on
  every frame of all 14 videos (re-encoded with giants.py's own settings). The King's lower-right piece also carried a
  pale slice of a white building with dark windows beside his robe: cut (coverage 0, `CUTS`).
- Orom-Bael's keying: a pink rim ran along his back and the small arches of the aqueduct on his spine were filled pink
  (H.264's 4:2:0 chroma carries the magenta 2-3 px inside the matte, and shaded magenta seen through the arches was taken
  for paint). `orom_titan.py`: the cast goes entirely within 7 px of any edge, and a pixel whose colour is dominantly
  magenta at any brightness is the key (opened); his own palette stays far below that ratio. Edge band cast 39.9 -> 1.3
  levels; all five loops repacked (0 decode errors, 190 frames each, 0 cut frames).

## 25 Nov 2026 (session 3f4e4b50): robes that fall straight

- Below the knees both robes were carried down to the lower deck by mirroring each column's last 48 rows back and forth
  (`extend_hem`): every slanted fold and the King's embroidered border band came back as chevrons (a zigzag through the
  arches), and where a robe's outline carried the clip's sky the mirror ran it down as a blue streak (owner's QA: "Queen
  lower-hem blue specks/zigzag"). Now each column keeps its own robe colour and falls straight: the colour is a median
  taken ALONG the column's fold (its piece's measured slant) 8-40 rows above the hem, because the last rows are Flow's
  mist (carried from there, the robe went pale below one line and read as see-through); the carrying starts 10 rows above
  the hem and the painted robe eases into it over 14 rows (no line, no band of mist); the folds keep their slant for ~12
  rows, then hang vertically; the shade softens with depth (1 px -> 3 px across) and darkens 12 % toward the deck; only
  the paper's fine grain (0.7 px high-pass, clipped to 2 %) comes from the rows above; a piece's 6 outermost columns take
  the colour 7 px inside (the outline can carry the clip's sky). Both giants
  re-rendered (`giants.py video G1/G2`), then `giant_dehaze.py apply` again from a fresh backup of the new frames.

## 27 Nov 2026: stalls inside the clips' motion (owner: "the giants jitter when they move")

Measured, not guessed. In the GUI editor's Play mode every giant video frame and worker drawing held its 41.7 ms (0 holds
over 60 ms, 0-2 skipped frames in 40 s); in the owner's Chrome on the live site (idle machine) the render loop held
144 Hz (p99 7.2 ms) and every frame the browser presented for a giant advanced its clip by exactly one frame (0 skipped
over 14 clips). With every CPU core busy the same walk dropped to ~83 fps (p95 20.8 ms, 74 frames over 25 ms) and the
clips started skipping frames (83 ms media steps): the jitter he saw while the machine was rendering was mostly load.
What was genuinely in the art: `tools/art/twos_fix.py` (frame t+1 that repeats frame t, between two frames that move,
inside a moving stretch) found G1_laugh made "on twos" for long stretches (49 held frames, 29 % of its moving steps:
stop-go judder) and two held frames in G1_help_shade. Each held copy is now the true midpoint of its neighbours (DIS flow
both ways, warped half way, colour and coverage by the same flow, blended by forward-backward agreement); every pose the
clip made is untouched, encode settings as giants.py. Originals: ArtDirection/giants/pre_twos/. The Titan's 1-2 single
"stalls" sit in near-static motion (steps of 0.5-1.6 levels, noise) and were left. Shake (phase correlation on each clip's
still solid parts): <= 0.19 video px frame to frame on all 19 clips, so nothing shakes against the painting.

## 27 Nov 2026 (session 185012d0): nothing cut, nothing ghosted (owner's URGENT steer, 08:00)

The owner's screenshot: Orom-Bael's raised hand sliced flat against the sky; the King's lower body through the arches
"glitchy, semi-transparent/ghosted, misaligned" with a stray red pennant at his hip; and the Queen the same ("this
cropping is bad"). Root causes, each fixed in the pipeline that makes the clips:

- **Titan (`orom_titan.py pack`).** The box was taken from `union[400:]`, his reach WITHOUT the rows above the crop,
  and only then shifted down by `drop` (72 px, so his highest reach sits 16 px under the screen's top): the sheltering
  hand lay at rows 16-72, the box began at row 66 and cut it flat on every raised frame. The pack now works on a canvas
  120 rows taller and 64 px wider each side, the box is his whole measured reach plus 48 px of air on every side, and
  the pack refuses to write if any loop puts alpha on the box border. All five loops re-packed (box [-4, -32, 1738, 531]);
  nearest approach to any edge: 48 px (the hand), 50+ elsewhere.
- **King and Queen (`giants.py video`).** Processed in a headroom canvas (240 rows above, 64 px each side), box = reach
  plus 48 px. The Queen's crown was cut by Flow's own frame on 63-156 frames per loop: `crown_tracks` (SIFT, refined by
  ECC on the head silhouettes) and `cap_fit` lay the key painting's crown above the frame's top row, placed by the
  frame's own crown WIDTH at the cut (the dome widens steadily from its top, so the width says how deep the cut fell) and
  stretched to meet the frame's crown edges; its colour melts into the frame over 8 rows. The rail's pennants that Flow
  redrew next to the King were taken as his (`pennant_dupes` drops them; the game's own pennants stay in front).
- **The robes through the arches.** Flow drew both robes fading into the valley's haze, and so did the key paintings it
  started from, so every frame-based fix stretched haze into streaks. Each giant's lower robe is now one painting
  (`tools/art/giant_robes.py`: the game's own view with his upper body as it ships and the robe's place in the arch
  openings flat grey -> lower-robe painting pass -> SIFT affine back, colour by a quantile
  map fitted on his own upper body -> `G?_robe.png`), laid behind the game's arches; the parapet's stone band hides the
  join. In the openings the clip keeps only what is not its hazed robe (`arcade_props`: new against the loop's rest frame
  allowing 3 px of sway, kept whole; dropped only when large, in the robe's zone and of its colour by Lab chroma, or a
  sliver of the robe's own swaying outline): the Queen's ewer, the King's bucket and basket, bread, fruit, petals and
  arms all stay. The poured water (`pour_px`: brighter than the rest frame, the pour's main body only) is drawn whole in
  front of the arcade, never warped or sliced. `giant_dehaze.py` is no longer applied: the robe below the deck is
  painted solid.
- Gate: `tools/qa/border_clip_audit.py` (every frame of every giant video, flipbook, cut-out and the kids' atlases; 20 px
  of clear air required on a giant's exposed edges).

## 27 Nov 2026 (session 4861b08f): the last eight edges, and what the 1:1 peaks showed

The 185012d0 renders left 8 of 201 audited assets failing: the Queen's completed crown came within 4-18 px of her box's
top in all seven loops (her box allowed 48 px over Flow's frame; the cap uses up to 40), and the King's splash and the
Queen's dropped fruit reached the box foot, which the nearer planes do not cover at every camera (7 % of the King's
foot band at cam 21.6, 50 % of the Queen's at cam 29.0). `giants.py video` now keeps the room itself: `CAP_ROOM` (50 box
px more above the Queen) and the foot rule (`FOOT_FADE` 60 / `FOOT_AIR` 23 box px: alpha fades to nothing 23 px above
the box foot, applied after the painted robe and the pour are composited, so the splash thins out too; every robe and
hem ends 60+ px above the foot and is untouched). `tools/art/giant_repack.py` applied the same to the shipped loops while
the pipeline was fixed (backups in `pre_repack/`).

Then the 1:1 peak sheets (`tools/qa/giant_peaks.py`) and a source-vs-render comparison at the same frames found two
things no edge audit can see:

- **Scraps of the King's hem on the painted robe.** `arcade_props` allowed the clip's robe 3 px of sway, then tested a
  piece by the robe's chroma. His gold-embroidered hem swings 6-14 px as he leans to pour, and gold is not his robe's
  blue-grey, so each swing stayed: a grey-gold scrap floating on the painted robe (help_water 70-140, a pale fleck in
  laugh_ear). `robe_sway()`: a piece lying mostly in the robe's area whose pixels are nearly all (85 %) the rest frame's
  own paint within 14 px is the robe moving, and goes. A real prop brings colours the robe never had there (the bucket's
  wood, bread, petals, the ewer, a hand) and stays whole.
- **The Queen's pour was lost.** `pour_px` took water only inside her matte and only where it was BRIGHTER than the
  loop's first frame. She pours a hand's length from her gown, where her matte ends, and her stream falls over pale sky
  and stone: 48 % of it passed, so she poured broken translucent slivers and a splash in blocks. The pour is now found
  within 120 px of the giant (inside the box), "new" = brighter OR more than 16 levels off the rest frame under +-6 px of
  shifts (a swaying hazed robe cancels out, water does not), holes inside the stream filled; a pale piece beside the
  stream that lies on the robe and is the robe's own paint moved (`robe_sway` >= 0.7) is not water. Both pours now read
  as one body of water from the vessel to the splash on the deck, and the King's sheet no longer shows his robe's
  pattern through holes.

`GIANT_DEBUG=1` with `GIANT_DRY` writes the two masks the arcade keeps (red: props, green: pour) next to each dry frame.
All 14 King and Queen loops re-rendered from the fixed pipeline (27 Nov, 14:43-15:48 UTC). The fuller pours then showed
two more edges, both now rules in `giants.py` and applied to the shipped loops by `giant_repack.py`:

- **A pour's splash at the box's sides** (the King's reached his right side on frames 121-129, the Queen's came 13 px
  from her left): in a water loop only, below the deck, alpha fades to nothing 23 px from either side, as at the foot.
  Not in other loops: the Queen's fan hand dips into an arch 38 px from her side in `laugh`, a real prop, kept as drawn.
- **The King's plume at Flow's own frame top** (laugh_lean 100-108: the feather's tip ran into the frame's top row and
  ended on a 19 px straight line): where a drawing meets Flow's top row, its alpha rolls off over the 10 rows below, in
  those columns only, so the tip ends soft, as a feather does. The Queen's crown is completed from the key painting
  instead (`crowns`), so the rule skips her.

Held frames: G1_laugh 55, G1_help_shade 3, G1_idle 1, repaired by `twos_fix.py` (0 left on all 14). Gates: border audit
201 assets / 9,577 frames, 201 pass; cut_audit 0 cut frames; 1:1 peak sheets of every loop (`giant_peaks.py`) clean.

## 29 Nov 2026 (session b07f3840): props sliced at arm's length, the King's pale shards

The owner's screenshot from his gameplay video: the Queen's open fan ended on a straight vertical line ("the queen's flying
something is cropped ... the videos should show them in full, nothing cropped or trimmed"). The border audit could not see
it: the cut was inside the box. A scan of every packed clip for long straight vertical matte edges ABOVE the parapet
(rows above the deck) found it at clip column 153 in G2_help_shade (the fan, frames ~34-37) and G2_help_water (the ewer,
frames 84-112), and the King's bread basket's right side in G1_help_bread (col 681, frames 82-83). Root cause: the matte
region was the key matte grown by a ROUND 180 px reach (25 Nov); what they hold at a full arm's length passes it, and the
round rim is near-vertical over a prop's height. `HOLD_REACH` (320 key px) for the King and Queen; `giant_tidy` still
keeps only the body and what touches it; the run prints the matte pixels on the reach's rim per loop.

Second screenshot (Old Kiln Square, the tower with the arched window): the King's own hazed robe survived as pale ragged
shards in the arcade openings BESIDE the two painted robe panels (the clip's robe is cleared only inside the painted
robe's openings). For the King, every opening of the arcade within his reach now keeps only what is new there (bucket,
bread, an arm), never his hazed robe. The panels' colour already matches his torso (rest drawing L* 175 vs 170).

All 14 King and Queen loops re-rendered (backups of the shipped clips, jsons and rest drawings in
<backups-dir>/giants_b07f3840).

## 6 Dec 2026: R7 Isolated Chroma-Screen Colossi (`tools/art/giant_matte.py`)

Root-cause resolution of baked-background motion halos and subtle aqueduct stone drift:
- Replaced all baked-sky / baked-aqueduct loops for the King (`G1`, `#00FF00`), the Queen (`G2`, `#FF00FF` to protect green citrus leaves), and Ashkar-Dun (`TA`, `#00FF00`) with 15 isolated flat chroma-screen 1080p seamless loops (`Orom-Bael` `T` was already chroma-keyed on `#FF00FF`).
- Punched King arches #2 and #3 transparent in `L2.png` (`tools/art/arch_view.py`, `kept_painted: []`), cleared the four painted sky crescents from `vista/mend_king_deck.png`, moved `Arch View` to sorting order `-85`, and placed both monumental full two-tier Giants at `-84` strictly behind `Plane L2` (`-83..-80`) and `Mend (king_deck)` (`-78`).
- Offline chroma extraction, green/magenta despill, 10 px RGB edge dilation, DIS optical-flow nocturnal vigil slowing (`94 -> 150` frames), and 4-panel active-motion QA (`tools/art/giant_matte.py`) packed all 15 loops into stacked Top/Bottom bt709 H.264 MP4s (`border_px == 0` on every clip, strict `1.5 * _VideoTexel` midline clamping in `GiantLit.shader`), paired with a matched Depth Anything V2 `giant_TA/rest_relief.png`.
- Removed 8 obsolete legacy short clips from `Assets/StreamingAssets/giants/` (21 total shipped giant/Titan MP4s, `71.36 MiB`).
