# Background actions: generation ledger

Owner, 24 Nov 2026: "use the video generation for some actions; some action in the background should be done".
Each clip is a Google Flow loop (project "Nov 23 - 16:12", Gemini Omni 1.2 Flash, 6 s, 16:9, locked camera, silent)
made from the actor's own corner of the owner's painting (`<name>_frame.png`, box in `<name>_frame.json`) as BOTH its
first and last frame. `tools/art/flipbook.py <name> clip_<name>_1.mp4` turns it into a 12 fps painted flipbook:
stabilised on the static part, colour-locked to the graded street (L4), matted solid over everything the clip changes
near the actor (the near plane only held an inpainted guess there), premultiplied. One request each, 18 credits each.

| Actor | Panel | Action asked for | Clip |
|---|---|---|---|
| baker | 2 | draws a loaf from the oven on her peel, lays it with the others, wipes her hands, tucks her hair, slides the peel back; fire flickers | clip_baker_1.mp4 |
| carpenter | 2 | three long strokes of the hand plane, shavings curling off, runs his palm along the plank, blows the dust | clip_carpenter_1.mp4 |
| press (printer + reader) | 1 (opening view) | hauls the screw-press bar, the platen comes down, lays the sheet on the stack; the woman reads the fresh sheet, turns it over, smiles | clip_press_1.mp4 |
| scribe | 3 | writes, dips the quill, taps it, blows on the ink, strokes his beard, writes again; lantern flickers | clip_scribe_1.mp4 |
| potter | 3 | wheel turning, draws up the jar's neck, smooths its shoulder, wets his fingers, leans in to check | clip_potter_1.mp4 (the first submission had the scribe's frame attached by mistake; resent with his own) |

## 25 Nov 2026: every clip at 1080p

Owner, 24 Nov: "every video generated/exported via Google Flow MUST be 1080p; never stretch low-res/720p clips onto
high-res painted art". Every Flow clip the game uses (workers, pigeons, the porter's job, the smith and porter walks,
the King, Queen and Titan loops: 39 files) was re-exported from the Flow project as "1080p Upscaled" (Flow's own upscale
of the same generation, so the motion is untouched) and matched to its 720p original frame by frame
(`tools/art/flow1080.py match`: mean grey difference of the frames at 1, 3 and 5 s, best vs next-best); the 720p files
are kept beside them in `720p/`. Flow's 1080p export carries 190 of the 192 frames (8 s) or 143 of 144 (6 s): the last
frames are dropped; the loops close on frame 189 (mean seam difference 1.7/255 on a settled pose). Two unmatched exports
(an unused "King mocking children" take, the potter clip with the scribe's frame) were not used. The books are rebuilt
from the 1080p clips (`tools/art/rebuild_books.sh`) with the lost-and-found ink pass (`tools/art/ink_soften.py`).

## 25 Nov 2026 (session ad20f0ac): integrity, seams and cuts, measured on what ships

- Integrity (`tools/qa/book_integrity.py`, run BEFORE any Unity import): all 12 actor books (baker, carpenter, potter,
  press, scribe, smith, porter, porter_job, three pigeon books) - every frame the JSON names exists, is a complete PNG
  (CRC-verified, fully decoded), and its lost-and-found ink record matches the bytes on disk: 0 missing, 0 broken,
  0 ink mismatches. The interrupted session's rebuild had in fact finished ("books rebuilt"); 1,545 orphan `.meta`
  files left by the fl_ -> f_ frame rename were removed.
- Raw clips (`tools/qa/clip_seams.py`, whole 480x270 frames, 42 files): the whole-frame last -> first difference is
  dominated by the background and Flow's upscale noise, so it is NOT the shipped seam.
- Shipped seams (`tools/qa/book_seams.py`: each frame placed where the game draws it, measured over the pixels the
  actor covers; clean = no bigger than the loop's own 95th-percentile frame step): every worker loop 0.41-0.87x,
  pigeon idles 0.56-0.99x, the porter's walk 0.64x / empty walk 0.69x / break 0.78x, the sack hand-over at 3.5 s
  0.23x (drop -> break) and 0.46x (break -> drop). The porter's clip-to-clip cuts were 1.20x (walk -> drop), 1.42x
  (drop -> empty, mirrored), 1.35x (empty -> lift) and 0.99x (lift -> walk): two different generations' poses meeting.
  PorterRoutine now dissolves the outgoing drawing into the incoming one over 3 frames (CutFade) at a cut; the clips'
  own frames and timing are untouched.

## 25 Nov 2026 (session 1693e70c): Panel 4, Old Kiln Square

Two new in-place workers on the new panel (Flow project "Nov 25 - 14:45", Mihar Shaikh account, Omni 1.2 Flash, 8 s,
first = last frame = the actor's own corner of the stitched plate, `<name>_frame.png/.json`, two loops per request,
exported "1080p Upscaled", 190 frames each):

| Actor | Panel | Loops | Book |
|---|---|---|---|
| binder (Mirek the bookbinder) | 4 | a: pushes the curved needle through the folio's spine, draws the waxed thread out, pulls it tight, smooths the spine; b: lifts the folio to inspect the binding over his spectacles, nods, turns a page | seam 0.198 / 0.388 vs ordinary step 0.568 / 0.537, surroundings 100 % still, 0 cut frames |
| reader (woman on the bench) | 4 | a: looks up at the street, tucks a strand of hair, back to the book; b: turns a page, smiles faintly at a line | seam 0.077 / 0.091 vs step 0.220 / 0.102, surroundings 100 % still, 0 cut frames |

Built with `tools/art/flipbook.py v2 NAME clip_NAME_1.mp4 clip_NAME_2.mp4` + `ink_soften.py book ... 0.6` (also in
`tools/art/rebuild_books.sh`); the cut audit over every book and every giant video at every frame: 0 cut frames.

## 26 Nov 2026 (session 179baf87): the pigeons lose their matte
- AGY's sweep: a pale matte halo round the parapet pigeon (sw_35-45). Root cause: the books are drawn at half size
  about the birds' feet (HeroFramePigeons, PigeonScale 0.5, 25 Nov) but their frames carried a full-size matte of the
  clip's wall and perch plus Flow's pale glow round each bird; at half size it can never line up with the stone.
- pigeons.py bird_only(): bird = what differs from the take-off clip's median (the empty perch), except the pale glow
  (lighter and only mildly off it); pale paint a bird's darker body closes round is kept (pale breasts and wings, so
  the flights lost the holes they had); roof-tile pixels and chunks under a fifth of the largest bird dropped. All
  three books rebuilt from the same clips (hand-overs, velocities and wing windows identical to before).
- HeroFramePigeons: the half-size anchor ("the lowest drawn pixel") now in box px (it added scaled sizes to box-px
  offsets; with the old matte below the feet the two errors happened to cancel).
- Left as painted: pigeon d's soft warm glow on the wall is the painting's own light round the bird. Pigeon c's
  doorway keeps an inpaint smudge the half-size bird no longer hides (a ChatGPT repaint would close it).
- 27 Nov 2026: carpenter loop b had two stretches made "on twos" (14 held frames, 12 % of its moving steps); each held
  copy replaced by its neighbours' midpoint with `tools/art/twos_fix.py book .../flipbooks/carpenter b` (loops + clips
  offsets/sizes and ink.json updated; originals in ArtDirection/flipbooks_pre_twos/carpenter). Every other worker,
  porter and pigeon loop measured <= 5 % (noise). Pigeon c's doorway smudge: repainted, see ArtDirection/fill/PATCHES.md.

