# The loader's acrobat (3 Dec 2026)

Owner, 3 Dec 2026: "Ishia should do butter smooth acrobatics, every action unique, at least 7 of them, like Vector's stances;
think beyond aestheticism", then "the character in the spinner is the actual Ishia generated shadow image; that should be used,
not a stickman".

## What she does (one 16.4 s loop, 64 m of walkway)

| Trick | Answers | Capture |
|---|---|---|
| Speed vault, one hand planted | an aqueduct parapet stub (0.86 m, top at her real hand plant) | Mixamo "Jumping, 1 hand planted" |
| Slide | a baker's trestle table with three loaves (0.92 m, clears her whole slide + 7 cm) | Mixamo "Running Slide" |
| Kong vault, two hands | a long stone bench (0.84 m, her plant) | Mixamo "Jumping, 2 hands planted" |
| Running front flip | a stone water trough | Mixamo "Running Forward Flip" |
| Underbar swing | an iron bar on a post (2.05 m, where her hands hang) | Mixamo "Run And Swing" |
| Dive and roll | a potter's hand cart with three pots | Mixamo "Jump Over" (flying jump rolling to run) |
| Twist flip | a fallen column drum and its stones | Mixamo "Front Twist Flip" |
| (between them) the run | the stones slide under her at her own speed | Mixamo "Running" (pack), 4.75 m/s, loops at 21 frames |

Obstacle sizes come from her body, never by eye: hand plants for the vaults, the hang point for the bar, and for the flights
the lowest joint over the obstacle minus a margin (`tools/art/acrobat.py obstacles()`).

## How it is built

1. Motion: Mixamo clips on the owner's account (X Bot, FBX 30 fps, root motion kept), 19 downloaded to
   `D:\ochrebound-tools\work\acro\mixamo`; joints dumped by `D:\ochrebound-tools\acro\fbx_joints.py` (Blender, headless) to
   `sources/*.json` (the clips in use are committed). Seen side-on: forward is the clips' -Y, her left side faces the camera.
2. Choreography (`tools/art/acrobat.py`): each trick enters and leaves at the run phase whose pose matches best (the slide,
   flip and swing start from the pack's run itself: 0 deg); the joins crossfade over 5-14 frames (longer where the poses
   differ more), speed is smoothed across them, every angle unwrapped so flips keep their turns. The camera follows her speed
   through a circular Gaussian (she drifts at most +-11 px), so no foot skates and the loop closes.
