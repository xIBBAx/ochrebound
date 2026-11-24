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
