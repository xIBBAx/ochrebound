# The porter's job: generation ledger

Owner, 24 Nov 2026: "the walking guy is just walking here and there; some action should be done for him."
He now carries flour sacks from the pile by the carpenter's to the bakery, one at a time, for ever
(`tools/art/porter_job.py` -> `Art/HeroFrame/flipbooks/porter_job/`, played by `Runtime/Game/World/PorterRoutine.cs`).

Every request below was made once, in the owner's own logged-in tools (ChatGPT image thread "Generate Ochrebound
Ambience Image", Google Flow project "Nov 23 - 16:12", model Gemini Omni 1.2 Flash). Nothing is submitted twice.

## Keyframes (ChatGPT)

All in the exact frame of his loaded walk loop (`cinematic/opening/flip_porter_frame.png`, 1280x720, flat beige
backdrop #C4B6A0), registered onto it by SIFT on his legs (`tools/art/porter_keys.py register`).

| File | Request | Result |
|---|---|---|
| `K1_empty_raw.png` -> `E1_empty.png` | Same man, same size and place, hands free, mid-stride walking right, arms swinging, no sack | 56/70 inliers, scale 1.000, 0.12 deg |
| `K2_sack_raw.png` -> `K2_sack_reg.png` | E1 plus the same full sack lying just ahead of his front boot (first try too small; asked again: torso-sized, a hand's width clear of the boot) | sack only composited onto E1 (`porter_keys.py compose`), so he stays pixel-identical |
| `E1s_sack_ahead.png`, `D1_drop_last.png`, `L0_lift_first.png`, `L1_lift_first_v2.png` | Composed from the above (mirrored where he walks left) | first/last frames for the clips |

## Clips (Google Flow, Omni 1.2 Flash, locked camera, flat backdrop, silent)

| File | First / last frame | Prompt (short) | Credits |
|---|---|---|---|
| `clip_walk_empty_1.mp4` (4 s) | E1 / E1 | seamless loop, walks in place empty-handed, arms swinging, back for the next load | 12 |
| `clip_drop_1.mp4` (6 s) | loaded walk frame / D1 | stops at the bakery, swings the sack down, presses his back, wipes his brow, turns left and walks off | 18 |
| `clip_lift_1.mp4` (6 s) | L0 / loaded walk frame | rejected: he turned away from the sack first | 18 |
| `clip_lift_2.mp4` (6 s) | L1 v2 (already facing left, mid-stride) / loaded walk frame | steps up to the sack, bends with a straight back, heaves it onto his shoulder, turns right, sets off | 18 |

Seams measured by `porter_job.py` (mean difference /255 on the man alone): walk loop 0.31, empty loop 0.64,
walk->drop 2.11, drop->empty 1.24, empty->lift 2.46, lift->walk 1.41. Walk paces come from his planted boot in the
drawings (loaded 0.738 m/s, empty 0.812 m/s), so he never skates.
