# Loader runner sources (session c5579595, 29 Nov 2026)

Owner order (29 Nov, AFK steer): the rig-rendered runner (image_9ede9e.png) is dropped; the runner is 2D-sourced.
Research: Pinterest (Shadow Fight 2 silhouettes, Richard Williams run sheets) -> four laws: 25-35 deg lean, negative-space
windows between limbs, a scarf streaming along the line of travel, a low wide knee-bent ready crouch.

| File | Tool | Request | Used |
|---|---|---|---|
| flow_sprint_360p_v1.mp4 | Google Flow (owner's account, Omni 1.2 Flash, 360p, 4 credits; 6 left before) | 4 s side-on locked-camera black silhouette sprint, red scarf, white ground | YES: the run (24-frame stride from frame 45, lean 21 -> 28 deg by an ankle shear) |
| chatgpt_sprint_sheet_v1.png | ChatGPT GPT-6.2, thinking High, 4:3 | 12-frame 4x3 sprint sheet | no (kept as Path B fallback; rows repeat 4 poses) |
| chatgpt_ready_crouch_v1.png | ChatGPT, same thread | low martial ready crouch | no (wild hair strands, claw fingers) |
| chatgpt_ready_crouch_v2.png | ChatGPT, same thread | v1 with one sleek ponytail, closed hands, smooth scarf | YES: the ready stance |

Build: `python tools/art/shadow_spinner.py ArtDirection/spinner/sources/flow_sprint_360p_v1.mp4 ArtDirection/spinner/sources/chatgpt_ready_crouch_v2.png --unity`
(writes tools/web/menu/runner*.{png,json} + Resources/Menu copies). Review sheet: --sheet OUT.png.
