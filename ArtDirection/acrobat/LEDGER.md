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
of the roll, the slide), while her approved drawings stream a long, waving tail level with the scarf. Measured before
changing anything (`simulate_chain` per frame, and the page's own DOM at the same frames, which agree):

- The page drew the simulation faithfully (no sign error). The spike was the chain itself: 0.62 m (0.56 of the scarf tail;
  her crouch drawing has 0.8, her rig drawing 1.0), six links and a bend stiffness of 0.22 applied 32 times a frame (four
  constraint passes, eight substeps), so it moved as a rigid rod and swung up whole whenever her head dropped.
- "Horn" frames (head within 70 degrees of upright, the middle of the tail above 40 degrees): 28 of 491.

What it is now: 0.84 m in 10 links; a tie (`tie` 0.35) that holds the root in the direction she is drawn with it, turned
30 degrees down for the hair's own weight (`droop`: the drawing streams it in a wind), so the root turns with her head
through every flip and the length lags and curls behind it; stiffness eased from 0.06 at the tie to 0.003 at the tip.
Horn frames 13 (all but the bar dismount, where the tail follows her forward rotation over for 0.23 s), link turns over 90
degrees between two keys 1 (was 4), the run's trail angle unchanged (-13 against -14 degrees).

Rejected on the numbers: more flutter (a visible wave, but up to 55 frames whipping more than 90 degrees between keys: a
strobe), less drag (heavier hair, more horns, not fewer), a tie in the drawing's exact direction (19 horns: a bowed head
then lifts the root).

## Measured (live, Windows Chrome on the real GPU, Painterly High, 3 Dec 2026)

- Compositor frames during the whole boot: median gap 7 ms (the 144 Hz display), worst 444/437/389 ms while the engine's
  main thread was blocked 3.9 s compiling (before the acrobat: 451/438/368 ms). One earlier run showed a 1.0 s gap; the
  repeat did not: boot variance, not the acrobat.
- No page errors; three instances (first paint, gold cover, pause), 216 compositor animations; the page grew 42 KB gzipped.
- With the reviewed ponytail (Workers 8db6cd0d): median compositor gap 7 ms, worst 437/437 ms inside the engine's 4.1 s and
  2.4 s compile blocks (the same as before the acrobat), no page errors; the motion data grew 2.6 KB gzipped.
- A genuine stall in the street (a 1.6 s main-thread block): she appears during it on the vellum glow and keeps moving on
  the compositor; a 150 ms block shows nothing.
