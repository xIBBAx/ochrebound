# Kai and Ishia's room (HomeFilm.cs)

Owner, 2 Dec 2026: "the home entrance of kai and ishia once they go in ... users won't know where they went ... play a
video where kai and ishia relaxes for a bit ... every time doing some random actions or motions in their room ... once
user hits S to come back then the video should show they're packing up and going outside".

Every film starts on the same painting (rest_a_key.png); the room films also END on it (Flow first + last frame), so
they chain without a seam, and the way out begins on it too. Silent (the street's music plays on). The Flow sparkle is
reversed, not blurred (unspark.py: its alpha measured on a Flow clip of a pure black frame, black_1080.mp4,
star colour C 220 chosen by least outline residue on the real clips, a 2 px outline band filled from its neighbours; a
delogo box left a visible smudge and was dropped). Shipped files: Assets/StreamingAssets/home/*.mp4, listed in
Assets/Ochrebound/Resources/Home/home_films.json.

| File | Tool | Request | Result |
|---|---|---|---|
| rest_a_key.png | ChatGPT (GPT-6.2, thinking High), chat "Paint home scene", refs kids_ref_ishia_left_kai_right.png + style_street_*.png | 16:9 gouache painting of their upper room in the old quarter: ochre plaster, low bed, window on tiled roofs and the aqueduct, ledgers, rope, teapot; Ishia cross-legged sketching, Kai on the bed, hands behind his head | 1672x941, both kids on model (coat quatrefoils, glasses, goggles, teal tunic, red scarves), no text |
| rest_a (Flow project "Dec 02 - 23:15", Omni 1.2 Flash, 8 s, 24 credits) | Flow agent, image as first AND last frame | Ishia shows Kai her aqueduct sketch, he nods, she laughs and draws on, he settles back | 1280x720 24 fps 192 f; first/last frame mean diff 3.9/255; faces hold; sparkle lower right |
| rest_b (same project, 24 credits) | Flow agent, first + last frame | Kai dozes; Ishia tickles his nose with her scarf, scurries back and pretends to draw; he opens one eye, smirks, settles back | 192 f; seam 4.1/255; prank reads, faces hold |
| leave v1 (24 credits) | Flow agent, first frame only | they pack (scroll tube, satchel), walk to the left door and out into the light | REJECTED: a second door appears mid-room, the room re-lays itself, Kai walks back in |
| leave_end_key.png | ChatGPT, same chat | the same painting a moment after they left: bed rumpled, satchel gone, the left door open on the sunny street | lines up with rest_a_key (shelf, window, teapot at 0,0 offset) |
| rest_c (24 credits) | Flow agent, first + last frame | a pigeon lands on the sill; Kai tosses a crumb, it flies down to peck by Ishia, then out over the roofs | 192 f; seam 4.0/255; one pigeon throughout, continuous |
| black (4 s) | Flow agent, black_key.png first + last | pure black, still | the sparkle alone: peak C*a 147.8 at 1080p |
| leave v2 = leave (24 credits) | Flow agent, rest_a_key first, leave_end_key last | the way out (as v1), one door only, camera locked | Kai opens the left door inward, they step out into the street, Ishia glances back; ends on the empty room |
