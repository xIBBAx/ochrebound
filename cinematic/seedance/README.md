# Ochrebound: "The Smooth Page", five historical Milestone 1 teaser films

Five dialogue-free films of 10 seconds each, produced during the retired Milestone 1 Sunlit Margin phase. They play in
order on the first run, between the title and the choice of traveller, and the last frame of Film 05 becomes the
choice. This folder holds everything needed to generate them: the scripts, the exact prompts, the reference images,
the settings, the order of uploads, and the plan for what happens after.

The free tier: five videos, 10 s, 480p, valid until **Sunday 22 Nov 2026, 11:59 PM PST**.

**The look: Meadow Light.** Taken from the reference clip you chose, without its rider:
- a saturated cobalt sky with a few white clouds;
- emerald meadows full of small white flowers;
- white stone with blue-violet shadow;
- deep blue cliffs, and long old walls climbing green hills;
- high clear sun;
- a slow gliding camera;
- one red accent, which is Ishia's scarf streaming behind her.

It is calm and low cortisol: nothing startling, nothing loud. The game itself is being repainted in the same look, so
the films and the play match.

Everything in `refs/` and `plates/` is built from the game's own art by `tools/cinematic/seedance_refs.py` (no generated
imagery): the original concept turnarounds of Ishia and Kai, the painted world layers repainted in the Meadow
Light palette (`tools/art/paint.py --classes world_<layer>`, palette in `art/spec/style.json`), the prologue's painted
Copyhouse (re-rendered at a new camera through the game's own paint pipeline), the clue art, the brand marks, and one
CC0 texture (Poly Haven, Weathered Planks). Rebuild any image with the script.

---

## Section 1. The story the films stand on (verified)

### Canon used (each point read in the repository)

| # | Fact | Source |
|---|---|---|
| 1 | Ishia Sahar is 14 and Kai Sahar is 16. Three years ago they lost their parents, Noor and Idris, in the fire that sealed the Copyhouse. | docs/STORY.md:15, :119, :133 |
| 2 | The Copyhouse copied every line perfectly, "corrected" warnings like *this joint fails under load*, and smoothed every thumbprint away. | STORY.md:67-69, :172-176 |
| 3 | A thumbprint means a person checked the page. A page without one is a *smooth page*. | STORY.md:66-69 |
| 4 | Paper still drifts from one high window of the sealed Copyhouse. A smooth page lands on the notice board, stamped `UNCHECKED · NO PRINT`. | STORY.md:180-181, :254-256; Editor/WorldBuilder.cs (the stamp) |
| 5 | Ishia learned to read from the Unfinished Atlas on her mother's lap. Her vermilion scarf was knitted by her mother and is "always a beat behind her". | STORY.md:122-128 |
| 6 | Kai carried Ishia out of the fire and has protected a memory from her ever since. | STORY.md:136-137, :339-341 |
| 7 | Kai's deep-indigo drafting coat was his father's, cut down, still a little long. | STORY.md:142 |
| 8 | The Warm Pillar (retired Milestone 1 landmark) is the one the Sahars finished before the fire: tuned and warm. Its door frame carries two ochre thumbprints, a large one and a small one ("a parent's and a child's"). | STORY.md:215; WorldBuilder.cs (Pillar door) |
| 9 | Children pressed their small prints beside their parents' "to help". On a bridge post, Ishia reads: "Two prints. One's tiny. Somebody brought a helper." | STORY.md:349; Runtime/Game/World/InspectPoint.cs |
| 10 | "Mum used to say it every time she pressed a print." (Ishia, at the lintel) | InspectPoint.cs |
| 11 | Noor and Idris are never shown. They are present only through their handwriting, their tools, the scarf, the coat and the thumbprints. | docs/CINEMATIC_DIRECTION.md, decision 5 |
| 12 | Every transition has a cause in the world (light, a page, the wind, attention). | CINEMATIC_DIRECTION.md, decision 6 |

### Proposed additions (mine, flagged; none contradicts canon)

| # | Addition | Film | Weight |
|---|---|---|---|
| A1 | Kai watches the Copyhouse window from a rooftop at dawn, before anyone else is up. | 01 | Light |
| A2 | An unseen ink-stained hand stamps the smooth page. It suggests Orrin, but he is never shown. | 02 | Light |
| A3 | Ishia's memory: as a small child, on the Atlas page, she pressed her tiny print beside her mother's while her mother knitted the scarf. The needles stop. Built only from canon items (lap, Atlas, scarf, "to help" prints). | 03 | Medium |
| A4 | On the night of the fire, the children came out wrapped in their father's coat. This is how the coat became Kai's. | 04 | Medium |
| A5 | As Kai looks back, the gate's doors swing shut from inside, and he keeps Ishia's face turned away. It stages canon fact 6 without saying who closed the doors, or why. | 04 | **Moderate: hints that the parents stayed** |
| A6 | At the Pillar door, the siblings hold their thumbs over the two old prints without touching them, and both have outgrown them: the prints are the two children's. This reads canon's "two old ochre thumbprints, one large and one small, from when the kids were little" (STORY.md:348-350) onto the door's doubled prints. | 05 | Medium |
| A8 | The same pair of children's prints is on the Copyhouse's window sill, and the escaping page slides across them. It means the children were at the Copyhouse with the parents who helped build it (canon, STORY.md:152-153). It plants the game's question, *what did our family build?*, and gives away nothing of the fire's reason. | 01, 05 | **Moderate: the reveal of Film 05** |
| A7 | The sound motif (Section 7). | all | Light |

**A5 is the one to decide on.** It is the emotional centre of the five films, and it is honest to canon: Kai protects a
memory, and this shows him protecting it. It does not show the parents, and it does not reveal that the fire was set
on purpose. If you want no hint at all, replace the doors line in `prompts/F04_prompt.txt` with: *"Behind him, a
burning beam drops across the gate and the firelight behind it is lost in smoke."* The rest of the film stands.

### Kept back for the game (never shown or hinted)

- The parents set the fire on purpose.
- The Copyhouse was copying *through the Seam*.
- The Seam, the Listening Desk, the Gloss, and the Last Hour folios.
- The crossed-out line "Finish the Gloss. It was always yours."
- Anything inside the Copyhouse.
- The children's new prints, which belong to the ending.

---

## Story logic (the review of 22 Nov)

**The question.** Why does the sealed Copyhouse still let out perfect pages, and what did the Sahar family have to do
with it?

| Film | Caused by | Who knows what | Withheld | Earlier detail paid off | Sets up |
|---|---|---|---|---|---|
| 01 | The breeze through the one open shutter (canon) | Kai sees a page leave. The audience also sees two small prints on the sill. | Whose prints; why Kai looks like that | | 02 (the page), 04 (Kai's look), 05 (the prints) |
| 02 | Film 01's page | Ishia and the audience: the copy has lost its check and its warning | Whose print | Film 01's clean page | 03 |
| 03 | Film 02's empty corner | Ishia remembers pressing her tiny print beside her mother's. The audience learns that children pressed small prints beside their parents'. | How her mother died | The print in Film 02; Film 01's small print reads as a child's | 04, 05 |
| 04 | Ishia's look toward the Copyhouse | Kai saw the doors close from inside and kept her from it | Who closed them, and why | Film 01's look; the same frame as Film 01 | 05 |
| 05 | Ishia climbs to her parents' Pillar; Kai follows | Both: they pressed these prints as small children. The audience: the same pair is on the Copyhouse sill. | What is behind the door; why they were at the Copyhouse; what happened inside | Film 01's sill; Film 03's habit | The choice; gameplay |

**The three layers**
- **Visible truth.** What clearly happens:
  - A page leaves the sealed Copyhouse over two old prints.
  - The copy lacks a check and a warning.
  - Ishia remembers pressing a print beside her mother's.
  - Kai remembers doors closing from inside.
  - The same pair of prints is on the Pillar door, and both siblings have outgrown them.
- **Apparent truth.** What the viewer concludes:
  - The machine erased the family.
  - The parents did not come out.
  - The children were at both buildings as small children.
  - The family helped make the Copyhouse.
- **Hidden truth.** What the game will establish:
  - The parents helped build it, and later burned it on purpose to stop it copying through the Seam.
  - They sent the children out first.

**The motifs, before and after the reveal**

| Motif | Before Film 05 | After Film 05 |
|---|---|---|
| The thumbprint | "Someone checked this." In Film 03 it becomes love: a child helping a mother. | Identity: the children's own marks, on the door their parents finished and on the machine that took them. |
| The smooth page | A curiosity, then the erasure of a mother's print. | It slid over the children's own prints in Film 01 and carried nothing of them away. |
| Doors | The open shutter, where pages leave (01); the gate closing from inside (04). | The warm door left for them (05): the door that closed, against the door left open. The last shot splits the siblings between the two. |

## Section 2. The five films

**The shape.** One morning: a page falls, the girl catches it and learns what it is, the past answers twice, and then
the door. Two memories, one for each sibling, mirror each other:

- Ishia remembers **pressing** a print, which means belonging.
- Kai remembers a door **closing**, which means losing.

Film 05 puts both at one door and lets them see how far each has to go. Nothing is explained. Everything is shown
once, and paid off once.

**How it is told** (suspense by withholding, inspired by Nolan without imitating him). The audience always knows a
little more than one sibling and a little less than the other. Two match cuts hinge the timelines: a fingertip in
Film 03, and a look back over the shoulder in Film 04. Each film ends on a face that has just understood something it
won't say.

**How it looks.** Meadow Light, from your reference clip, built with the illustrated 2.5D method (the Injustice 2 endings approach rather than their look).
- **Palette:** saturated cobalt sky; emerald meadows full of small white flowers; white stone with blue-violet shadows; deep blue cliffs wearing grass on their crests; one red accent, Ishia's scarf, which streams behind her the way the cape does in the clip.
- **Light:** high and clear, with crisp shadows.
- **Camera:** slow and gliding, often low over the grass.
- **Composition:** painted planes that move in depth; held compositions; long diagonals of cliff and wall.
- **Restraint:** few shots, no flares, no particle spam, nothing sudden.

**Continuity**
- **Geography.** The Copyhouse is always screen right and up. Every look toward it goes right.
- **Wind.** It blows right to left in every film.

### Film 01: "One High Window"
- **Purpose:** the hook. High on a blue cliff above the meadows, a sealed, scorched building still lets out perfect paper, and one boy, lying in the grass, watches it as if it owes him something.
- **What the viewer learns:** the town, the Copyhouse, the smooth page, Kai.
- **What stays mysterious:** what is inside; why it still lets paper out; why Kai looks at it like that.
- **Characters:** Kai (16).

| Time | Picture | Camera | Sound (built in post) |
|---|---|---|---|
| 0.0-3.5 | Morning. The Copyhouse on top of the deep blue cliff: white against cobalt, soot above the one dark open shutter. The camera glides low over the meadow toward it, grass and small white flowers drifting under the lens. | A low, slow glide forward (the reference clip's camera). | Breeze through long grass, larks far off. Then, faint, the shutter's hollow tone: one low note of wind across an opening. This is **the Copyhouse motif**. |
| 3.5-6.0 | One white sheet slides over the sill, rests against the soot for one breath, then the breeze lifts it and it floats down and to the left, turning in the sun. | Still close insert. | The soft tick of paper on stone, then its flutter. |
| 6.0-10.0 | Kai lies back in the meadow grass on the hillside, one arm behind his head, already looking up. His eyes follow the page down and left. His jaw tightens a little. He doesn't move. | Still close-up, a slow drift. | Cello, one soft low note under the breeze. |

- **Art:** the morning plate (`plates/F01_Start_Copyhouse_Morning.png`) is the prologue's painted Copyhouse, re-rendered from below, standing on the repainted blue cliff, with the meadow in the foreground.
- **Continuity out:** the page is falling down-left, toward the market.

### Film 02: "No Print"
- **Purpose:** teach the world's one rule without a word. A checked page carries a thumbprint. The smooth page is perfect and unchecked, and the town marks it.
- **What the viewer learns:** what a print means; Ishia (quick, delighted, touches before she reads).
- **What stays mysterious:** why a perfect copy is dangerous.
- **Characters:** Ishia (14); an unseen hand (A2).

| Time | Picture | Camera | Sound |
|---|---|---|---|
| 0-3 | The notice board in the white-stone Paper Market. The page floats in on the breeze from the upper right and skims the pinned papers. Ishia runs in from the left, her long red scarf streaming behind her, and presses it flat, laughing. | Still, a gentle follow as she arrives. | The market waking, unhurried. Her boots on stone. A palm on paper. |
| 3-7 | She holds the white sheet beside an older pinned plan of the same bridge. Line for line the same, but the old one has an ochre print and a red ring on one joint, and the copy has neither. Her eyes move from corner to corner; her smile goes. | Slow push in. | The market drops away. Only paper moves in the wind. |
| 7-10 | An ink-stained hand brings a wooden stamp down, once. It leaves a red mark. Ishia looks up to the right, toward the cliff, thoughtful. | Still insert, focus moving to her. | **The stamp**: a single soft wooden thump. |

- **Text:** the stamp is generated blank. The genuine `UNCHECKED · NO PRINT` is composited in post, in the game's display face (Section 6).

### Film 03: "Her Mother's Print"
- **Purpose:** what the copy erases is people.
- **What the viewer learns:** Ishia learned the print on her mother's lap; the scarf was being knitted for her; her mother is gone.
- **What stays mysterious:** how her mother died.
- **Characters:** Ishia (14); Ishia at about five (her hand only). Her mother is **not shown**: only her knitting, and her print.

| Time | Picture | Camera | Sound |
|---|---|---|---|
| 0-3 | Overhead, the two plans on the dyer's counter, under the awning's shadow. Her fingertip runs along the bridge line, into the red ring, across to the same clean joint on the copy, then back to the ochre print. It covers the print. | Overhead, still. | Fingertip on paper. The market far away. |
| 3-7 | **Match cut on the fingertip** into lamplight, years earlier. A five-year-old's hand with a red wool cuff presses a tiny print beside a large one on an old atlas page, then lifts. At the edge of the frame, half-knitted vermilion wool on two needles; a ball of red yarn rolls. The needles stop. | Overhead, same angle, still. | Lamp hiss. Needles clicking. Then **the print figure**: three felt-piano notes, rising. The fourth never comes, because the needles stop. Silence. |
| 7-10 | Bright morning again, the cobalt sky and meadow soft behind her. Ishia (14) draws her hand to her throat and closes it around the scarf. She looks up, right, toward the cliff. The fringe lifts a moment after her. | Slow push in. | The breeze returns. Under it, the Copyhouse tone, faint. |

- **Cut motive:** the fingertip covering a print, and the light changing from morning to lamplight.

### Film 04: "What Kai Carries"
- **Purpose:** the second sibling, and the night of the fire, told quietly. It changes what Film 01 meant: Kai was not watching a window, he was watching a door he saw close.
- **What the viewer learns:** the night of the fire; that Kai carried Ishia out in their father's coat; that he saw something and has kept her from it.
- **What stays mysterious:** what he saw; who closed the doors; why nobody followed.
- **Characters:** Kai (13 in the memory, 16 now); Ishia (11, face hidden; 14 now, small and far).

| Time | Picture | Camera | Sound |
|---|---|---|---|
| 0-3 | Three years ago, a quiet moonlit night. **The same frame as Film 01**, under stars. The open shutter glows orange from inside, and a few embers drift up like fireflies over the meadow. The camera tilts slowly down the wall to the gate, open, with soft firelight spilling onto the grass. | The same angle as Film 01; then a slow tilt down. | Night crickets, a far low hum of fire inside the walls. Inside it, the Copyhouse tone. |
| 3-7.5 | Kai (13) walks out into the moonlit grass carrying Ishia (11). Both are wrapped in one long indigo coat far too big for them; her scarf hangs down. He stops and looks back over his right shoulder. The doors close slowly and softly from inside; the line of warm light narrows to a thread and fades (A5). He keeps her head on his shoulder so she does not turn. | A gentle follow into a close shot. | His breath. The doors meet: one soft wooden close. Then **silence**, a full second, only crickets. |
| 7.5-10 | **Match cut on the look back.** Bright morning, now: the sunlit meadow, the long old stone wall climbing the hill. Kai (16), in the same coat cut down to fit, turns his head back over the same shoulder. He breathes out slowly, turns forward, and fastens the top clasp. Far ahead up the green hill, small, Ishia is running up the path, her red scarf streaming behind her. | Still close-up matched to the look back. | The breeze and larks return. The cello holds one note. |

### Film 05: "Two Prints"
- **Purpose:** bring both memories to one door. The warm Pillar the parents finished carries a large old print and a small one.
- **What the viewer learns:** the parents' work is waiting here, and the children were here with them once. Each sibling stands in a different place in the same loss: she has outgrown the child; he has not grown into the parent. That is where each one's story starts.
- **What stays mysterious:** what is behind the door; whose prints exactly; what the parents finished.
- **Characters:** Ishia (14), Kai (16).

| Time | Picture | Camera | Sound |
|---|---|---|---|
| 0-3 | The Warm Pillar (retired Milestone 1 landmark)'s warm door on the green hilltop terrace, its lamp lit, cobalt sky behind. Ishia comes up the last steps from the left, out of breath, and stops in the warm light. Kai arrives a step behind, on her right. | Still, wide. | Breeze over the hilltop. The door's low warm hum. Her breath. |
| 3-7.5 | Extreme close-up of the door frame: the two faded ochre prints. Her thumb hovers over the small one, and hers is bigger now. His hovers over the large one, and his is still smaller. Neither touches. | Still macro. | Two quiet breaths. The hum. |
| 7.5-10 | Locked-off symmetrical two-shot. Ishia left in the door's warm light; Kai right, in cool blue shade, with the meadow, the cobalt sky and, far off, the white Copyhouse on its blue cliff behind him. They look at each other. She almost smiles. He lowers his hand. The grass moves. Hold. | Locked off, no movement in the last second. | **The print figure completes**: all four notes, for the first time, under the hum. The last note rings into the choice. |

- **Into the choice:** the last frame is the choice. Ishia stands left and Kai right, which is the roster order in Editor/SelectSceneBuilder.cs. The game dissolves it into the select scene with its paper wash (Section 5).

---

## Section 3. The reference images

Each image is 1920x1080 PNG, built from the game's own art and checked by eye. Text on a reference leaks into
generated video, so the references carry no words.

| File | What it is | Built from | Used in |
|---|---|---|---|
| `refs/Ishia_Canonical_Reference.png` | Front, side and back at full height, plus front and profile head studies | art/incoming/ishia/ishia_{front,side,back}.png (the original concept turnarounds) | 02, 03, 04, 05 |
| `refs/Kai_Canonical_Reference.png` | Front, side and back at full height, plus front and profile head studies | art/incoming/kai/kai_{front,side,back}.png | 01, 04, 05 |
| `refs/Ochrebound_Style_Master.png` | The Meadow Light look in one sheet: the repainted market, the Copyhouse on its blue cliff, both travellers as drawn, the palette (cobalt, sky, horizon blue, meadow green, deep grass, white stone, lavender shade, blue cliff, accent red, coat indigo) and both prints | the plates, the turnarounds, Art/Clues | 01-05 |
| `refs/Sunlit_Margin_Canonical_Reference.png` | The town in the Meadow Light paint: white houses on green terraces under the blue cliff (top), the Pillar terrace (bottom) | the repainted world layers (world_view.py) | 01, 04 |
| `refs/Unchecked_Page_Canonical_Reference.png` | The checked plan (warm, worn; red ring on a joint; ochre print) beside the Copyhouse's smooth copy (the same lines, bright, nothing else) | drawn in code; print = Art/Clues/thumb_large.png | 02 |
| `refs/Memory_Lamplit_Workshop_Reference.png` | The lamplit room of Ishia's memory: Atlas shelves, desk, a checked plan | Art/Prologue t1 planes, graded to lamplight | 03 |
| `refs/Pillar_Door_Thumbprints_Reference.png` | The two old prints (large, small) on the Pillar door frame, at close range | Art/Clues/thumb_{large,small}.png on Art/Textures/stone.png | 05 |
| `refs/Ochrebound_Existing_Logos.png` | The marks already in the game, unaltered | Art/Brand/* | **post only, never uploaded** |
| `plates/F01_Start_Copyhouse_Morning.png` | First frame of Film 01: from low in the meadow, the deep blue cliff rising on a diagonal, the white Copyhouse on top against cobalt, soot above its open shutter | the prologue's Copyhouse model re-rendered at a low camera (tools/blender/render_cine.py), painted by tools/art/paint.py; the cliff from the repainted far layer; sky from world_export.py | 01 |
| `plates/F02_Start_PaperMarket_NoticeBoard.png` | First frame of Film 02: the notice board in the white-stone market at morning, nobody in shot | the repainted world layers with focus and blue air per layer | 02 |
| `plates/F03_Start_TwoPages_MarketCounter.png` | First frame of Film 03: the two plans on the dyer's counter in clear daylight, under the red awning's shade | the page drawings on Poly Haven Weathered Planks (CC0), painted down | 03 |
| `plates/F04_Start_Copyhouse_Night_ThreeYearsAgo.png` | First frame of Film 04: **the same frame as Film 01** on a quiet moonlit night, stars, the shutter glowing, a few embers | as F01, graded to night | 04 |
| `plates/F05_Start_ClaudePillar_Door.png` | First frame of Film 05: the warm Milestone 1 Pillar's door on the green terrace, its plaque, lamp and the two prints exactly where the game places them | the repainted world layers + Art/Brand/claude_code_logo.png + Art/Clues | 05 |

**No end frames are uploaded.** In the reference-to-video mode an end frame would take one of the five image slots,
and the cuts between films are designed so that none is needed (Section 5).

---

## Section 4. Attachment manifests (do exactly this, five times)

**Pipeline:** Historical Milestone 1 reference-to-video pass (superseded by the shipped Old Quarter teaser).

**Settings for all five.** These were checked against fal's published input schema on 22 Nov. Three defaults must change.

| Field | Set to | Default |
|---|---|---|
| duration | **10** | auto |
| resolution | **480p** | 720p |
| aspect_ratio | **16:9** | auto |
| generate_audio | **off** (false). The sound is built in post from real recordings; the cost is the same either way. | on |
| task | reference | reference |
| output_format | mp4 | mp4 |
| draft | off | off |
| return_last_frame | off | off |
| seed, video_urls, audio_urls | leave empty | |

Upload the images **in the order listed**: the first uploaded is @Image1, the second @Image2, and so on. Then paste
the whole of the prompt file, from its first line to its last.

### Film 01: "One High Window"
1. @Image1: `plates/F01_Start_Copyhouse_Morning.png`
2. @Image2: `refs/Kai_Canonical_Reference.png`
3. @Image3: `refs/Pillar_Door_Thumbprints_Reference.png` (the two old prints on the sill)
4. @Image4: `refs/Ochrebound_Style_Master.png`

Paste `prompts/F01_prompt.txt`. Save the result as **Ochrebound_Cinematic_01.mp4**.

- **Highest risk:** Kai's close-up drifts away from his design (a generic anime boy).
- **Mitigation:** the sheet carries two large head studies, and the prompt names his coat, scarf and goggles. In the edit, shot 3 can be shortened to its best second and a half.

### Film 02: "No Print"
1. @Image1: `plates/F02_Start_PaperMarket_NoticeBoard.png`
2. @Image2: `refs/Ishia_Canonical_Reference.png`
3. @Image3: `refs/Unchecked_Page_Canonical_Reference.png`
4. @Image4: `refs/Ochrebound_Style_Master.png`

Paste `prompts/F02_prompt.txt`. Save as **Ochrebound_Cinematic_02.mp4**.

- **Highest risk:** invented lettering on the stamp or papers.
- **Mitigation:** the prompt forbids it twice. In post, the genuine stamp is tracked over the red mark, and any stray lettering is painted out.

### Film 03: "Her Mother's Print"
1. @Image1: `plates/F03_Start_TwoPages_MarketCounter.png`
2. @Image2: `refs/Ishia_Canonical_Reference.png`
3. @Image3: `refs/Memory_Lamplit_Workshop_Reference.png`
4. @Image4: `refs/Ochrebound_Style_Master.png`

Paste `prompts/F03_prompt.txt`. Save as **Ochrebound_Cinematic_03.mp4**.

- **Highest risk:** the model shows the mother (a face or a body) in the memory.
- **Mitigation:** the memory is staged overhead on the page, and the prompt says no adult may appear. If an adult does appear, the edit crops shot 2 to the hand and the knitting; the plate's resolution allows it.

### Film 04: "What Kai Carries"
1. @Image1: `plates/F04_Start_Copyhouse_Night_ThreeYearsAgo.png`
2. @Image2: `refs/Kai_Canonical_Reference.png`
3. @Image3: `refs/Ishia_Canonical_Reference.png`
4. @Image4: `refs/Ochrebound_Style_Master.png`

Paste `prompts/F04_prompt.txt`. Save as **Ochrebound_Cinematic_04.mp4**.

- **Highest risk:** this is the most complex film (a night memory, a carry, doors, a time cut). The model may put figures in the gate, make the boy close the doors himself, or turn the fire frightening.
- **Mitigation:** the prompt forbids any adult figure, says nobody is seen closing the doors, and keeps the fire inside the walls. If shot 3 comes out weak, the edit ends on shot 2's look back and the light fading; that cut alone carries the film.

### Film 05: "Two Prints"
1. @Image1: `plates/F05_Start_ClaudePillar_Door.png`
2. @Image2: `refs/Ishia_Canonical_Reference.png`
3. @Image3: `refs/Kai_Canonical_Reference.png`
4. @Image4: `refs/Pillar_Door_Thumbprints_Reference.png`
5. @Image5: `refs/Ochrebound_Style_Master.png`

Paste `prompts/F05_prompt.txt`. Save as **Ochrebound_Cinematic_05.mp4**.

- **Highest risk:** the model swaps the thumb sizes (Kai's thumb bigger than the large print), or distorts the logo on the plaque.
- **Mitigation:** the sizes are stated twice. The plaque is restored in post from `Art/Brand/claude_code_logo.png`; shots 1 and 3 are locked off, so the logo can be placed exactly.

When all five are done, upload Ochrebound_Cinematic_01.mp4 to Ochrebound_Cinematic_05.mp4 to a Google Drive folder and
send me its link.

---

## Section 5. Continuity, and Film 05 into the choice

- **One morning.** Films 01, 02, 03 and 05 are one bright morning under a cobalt sky. Film 04 is a moonlit night three years ago, then the same morning.
- **One look.** Meadow Light throughout. The only warm light is the memory's lamp in Film 03, the fire behind the shutter in Film 04, and the Pillar door in Film 05: warmth is where the family is.
- **One geography.** The Copyhouse sits screen right and up in every film. Every look toward it goes right: Ishia at the end of 02 and 03, Kai in 01 and 04. In 05 it stands small behind Kai.
- **One breeze.** It always blows right to left: the page in 01 and 02, the scarf, the grass, the embers.
- **The matched frames.**
  - Film 04 opens on the exact frame of Film 01, at night. Same building, same lens, three years apart.
  - Film 04's two looks back over the right shoulder are cut together.
  - Film 03's fingertip is matched across eleven years.
- **Wardrobe.**
  - **Ishia:** goggles on her head, curls tied with red ribbons, teal embroidered tunic, cream trousers, vermilion knitted scarf with a fringe, satchel.
  - **Kai:** goggles, deep-indigo coat with brass star badges, rust-red scarf, cream shirt and trousers, scroll tube.
  - **The coat:** floor-long on the night of the fire, cut down now.
- **The page.** Always one sheet, bright white, the same bridge with five hanging arches, no print.
- **Film 05 into the choice.** The last second of Film 05 is locked off and symmetrical: Ishia on the left, Kai on the right. That matches the select screen's order (Ishia first, then Kai). The game holds that frame, lays its paper wash over it (the dissolve the prologue already uses), and lifts the wash on the select scene. The two stand where the film left them, and the select screen's own question appears: "Who walks the Margin this morning?" (SelectSceneBuilder.cs:268). The chosen one stays in the warm light. Then "The Unchecked Page" plays and play begins, as now.
- **Edits I make in post.**
  - Trim to the beats.
  - Strip any generated audio.
  - Composite the stamp and the plaque.
  - Grade the five films to one paper tone and match grain.
  - Upscale from 480p to the game's resolution on this machine, with a quality check on faces.
  - Place them in the first-run flow, skippable like every cinematic (hold, or press twice).

## Section 6. Branding

- **Milestone 1 Pillar plaque (retired).** Appeared once on the warm Pillar in Film 05, exactly where the game places it (WorldBuilder: 1.5 m wide, centred over the door). The start plate carries the genuine mark. After generation, the plaque in every frame where it is visible is replaced with `Art/Brand/claude_code_logo.png`, tracked to the plaque. No generated version of a logo ships.
- **No other marks.** No other logo appears in the five films. The Codex and OpenCode Pillars are out of frame. Any mark the model invents is painted out.
- **The stamp.** `UNCHECKED · NO PRINT` is the town's own canon text. It is composited in post in the game's display face and colour (WorldBuilder: red 0.72/0.20/0.14, rotated 10 degrees).
- **The title.** "Ochrebound" never appears in a film. The title belongs to the game's own title screen, rendered by Unity, before Film 01.

## Section 7. Sound

Built in post from real recordings, sourced and checked the way the game's audio is (`audio/MANIFEST.json`). Low
cortisol throughout: breeze through long grass, larks, a soft open music bed, nothing sudden. Three motifs:

1. **The Copyhouse tone.** The wind across the open shutter: one hollow low note.
   - Film 01: first heard.
   - Film 03: faint under Ishia's look up.
   - Film 04: inside the far low hum of the fire.
   - Film 05: under everything, barely there, behind Kai.
2. **The print figure.** Four rising notes on a felt piano: the family.
   - Film 03: three notes, then nothing when the needles stop.
   - Film 05: all four notes, for the first time.
3. **The press.** Paper meeting a firm hand: the town's checking.
   - Film 02: the stamp's thump.
   - Film 03: the fingertip on the print.
   - Film 05: the absence of a press, because nobody touches the prints.

Under all three: a cello holding single soft notes, never a melody, and no percussion. Loudness and mix are checked with earshot before anything ships.

## Section 8. Files

```
cinematic/seedance/
  README.md                this package
  prompts/F01_prompt.txt … F05_prompt.txt   paste these, whole
  refs/    Ishia_Canonical_Reference.png, Kai_Canonical_Reference.png, Ochrebound_Style_Master.png,
           Sunlit_Margin_Canonical_Reference.png, Unchecked_Page_Canonical_Reference.png,
           Memory_Lamplit_Workshop_Reference.png, Pillar_Door_Thumbprints_Reference.png,
           Ochrebound_Existing_Logos.png (post only)
  plates/  F01_Start_Copyhouse_Morning.png, F02_Start_PaperMarket_NoticeBoard.png,
           F03_Start_TwoPages_MarketCounter.png, F04_Start_Copyhouse_Night_ThreeYearsAgo.png,
           F05_Start_ClaudePillar_Door.png
tools/cinematic/seedance_refs.py   rebuilds every image here
tools/cinematic/world_view.py      composes any view of the town from the game's painted layers
tools/blender/render_cine.py       renders a prologue set from any camera for the paint pipeline
tools/art/world_repaint.sh         repaints the town from its saved passes in a palette (Meadow Light)
```

On Windows this folder is `<repo-root>/cinematic/seedance`. Ready-to-upload copies, one folder per film with
the images numbered in upload order plus PROMPT.txt, SCRIPT.txt and SETTINGS.txt, are in
`<repo-root>/cinematic/seedance/UPLOAD_NOW/`. The full scripts are also in `scripts/`.
`refs/Sunlit_Margin_Canonical_Reference.png` is not uploaded: Films 01 and 04 no longer use it.

## Section 9. Five generations, in order

For each film, 01 to 05:

1. Open the historical Milestone 1 reference-to-video workflow (archived; superseded by the shipped Old Quarter teaser).
2. Set: duration **10**, resolution **480p**, aspect **16:9**, audio **off**.
3. Upload the images **in the order** given in Section 4.
4. Paste the film's prompt file, whole.
5. Generate, then download and name the file `Ochrebound_Cinematic_0N.mp4`.

Then put all five in one Drive folder and send me the link.