3. Her body (`tools/art/acrobat_parts.py`): `rig_reference.png` is ChatGPT (GPT-6.2, thinking High, the owner's account)
   redrawing the approved ready-crouch Ishia (`ArtDirection/spinner/sources/chatgpt_ready_crouch_v2.png`) side-on with every
   limb clear of her body. Joints marked in `rig_joints.json` from the mask's own runs. Each part is the silhouette's pixels
   nearest its bone, closed with a disc at its joints (one ink on both sides: bends never gap), traced and written in its
   bone's frame. Limbs are stretched along their length to meet the capture's joints; widths, head, fists and boots keep her
   drawn proportions. The crouch's own limbs could not be used: they are drawn short and foreshortened (thigh 0.25 m against
   the capture's 0.44 m).
4. Cloth: the scarf tail, the ponytail and the two sash tails are verlet chains with her drawn width profiles, simulated at
   240 Hz in the air she runs through (drag ~20/s for the light ribbons: they stream nearly level and droop only when she
   slows; first tries at 2-5/s whipped like towed pendulums), a travelling flutter and a ribbon turn, three loops so the
   kept one is periodic. Lengths follow the approved crouch (the rig drawing streams them longer).
5. Page (`tools/web/menu/acrobat.js`, inlined with its data by `webgl_site.py`): parts nested at her joints as HTML elements
   with inline SVG, every part, stone, obstacle, dust puff and her shadow a Web Animation (transform/opacity only) from one
   start time. Compositor-driven: she moves at the display's refresh rate and keeps moving while the engine compiles.
   Reduced Motion and Eco keep her still crouch.

Rebuild: `python3 tools/art/acrobat.py` (writes `tools/web/menu/acrobat.json`), after `~/.venvs/ochrebound/bin/python -I
tools/art/acrobat_parts.py` if the drawing or its joints change. Preview: serve `tools/web` and open `acrobat_preview.html?t=SECONDS`.

## The ponytail, reviewed (3 Dec 2026, later the same day)

The live stills showed the ponytail as a short spike that stood straight up over her head after a drop (the crouch out
of the roll, the slide, the bar dismount), while her approved drawings stream a long, waving lock level with the scarf.
Measured first (the page draws the simulation faithfully; the fault was the simulation): a 0.62 m rope of six links, its
bend stiffness applied 32 times a frame, so it moved as a rigid rod and swung up whole whenever her head dropped or pitched.

A first pass (longer, tied to the head, softer toward the tip) traded one fault for another: horns fell but the tip
whipped between keys. Gemini (Neon, thinking High; the full answer is kept in
D:/ochrebound-tools/work/s_c2fe/gemini_neon_high_ponytail_teleport.md) named the causes this ledger had measured: a tie
fixed in the head's frame aims upward when the head pitches forward; the head's 7.4 rad/s pitch at the dismount throws its
whole impulse into the first links; isotropic midpoint stiffness has no rest curve and no up/down asymmetry. Its mix, as
built in `tools/art/acrobat.py` `simulate_hair` (the scarf and sashes stay ribbons in `simulate_chain`):

- a rest curve: her drawing's own S (`hair_rest_curve`: the drawn centreline cut into ten equal links), the drawn length
  0.84 m (0.8 of the scarf tail, as in the approved crouch);
- bend limits that let it curl down freely and fold up only a little; each joint's turn since the last step damped;
- the S travelling down the lock as a wave in the rest angles while she moves (no pushing force, so no energy at the tip);
- drag split along the hair (light: it streams) and across it (heavy: no whip);
- the tie blended from her head's frame toward the world's back-and-down as her head pitches forward, never aimed up over
  an upright head; only part of the head's own turn reaches the lock;
- the skull as a circle the lock lies on; over an upright head the middle of the lock rises above her back only softly and
  never past 34 degrees; no link turns faster than 24 rad/s; sampled at 60 Hz (the page keys the ponytail at its own rate).

| Measure (491 frames) | live before | first pass | tied lock |
|---|---|---|---|
| horn frames (head within 70 deg of upright, mid-lock above 40 deg) | 28 | 13 | 0 |
| frames with a link turning > 60 deg between 30 Hz frames | 12 | 29 | 0 |
| largest link turn between two keys | 103 deg (30 Hz) | 112 deg | 22.9 deg (60 Hz) |
| trail angle on the run | -14 deg | -13 deg | -10 deg (her drawing: level) |
| straightness on the run (lower = a visible S) | 0.99 | 0.993 | 0.972 |

Seen in the preview and live: the lock streams long and waving on the run, curls behind her through the flips, lies back
after the slide, the roll, the bar dismount and the twist landing. The motion data grew to 53 KB gzipped (was 42 KB).

## Measured (live, Windows Chrome on the real GPU, Painterly High, 3 Dec 2026)

- Compositor frames during the whole boot: median gap 7 ms (the 144 Hz display), worst 444/437/389 ms while the engine's
  main thread was blocked 3.9 s compiling (before the acrobat: 451/438/368 ms). One earlier run showed a 1.0 s gap; the
  repeat did not: boot variance, not the acrobat.
- No page errors; three instances (first paint, gold cover, pause), 216 compositor animations; the page grew 42 KB gzipped.
- With the tied lock (Workers 53b2d33c): median compositor gap 7 ms, worst 486/424/306 ms inside the engine's 3.8 s compile
  block (before the acrobat: 451/438/368), no page errors. A first run measured 674 ms gaps while another Chrome tab animated
  a canvas on the same GPU (31 % 3D load): close such tabs before judging frame gaps.
- A genuine stall in the street (a 1.6 s main-thread block): she appears during it on the vellum glow and keeps moving on
  the compositor; a 150 ms block shows nothing.
