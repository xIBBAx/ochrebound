# Loader acrobatics sources (sessions c2feb6e8 and eed1a157, 3 Dec 2026)

Owner, 3 Dec 2026: "the aerobics ... ISHIA's original spinner, that character should do [them], because this is some
stickman looking character which I don't approve". The cut-out acrobat (tools/art/acrobat.py) is off the page; the
tricks are made from the approved runner herself.

Every clip: Google Flow (owner's account, project "Dec 03 - 16:44"), Omni 1.2 Flash, 6 s 16:9, 18 credits, first frame
= `ref_sprint_720.png` (frame 51 of ../sources/flow_sprint_360p_v1.mp4, upscaled 2x with Lanczos: the runner's own
drawing). Shared prompt body: "Keep this exact character and style the whole time: a solid flat black silhouette of a
young woman (no interior detail at all, pure black body), a loose ponytail and a red scarf streaming behind her, on a
pure white background with one thin dark grey ground line. Side-on view, she always faces right. The camera tracks her
so she stays in the centre of the frame and the ground line slides past; never cut, never zoom. ... Realistic, fluid
athletic motion. Full body always visible. No text, no extra people, no shadows, silent." Downloads: 720p original.

| File | Action asked | Used |
|---|---|---|
| t1_speed_vault.mp4 | one hand on a low pale stone wall, legs swing over, lands, sprints on | YES |
| t2_slide.mp4 (v2, session eed1a157) | sprint, fast feet-first slide on her side under a hip-high beam on two posts, springs straight back up, "never stops, never sits still, never stands upright", body always in profile | YES, frames 60-74 played at 3x (Flow still stands her up for a third of a second) |
| (v1, work/s_c2fe/acro_gen/t2_slide.mp4) | slide under a knee-high table | NO: sat and coasted 1.7 s, then stood up facing the camera |
| t3_kong_vault.mp4 | dive, both hands on a long low bench, legs tucked through, lands | YES |
| t4_front_flip.mp4 | one-foot take-off, tucked forward somersault over a stone trough | YES |
| t5_underbar.mp4 | grabs a chest-high bar on two posts, swings feet-first under it | YES |
| t6_dive_roll.mp4 | head-first dive over a low hand cart, forward roll, up running | YES |
| t7_twist_flip.mp4 | forward flip with a full twist over a low rubble pile | YES |

Build: `python tools/art/shadow_tricks.py` (reads this folder, writes tools/web/menu/trick_*.png, tricks.*.css,
tricks.json; `--sheet OUT.png` for a review sheet). The obstacles are taken from the same frames (a flat ink wash, drawn
per frame: Flow draws them in perspective), the camera's pan is measured from them, and the cuts land on the runner's
airborne stride drawings. Every clip was checked frame by frame before use (contact sheets in
D:\ochrebound-tools\work\s_c2fe\acro_gen and work\s_eed1).

Review fixes (session e4c4d21f, 3 Dec 2026, judged on real-GPU frame captures and measured):
- A faint runner showed behind the slide and the dive roll: seven parked layers (the plain runner and six idle tricks) sat
  at opacity 0.004 and summed to 5-6 grey levels. They park at 0 now; a cc trace shows they stay rasterised (loop 2: 3
  raster tasks either way, 0 dropped frames).
- The cart's wheels (one cut by the clip's edge, one just under the round-disc test) were left as arcs on the ground in
  the dive roll: any small island near the ground 60+ clip px from all of her is dropped with its rim.
- Six entry/hand-back morphs cut a foot off at the ankle (or lost a shin): each morph now uses the blend weight nearest
  its target that leaves her whole at 0.5 and 0.2 coverage; breaks of up to 6 output px get an ankle capsule.