## 1 Dec 2026 (session 0b0cf095): Comma, the cat

The canon's cat (docs/STORY.md: "Belongs to nobody. Always sleeps on the most important page in the room ... She just
likes warm paper."), new to the live street: asleep on the press's stack of fresh sheets on the little cabinet beside the
woman reading them (Panel 1, the opening view; plate box [890, 1135, 1290, 1360]).

| Step | Tool | Request | Output |
|---|---|---|---|
| Input | `tools/art/comma.py input` | the street as the game draws it there (graded L4 over the painting where L4 is open; the plate's painted Kai is not in it), 1920x1080 | `comma_input.png` |
| Paint-in | ChatGPT (GPT-6.2, thinking High; chat "Edit image cat addition") | add ONE sleeping tabby (ochre-and-cream, white chest and paws, darker tail tip) curled on the stack, head at the right end, face three-quarters to the viewer; match the gouache style, ink weight and softness; change nothing else | `comma_chatgpt1.png` (1672x941) |
| Place | `tools/art/comma.py place comma_chatgpt1.png` | SIFT-registered (386 inliers); the cat cut by SAM 2.1 (box + 5 positive / 5 negative points) plus her contact shadow (only what the painting darkened in the 30 px under her, column by column); everything else stays the street's pixels | `comma_frame.png`, `ArtDirection/hero_frame/S_comma.png` |
| Loops | Google Flow (project "Nov 23 - 16:12", Omni 1.2 Flash, 8 s, 16:9, first = last frame = `comma_frame.png`, one request for two videos, locked camera, nothing else moves, silent) | a: asleep (breathing, tail tip, ear twitch); b: opens her eyes, lifts her head toward the street as if two children stopped to look, slow blink, small yawn, settles back | `clip_comma_1.mp4` ("Tabby cat sleeping on paper"), `clip_comma_2.mp4` ("Cat opening eyes and yawning"), 1080p Upscaled, 190 frames each; 720p originals in `720p/` |
| Book | `tools/art/flipbook.py v2 comma clip_comma_1.mp4 clip_comma_2.mp4` | 24 fps; seams a 0.0 vs step 0.005, b 0.0 vs step 0.057; surroundings 100 % still; 1.2 MB at BC7; sleep loop resting drawings 0-22, 115-141, 147-187 | `Art/HeroFrame/flipbooks/comma` |

In game: `World.CommaCat` (sleeps; a child who all but stops within 1.4 m of her middle for 0.9 s wakes her at her next resting drawing;
24 s before children can wake her again; she wakes on her own every 70-120 s); `HeroFrameBuilder.AddComma()`.
