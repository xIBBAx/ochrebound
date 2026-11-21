# Ochrebound: Cinematic Direction

This page covers how Ochrebound tells its story in motion:
- the film language;
- the two cinematic modes, and the one system that runs both;
- the 2.5D painting pipeline and the tools;
- what Milestone 1 builds, and what it does not.

Written 2026-11-20. Canon is [STORY.md](STORY.md). Where this page contradicts it, this page changes.

**How to read this page**
- `[S#]` is a web source I read on 2026-11-20. `[R#]` is a file in this repository. `[L#]` was verified
  locally. All three are listed in [§7](#7-sources).
- Untagged prose in a rule, standard or direction is **my recommendation**, not a sourced fact.
- **UNVERIFIED** marks a claim I could not confirm.

---

## Milestone 1, as built (21 Nov, WS6)

This page was written as research and direction; this section records what Milestone 1 actually ships and how it is
verified. Where the sections below describe more (Mode A scenes, leaf stacks, mixer snapshots), that is the plan for
later chapters.

**The way in.** Title (the name over the cast standing in shade; any key) → Character Select (with the Atelier beside
the chosen character if wanted) → "The Unchecked Page" → play, with no load and no cut between the opening and play.
`Core.Cinema.GameFlow` holds the order (EditMode test: nothing can be chosen on the title, the Atelier closes before
setting off, the opening ends in play).

**"The Unchecked Page"** (§3.7.1, retitled: the smooth page is the unchecked page, the paper with no thumbprint that
the notice board's stamp names). 10.0 s. The frame rests 9 m above the street on the cliffs and the Copyhouse's dark
window; the title sets quietly over the still frame (0.8-2.8 s); a gust takes a smooth page from the window at 2.4 s
and carries it downwind across the frame; from 3.4 s the shot comes down 9 m and right 1.2 m, widening back to the play
lens (eased trapezoid, measured peak 2.28 m/s), and arrives at 8.8 s with zero velocity on the gameplay camera's own
pose; light and sound come up with the morning (0.3 s of silence, a held breath before the gust). Reduced Motion never
travels: the frame holds, a paper wash covers the change and lifts on the street. Sound captions: "[wind rises]".
Everything is a pure function of cinematic time (`Core.Cinema.UncheckedPage`).

**CinematicDirector** (`Game.Cinema`): one `CinematicSession` clock drives a Timeline (`Cinematics/UncheckedPage.playable`,
Manual update: title and page activation) and the scene's pose; a dedicated Cinemachine camera (CM_Opening) carries the
shot, and at handback the Brain cuts to CM_Gameplay_Wide between two identical frames. Controls are taken through the
`PlayerInput2D` lock set from the first frame and returned after the handback settles, with a 150 ms quarantine;
interaction is refused while any lock is held. Skip: hold 1.0 s or press twice within 3 s (Esc, Enter, Backspace; Start,
Select, East), never jump or move; the hint appears only after input. Captions use `CaptionLayout` (<= 40 characters,
<= 2 lines) on a plate (#F4ECDD on #1E1410, > 15:1). Any scene implements `ICinematicScene` (Length, captions, Begin,
Pose(t), HandBack).

**Verified without recording anything:**
- EditMode (`CinemaTests`, 7): skip gesture timing edges; pause freezes clock and skip; a skip lands on the
  played-through end time and hands back once; start and arrival poses exact, zero velocity at both ends, peak speed as
  planned; Reduced never travels and changes framing only under full paper; page, title, light and sound beats; caption
  limits, reading rate and plate contrast; the flow order.
- PlayMode (`OpeningTests`, 3, in the real Sunlit Margin at a fixed 1/60 s step): input locked every frame; the body does
  not move; the last frame is the gameplay frame (position < 2 cm, lens exact); the page leaves a window inside the view;
  controls and sound return; holding skip lands on the same end state within the hold; without the flow there is no
  opening. The camera path is written to `Logs/opening_path.json`.
- `tools/qa/opening_check.py`: along that path, no painted layer shows a cut edge at 4:3, 16:9 or 21:9. Its first run
  found 18 mid-layer tiles that had been rendered but never painted since WS1 (one of three paint workers had died):
  they were painted and the world re-exported.

---

## 0. Decisions

1. **Two modes, one system.** Mode A: fully animated in-engine sequences with the real characters,
   movement model, lights and level. Mode B: 2.5D illustrated tableaux of five to nine painted leaves.
   Both run through one `CinematicDirector`, one parallax function, one paper texture and one wind.
2. **The runtime rig is orthographic, with exact parallax math.** One formula places Stage 0's far layers
   and every tableau leaf, and reproduces a perspective dolly exactly (§3.5.2). Play flows into a painting
   and back with nothing swapped.
3. **The animatic is locked to audio before final paint.** This follows the documented Injustice 2 endings
   pipeline (sketches, an animatic for timing and camera, final colour art, then layered parallax with VFX)
   [S2][S5], with Timeline in place of After Effects.
4. **Everything that moves is deterministic:** a pure function of cinematic time, or a fixed-step
   simulation from a recorded state. Two captures give the same frames.
5. **Noor and Idris are never shown.** They "are present only through their handwriting, their tools, the
   knitted scarf, the cut-down coat, and the thumbprints on the oldest bridges" [R1]. Folios are staged
   through pages and objects, and read by the kid who found them.
6. **Every transition has a cause in the world**: ink, light, a page, the wind, attention. Hard cuts are
   kept for motivated shock.
7. **Audio uses the Unity Audio Mixer, not FMOD** (§3.6.2).
8. **Real time in the engine.** Pre-rendered video only if a sequence cannot hold 60 fps, with one render
   per motion variant.
9. **Accessibility is built in:** captions settable before the first sound, ≥ 46 px at 1080p, plate never
   below 70% (worst case 5.7:1); Cinematic motion Full / Reduced / Still; hold or press-twice skip;
   pause; replay.
10. **Milestone 1 ships** this document, the `CinematicDirector` core, and optionally one 10-second
    prologue tableau: the Stage 0 level plus three leaves.

---

## 1. Baseline: what the repository has today

- **Editor:** 6000.3.28f1 [R6].
- **Packages installed** [R4]:
  - `2d.sprite` 1.0.0, `2d.spriteshape` 13.0.0, `inputsystem` 1.20.1, URP 17.3.0, `test-framework` 1.6.0,
    `ugui` 2.0.0, plus built-in modules.
  - Shader Graph 17.3.0 is present as a URP dependency [R5].
  - **Timeline, Cinemachine, the 2D PSD Importer, 2D Animation and Addressables are not installed**
    [R4][R5].
- **Assemblies** [R6]:
  - `Ochrebound.Core` (`noEngineReferences: true`);
  - `Ochrebound.Game` (Core, Input System, URP, URP 2D, SRP Core);
  - `Ochrebound.Editor`;
  - `Ochrebound.Tests.EditMode` (Core, Game).
- **Movement:** `MovementModel` steps at 120 Hz, and the visual is interpolated between steps [R6].
- **Input and capture** [R6]:
  - `PlayerInput2D` accepts an `IScript` in place of live input.
  - `CaptureDriver` replays scripts at a locked 60 fps, writing every frame and its telemetry.
- **Wind:** `WindField` is a "pure function of (position, time, wakes): deterministic at any frame rate".
  Its `StrengthScale` is commented "accessibility: reduce background motion" [R6].
- **Camera:** `FollowCamera` (look-ahead with SmoothDamp). The test room camera is orthographic, size 3.4,
  at z = −10 [R6].
- **Art** [R6]:
  - Characters are packed at 256 px per metre.
  - `paper.png` is described as "cotton-rag paper grain for the world-space paper layer", but it is
    currently drawn as a tiled background sprite.
  - Ink is `#2a1c17`.
- **Missing file:** the README links to `AGENTS.md`, which does not exist yet [R6].

**What the numbers imply** (my arithmetic). Size 3.4 shows 6.8 m of height.

| Resolution | Screen px per metre | 256 px/m art draws at |
|---|---|---|
| 1080p | 158.8 | 0.62 texels per px |
| 1440p | 211.8 | 0.83 texels per px |
| 2160p | 317.6 | upscaled 1.24× |

This page therefore targets 1080p and 1440p. 4K would need denser art across the whole game.

### 1.1 Packages to add

| Package | Pin | Evidence | When |
|---|---|---|---|
| `com.unity.timeline` | **1.8.13** | 6.3 Released list: 1.8 [S21]; top changelog entry, 2026-08-11 [S15]; bundled with the editor [L1]; requires 6000.0+ and pulls in the director, animation, particle and audio modules [L2] | M1 |
| `com.unity.cinemachine` | **3.1.7** | Released list: 3.1 [S21]; dated 2026-06-08 [S9]; "2022.3 LTS and later" [S10]. **The editor bundles 2.10.7** [L1], and 3.x has "many breaking changes" from 2.x [S10] | M1 |
| `com.unity.splines` | **2.9.1** | Cinemachine 3.1.7 requires Splines ≥ 2.0.0 and enables extra support from 2.4.0 [L2]; the editor bundles 2.9.1 [L1]; Released list: 2.9 [S21] | M1, pinned explicitly |
| `com.unity.2d.psdimporter` | **12.0.2** | Released list: 12.0 [S21]; requires 6000.3; depends on `2d.common` 12.0.3, `2d.sprite`, `2d.tilemap` [L2]; bundled [L1] | First Mode B tableau |
| `com.unity.2d.animation` | **13.0.6** | Released list: 13.0 [S21]; requires 6000.3 [L2]; needed for the PSD Importer's "Use as Rig" [S24] | First micro-rigged actor |
| `com.unity.recorder` | 5.1.7 | Released list: 5.1 [S21]; bundled [L1] | Optional (`CaptureDriver` covers M1) |
| `com.unity.addressables` | decide at M2 | Released list: **4.2** [S21], latest 4.2.0 [S28][L2]; but the editor bundles **2.10.3** [L1] | M2, after an import test |

**M1 manifest additions:**

```json
"com.unity.timeline": "1.8.13",
"com.unity.cinemachine": "3.1.7",
"com.unity.splines": "2.9.1",
```

**Installing Cinemachine.** Edit the manifest, or use "Add package by name" with the version. Picking
Cinemachine from the Package Manager list installs 2.10.7 on this editor [L1].

**Assembly references**
- `Ochrebound.Game` adds `Unity.Timeline` and `Unity.Cinemachine`. Both names were checked in the published
  packages [L2]. The namespace is `Unity.Cinemachine` [S11].
- `Ochrebound.Editor` adds `Unity.Timeline.Editor`, but only when clip editors are written.
- `Ochrebound.Core` stays engine-free.
- Cinemachine's Timeline track compiles only when Timeline 1.5.0 or later is present [L2].
- TextMeshPro ships inside `com.unity.ugui` on this editor [L1], so captions need no new package.

---

## 2. What we studied, and what we take

### 2.1 Injustice 2 animated endings: the method, not the look

**What I could not see.** I cannot watch video. The link is a third-party upload titled "Injustice 2:
SubZero Story Mode" (oEmbed metadata only) [S1]. I have not seen 03:04–04:10 and describe no frames. CBR
summarises the ending's story, not its presentation [S7]. Mike Howie's ArtStation page returned HTTP 403
every time, so nothing from it is used [S3].

**What the written sources say**
- **Atomhawk** [S2]. The page says the work was "Based on scripts and initial direction provided by
  the NetherRealm team". The steps:
  1. "our concept artists created sketches that informed our animation teams' animatics, helping to
     establish key elements such as timings, camera movements and any additional effects";
  2. "The animatics were then passed back to the artists to create final colour artwork";
  3. "the full animation was produced in After Effects, complete with 3D parallex [sic] and VFX".

  This covered "almost forty" characters. The page says "animated character endings", never "arcade".
- **Cosmic Book News** (31 Aug 2017) quotes Creative Lead Dan Gilmore: "The animated endings were a great
  opportunity for the animation and concept art teams to work together". It adds that sequences were made
  "in After Effects using 3D parallax and VFX" [S5].
- **Lo Spazio Bianco** reports concept art "created in Photoshop" and endings animated in After Effects,
  with no further pipeline detail [S4].
- **Atomhawk's Mortal Kombat 11 page** says it built on "the techniques we had developed whilst working with
  NetherRealm on Injustice 2" [S6].

**What we take:** the order of work (script, sketches, an animatic that fixes timing, camera and effects,
final paint made to it, then a layered parallax camera with composited effects). **What we change:**
compositing happens live in Unity, leaves obey our density and determinism rules, and the idiom is ours.

### 2.2 Other references (method only)

- **Ori:** Gennadiy Korol describes a "full HD 2.5D 'painting comes to life'" game with "insane levels of
  parallaxing" at 60 fps, and Moon's "own animation and cinematic framework" for in-engine cutscenes [S50].
- **Hollow Knight:** layered "2D assets inside a 3D environment" [S52, via R2].
- **Cuphead:** holds 24 fps drawings inside 60 fps gameplay [S53, via R2].
- **Rayman Legends (UbiArt):** used a sequence editor for cutscenes [S54, secondary].
- **OpenToonz:** can "move the camera automatically generating a multiplane effect" [S55].

---

## 3. The seven pillars

### 3.1 Cinematic language and emotional intent

Sequences are short films inside a living illuminated manuscript. Each asks one dramatic question and ends
when it is answered.

- **No slides.**
  - Every Mode B shot has at least five leaves and at least one source of motion in the world: wind, light,
    a hand-drawn accent, or breath.
  - A camera move over a world where nothing moves is a Ken Burns pan, and it fails review.
- **Earned stillness.**
  - Hold at least 1.0 s before a reveal.
  - After an emotional line, wait at least 2.0 s before the next sound event.
  - Final images hold 6–8 s.
- **Silence is a stem.**
  - The score has written rests.
  - At the key beat, ambience falls to room tone.
- **Deep foreground.** Depth comes from things in the world crossing the lens: shoulders, hands, coat hems,
  lantern strings, vellum sails, press levers, type bars. Each one is its own leaf, painted at the density
  it needs (§3.5.3).
- **Continuity.**
  - Screen direction, eyelines and light direction hold across cuts.
  - The wind never reverses inside a scene. It blows toward +x [R6].
- **Restraint.**
  - One camera idea per shot.
  - Every light has a visible source.
  - Cut a beat before the audience asks.
- **Acting comes from the movement briefs** [R1].
  - Ishia leads with her head and hands, and her scarf runs a beat behind.
  - Kai settles his weight first, and his coat swings slower than he does.
  - No speeches.
- **Narration.**
  - Text comes first, and voice-over is optional.
  - A folio is read by the kid who found it.

**Three clocks, three markers.** Bordwell notes that markers such as colour keep crosscut phases distinct
[R2].

| Clock [R1] | Light | Camera | Paper |
|---|---|---|---|
| The Town | Sunlit ochre, long shadows | Wide, lateral, unhurried | Warm vellum, fully lit |
| The Desk | Lamp amber, one key light | Close, hands and faces, mostly locked off | Vellum lit from behind |
| The Last Hour | Archival sepia; only firelight saturated | The stillest in the game | Aged folio, torn edges, fibres |

### 3.2 Mode A or Mode B

**Mode A** is present tense. It uses bodies and cause and effect: the real character atlases,
`ScarfRibbon` cloth, the movement model driven by scripted input, and the real level and lights.

**Mode B** is memory, compressed time, scale and myth, built from painted leaves on the parallax rig with
selective motion.

| Question | If yes |
|---|---|
| Is it happening now, to people we see moving? | A |
| Does body language carry the meaning? | A |
| Must it flow into or out of play without a seam? | A, or B on the shared rig |
| Is it the Last Hour, or years ago? | B |
| Does it compress hours, days or seasons? | B |
| Is the subject a place's scale or the shape of the worlds? | B |
| Would showing it literally break canon? | B, staged through objects |

**Canon constraints** [R1]
- **The parents are never on screen.** If a hand of theirs is ever needed, that is a canon change, made in
  STORY.md first.
- **The far end stays unnamed.** "That screen is yours", and "the story never states this outright until
  late in the game". No cinematic before Chapter 11 shows or names it.
- **Only writing crosses a Seam.** Nothing with weight is ever seen passing through one.
- **No magic progress.** "Every upgrade in town is made by named people doing visible work". Town
  time-lapses are *work-lapses*.
- **Nothing glows.** "Nothing in the Margin glows or levels up". The Copyhouse stays "the only unlit
  building" until Chapter 11.
- **The thumbprint is "The single motif that carries the whole game."** So the thumb-cut (§4) is used
  exactly three times.

#### 3.2.1 The whole arc, scene by scene

Every row below is a STORY.md scene, listed under its chapter name.

| # | Scene | Mode | Why | Camera | Leaves, staging | In / out | Audio | Beat |
|---|---|---|---|---|---|---|---|---|
| P1 | **Prologue: The Sunlit Margin**: "A smooth page drifts down from the Copyhouse" | B into play (optional in M1) | Threat without a word | Ortho pedestal 9 m; dolly 0.94→1.00 | Stage 0 leaves, lantern occluder, mist, page flipbook | Ink-wash / continuous track | Room tone, gust breath | Capable, wary |
| P2 | Prologue: notice board, `UNCHECKED · NO PRINT`, three Pillars | Play | M1 shows story "the way the place would" | Gameplay | Environmental | n/a | Gameplay | Discovery |
| 1.1 | **Chapter 1: The Desk wakes**: Ishia chases Comma into the Presshouse cellar | A from play | Physical; she touches before reading | Gameplay hands to a Position Composer shot | Cellar, stair-rail occluder, Comma | Continuous / lamp match | Cellar tone, Seam draught | Curiosity |
| 1.2 | Kai finds his father's handwriting on the Desk's frame | A | Recognition | Close, locked; one lateral move | Frame insert; Kai's hand as occluder | Focus pull / held | Silence | Grief, unspoken |
| 1.3 | They type. Something answers | A | The inciting event, in two bodies | Locked two-shot; ≤ 3% dolly | Type bars, inked vellum, Seam light | Held / lamp match | Type bars (captioned); score after the reply | Wonder |
| 1.4 | Proposed epilogue: the Binding; only writing crosses | B | Rules 1–2 as an image | Truck along the spine | Atlas pages, thread, travelling line | Vellum turn / ink-wash | Theme only | Scale (needs sign-off) |
| 2.1 | **Chapters 2–4: Things that hold weight**: openings | B | Orientation | New move each chapter | Title written by the world: notice, chalk, log | From paper / track | Place tone | Arrival |
| 2.2 | Hesper checks the bridge-load calculation; printed and built | A | Rule 3 with hands | Wide; one chalk insert | Bridge, planks, crew | Play / air pass | Plank taps (captioned) | Trust |
| 2.3 | Orrin's notice-board index | A | Resistance in his body | Over the press | Lever, pegged notices | Lamp match / cut | Press thunk | Grudging respect |
| 2.4 | Saba's watering schedule, measured | A | Numbers persuade | Static wide | Glazing-bar gobo | Focus pull / play | Water, glass | She comes round |
| 2.5 | Stage 0→1, 1→2: bridge crew, lift worker, better lamp | B work-lapse | Compressed time | Locked wide; days as light | Both stage states, micro-rigged crew | Ink-wash / track | Montage, score | Pride |
| 2.6 | Folio: "We sealed the shutters. It is still copying." | B folio | The parents' last words on paper | Absolutely still | Chains, shutters, paper still coming | Vellum turn / ink-wash | Room tone, one paper sound | Dread |
| 5.1 | **Chapter 5: The smooth page**: "in Noor's hand, dated after the fire" | A | Hope is physical | Hands, then face | Page insert | Play / held | Room tone | Hope |
| 5.2 | The kids fight for real | A | Body language is the scene | One widening two-shot; Kai's coat hem in front | Workroom | Held / cut to silence | No score; −6 dB | Rupture |
| 5.3 | They check it; the crossed-out line | A with insert | Method and clue | Macro on the line | Page at 2–3× density | Focus pull / held | Silence | Unease |
| 5.4 | Proof-Seals; the second Pillar tunes | A | Ritual, mastery | Locked; **thumb-cut 1** | Seal, Pillar | Thumb-cut / play | The oath, no music | Earned |
| 6.1 | **Chapters 6–9: The second channel and the third**: the Codex Pillar opens | A | Mechanical, present | Low lateral | Pillar, mark per [brands-and-legal.md](research/brands-and-legal.md) | Play / play | Shutter ticks | New channel |
| 6.2 | OpenCode opens; Noor's note "the only kind of copy worth making" | A plus insert | Readable source | Wide, then Atlas insert | Noor's Atlas note | Lamp match / ink-wash | Room tone | Understanding |
| 6.3 | Orrin starts to help | A | Turn shown in action | Tool before words | Press room | Held / play | No score | Thaw |
| 6.4 | Stage 3: the town writes its own small tools | B work-lapse | Compressed time | Lateral truck (not 2.5's move) | Workshops, named workers | Ink-wash / track | Score | Momentum |
| 6.5 | Folio: arguing about whether to tell the kids | B folio | Conflict without faces | Truck following the margins | Two hands alternating, crossings-out | Vellum turn / ink-wash | Read aloud, no score | Love as argument |
| 6.6 | Folio: Idris measuring smooth paper per hour | B folio | Time as arithmetic | Pedestal down the figures; light crosses the page | Ledger, tallies, tools | Vellum turn / lamp match | Room tone | Cold dread |
| 6.7 | Folio: Noor writes a line three times, crosses out two | B folio | Withholding | Macro; focus pull; third line stays soft | One page | Focus pull / ink-wash | Silence | Open question |
| 10.1 | **Chapter 10: The Gloss**: the whole town builds it | B montage | Many hands | 3–5 tableaux, each a different idea | Brass, paper, named townspeople | Ink-wash / held | Score | Community |
| 10.2 | Orrin presses the first thumbprint | A | His arc pays off | Locked, no move; **thumb-cut 2** | Draft, his inked hands | Held / thumb-cut | The oath, no music | Redemption |
| 10.3 | Stage 4, made by the town's own hands | B into play | Scale | Longest continuous track in the game | Stage 4 level | Ink-wash / track | Score into ambience | Arrival |
| 11.1 | **Chapter 11: The Copyhouse**: the town opens it | B then A | Scale, then bodies | Low wide on the chains | Façade | Lamp match / play | Wind, chains | Threshold |
| 11.2 | Taking it apart, the Gloss checking every page | Play with A beats | Work | Gameplay | Interiors | n/a | Gameplay | Control returns |
| 11.3 | At its centre, the original Atlas pages | A | Discovery | Slow approach; hanging copy rolls in front | Core | Play / vellum turn | Tone to silence | The source |
| 11.4 | First folio: "Is anyone there? …" and the answer below it | B folio | "The line that started everything" | Stillest folio; light through vellum; ink in stroke order | One vellum page | Vellum turn / held | Silence | Origin |
| R1 | **The last hour (the reveal)**: copying through the Seam | B | Seam revelation | Pull back along the paper flood | Paper torrent, Seam light | Ink-wash / hard cut | Paper roar, cut | Truth |
| R2 | The parents burn the copy rolls; the kids are sent out; Kai carries Ishia | B | Kai's guarded memory | Kai's eye level; parents unseen | Flash-safe gouache fire, doorway, the kids | Hard cut / ink-wash | Fire, then silence | What he hid |
| R3 | "Finish the Gloss. It was always yours." | A | Understood now | Close two-shot | The Chapter 5 page | Lamp match / held | Silence | Inheritance |
| R4 | The final image: the plan, two old prints ("one large and one small") and two new ones | A into B still | Hands press, then the plan | **Thumb-cut 3**; still 6–8 s | Plan insert | Thumb-cut / held | Room tone | "Nobody comes back." |
| E1 | **Ending: whatever you learn, you lend**: the plan crosses back through the Seam | B | 1.4, reversed | 1.4's rig, running the other way | Binding, the plan as text | Vellum turn / E2 | Theme resolved | Reciprocity |
| E2 | Ishia types the oath, the last line on the player's screen | A, then text | The words carry it | Locked; frame gives way to text | Desk, then the oath alone | Held / credits | Type bars; no score | "To the world, for the world." |
| E3 | Credits | n/a | n/a | n/a | Required attribution lines | n/a | Score | n/a |
| E4 | "A new scaffold is going up in the last shot." | A | The town keeps building | Locked wide, day into lamplight | Named workers, Hesper, the lamplighter | Credits / end | Living ambience | Continuation |

#### 3.2.2 Anchor scenes: blocking notes

These are staging notes, not canon. Each scene is blocked differently.

- **1.3 (A).**
  - Shoulder-height lock-off, with Comma already asleep on the Desk's vellum, "the most important page in
    the room" [R1].
  - The only camera move is a 3% dolly while the reply inks.
  - Ishia leans in first. Kai looks at the frame, then at her, then at the reply.
  - The score enters only after the first reply line.
- **5.2 (A).**
  - No cutting on lines. One two-shot widens as they separate.
  - Kai's coat hem crosses the foreground as he turns away. Ishia's scarf keeps moving after she stops.
  - No music. Ambience drops 6 dB and recovers only when one of them moves toward the page.
- **10.2 (A).**
  - No camera movement.
  - Orrin traces where every line came from, longer than is comfortable.
  - He presses, then speaks the oath's only words [R1] in room tone.
- **E4 (A).**
  - Locked wide. Hesper taps the new planks and chalks the true ones [R1]. The lamplighter arrives on time.
  - Nobody looks at the camera. The shot ends before the scaffold is finished.
- **11.4 (B).**
  - One vellum page with the Seam's hairline light behind it, so the light comes *through* the paper.
  - The ink appears in writing order.
  - How the answer is drawn waits for canon (§6).
- **R4 (A into B).**
  - Two hands press at insert density.
  - The last thumb-cut lands on the whole plan.
  - Only the light changes, from lamp to morning, for 6–8 s.

### 3.3 One system for both

#### 3.3.1 Transition language

Each transition is a cause, an action and a change. A shaped wipe with no cause never passes.

| Transition | Cause in the world | Built as | Use | Never |
|---|---|---|---|---|
| **Lamp match** | Light in shot A becomes light in shot B | A cut matching shape, position and colour within 2% of frame | Desk ↔ memory | Without a source |
| **Ink-wash** | Ink spreading in wet paper | Per-leaf reveal threshold driven by the world-space grain and an ink-bloom mask | Into and out of memory, paper ↔ painting | Under 0.5 s or over 1.5 s |
| **Focus pull** | Attention moves | Mip-bias focus (§3.5.6) | Inserts, clues | Twice in one shot |
| **Vellum turn** | A page turning | A page leaf with thickness, curl, transmitted light and a cast shadow | Atlas and folios only | As a generic wipe |
| **Continuous track** | The camera keeps going | Same rig both sides; tableau-only leaves enter or leave behind an occluder | Play ↔ tableau | Without shared geography |
| **Air pass** | A gust | A real `WindField` gust, timed by `GustSolver` | Town | Indoors |
| **Thumb-cut** | A thumbprint | Match cut on the whorl | 5.4, 10.2, R4 only | Anywhere else |
| **Hard cut** | Shock | A cut on a sound change | R1→R2, a few Mode A beats | As a default |

Dissolves run in each leaf's own shader. Full Screen Pass support under the URP 2D Renderer is
**UNVERIFIED**: the 6.3 page does not mention the 2D Renderer [S62].

#### 3.3.2 CinematicDirector architecture

```
 CinematicAsset (TimelineAsset + CinematicDefinition)
        │
        ▼
 CinematicDirector (Game) ── owns PlayableDirector (Manual), advances CinematicClock, evaluates
        ├─► CinemachineBrain / CinemachineCameras (zero damping)
        ├─► ParallaxRig ─► TableauLeaf[]        (Core.ParallaxMath)
        ├─► CaptionPresenter (uGUI + TMP)       (Core.CaptionLayout, Contrast)
        ├─► CinematicAudio (PlayScheduled, mixer snapshots)
        ├─► WindService (cinematic time source)
        └─► PlayerInput2D.Script (input lock, scripted acting)
 Core state: CinematicSession, SkipGesture, MotionDamper, GustSolver, TexelBudget, HandbackPlan
 Editor: TableauImporter, CinematicValidator, CinematicCapture
```

| Assembly | Type | Responsibility | EditMode tests |
|---|---|---|---|
| Core | `CinematicDefinition` | Data: id, mode, duration, skippable, unlock flag, motion variants, budget | Round-trip |
| Core | `CinematicSession` | Idle → Preparing → Ready → Entering → Playing → Exiting → Handback → Done; pause, skip, replay | Handback reached exactly once; skip state = played-through state; replay writes nothing |
| Core | `CinematicClock` | Cinematic time; frame-locked capture mode; drift correction toward audio | Monotonic; slew ≤ 0.5 ms per frame; capture gives n/60 |
| Core | `SkipGesture` | Hold for 1.0 s, or press twice within 3 s | Timing edges |
| Core | `CaptionLayout`, `Contrast` | Lines ≤ 40 characters, ≤ 2 lines; reading rate; WCAG ratio | Black on white = 21:1; layout cases |
| Core | `ParallaxMath`, `MotionDamper` | Placement, magnification, lens-cross, texel ratio; Reduced and Still transforms | Ortho = perspective; hero poses kept |
| Core | `GustSolver` | Wind time offset that lands a gust on a beat | Within 1 ms |
| Core | `TexelBudget`, `HandbackPlan` | Leaf bytes; player and camera continuity, input quarantine | Sizes; continuity |
| Game | `CinematicDirector` | Runs sessions, evaluates the graph, locks input, hands back | Later PlayMode smoke test |
| Game | Tracks and markers | `CaptionTrack`, `WindTrack`, `MixTrack`, `LightCueTrack`, `RevealTrack`; `HandbackMarker`, `InputUnlockMarker`, `LedgerMarker`, `SoundCaptionMarker` | n/a |
| Game | `ParallaxRig`, `TableauLeaf`, `WindTexture` | Place leaves in `LateUpdate`; a 64×1 wind texture each frame for shaders | n/a |
| Game | `CaptionPresenter`, `CinematicAudio`, `TableauStreamer` | Captions; stem scheduling; Addressables from M2 (nothing in M1) | n/a |
| Editor | `TableauImporter` | Turns PSD output into leaves: sorting layer and p from the name (e.g. `L3_mid__p1.00`), materials, budget report | n/a |
| Editor | `CinematicValidator`, `CinematicCapture` | §5 checks; adds `-ochre-cinematic NAME -ochre-motion Full\|Reduced\|Still` to `CaptureDriver` | Batch mode |

**Timeline building blocks**
- Tracks follow Timeline's model. A track is "A PlayableAsset representing a track inside a timeline", and
  can override `CreateTrackMixer` [S17].
- `TrackClipTypeAttribute` and `TrackBindingTypeAttribute` declare a track's clips and its binding. Markers
  use `Marker`, `SignalEmitter` and `SignalReceiver` [S18].
- Timeline's samples include a subtitle Text track, and a track that sets and restores a global value [S16].
  `CaptionTrack` and `WindTrack` follow those two patterns.

```csharp
namespace Ochrebound.Core.Cinematics
{
    public enum MotionProfile { Full, Reduced, Still }
    public static class ParallaxMath   // p: 1 focal plane, <1 behind, >1 in front; zoom: dolly Z
    {
        public static float Scale(float p, float zoom) => 1f / (zoom - p * (zoom - 1f));
        public static Vec2 Place(Vec2 painted, float p, Vec2 cam, float zoom);  // cam + s*(painted - p*cam)
        public static float Magnification(float p, float zoom) => zoom * Scale(p, zoom);
        public static float LensCrossZoom(float p) => p / (p - 1f);              // p > 1
        public static float TexelRatio(float screenPxPerM, float paintedPxPerM, float m)
            => screenPxPerM * m / paintedPxPerM;                                // must stay <= 1
    }
}
```

**Clock and determinism**
- **Visuals are evaluated, not integrated.** In Manual mode "You need to manually call
  PlayableGraph.Evaluate with your own deltaTime" [S19], and `PlayableDirector.Evaluate` evaluates "at
  PlayableDirector.time" [S20]. The director sets that time from the clock every frame.
- **Cameras are authored, not damped.** Zero damping; motion is keyed or rides a Spline Dolly, positioned
  by knot, distance or a 0–1 value [S14]. When Timeline drives Cinemachine, "it overrides the
  priority-based decisions made by the Cinemachine Brain", and overlapping clips blend [S8].
- **Wind** takes its time from the cinematic clock; `WindField` is already a pure function [R6].
- **Bodies and cloth.** Mode A characters act through scripted `MoveInput` at 120 Hz, as `CaptureDriver`
  does [R6]. Cloth steps at the fixed rate from a recorded start state, step count taken from the clock.
- **Audio is the reference.** The clock slews toward the audio position by ≤ 0.5 ms per frame; capture
  mode is frame-locked. Unity's `DSPClock` mode exists "for graphs that need to be synchronized with
  Audio" [S19], but visuals do not sample it until its step size is measured on the target machine
  (**UNVERIFIED**).

**Input lock and handback**
- **Entering:** `PlayerInput2D.Script` is set to neutral input, or the acting script in Mode A. Jump only
  latches when no script is set [R6], so presses during a cinematic never leak into play.
- **At `HandbackMarker`:** `Teleport` the body to the plan's pose and velocity, clear the script, and
  quarantine held directions for 150 ms. Skip is never bound to jump or move.
- **Camera:** `FollowCamera` drives a gameplay `CinemachineCamera`; the last shot eases back to it with the
  clip's "Ease In Duration and Ease Out Duration" [S8]. The last authored pose *is* the gameplay pose.

**Audio stems:** ambience, score, voice or narration, diegetic SFX, and a silence lane.
- `CinematicAudio` schedules stems with `AudioSource.PlayScheduled`, "slightly in the future
  (~100-200ms)", which is "independent of the frame rate" [S36]; streamed clips get a 1 s lead, as in the
  docs' example [S36].
- Ducking and silence are mixer snapshots, which capture "Volume, Pitch, Send level, Wet mix level, Effect
  parameters" and "you can transition between them at runtime" [S34]. Duck Volume side-chains from Sends
  [S35].
- Timeline Audio Tracks are for animatic preview only. Pause freezes the clock and reschedules on resume.

**Captions** (GAG [S41]–[S47])
- Settings come "before any sound is played" [S41].
- ≥ **46 px at 1080p** (61 px at 1440p), mixed case, **≤ 40 characters per line, 2 lines**, on a plate,
  never over UI [S46]. Size 100–200%.
- Newsreader 16pt (the Text role, chosen in WS5 by measurement), with Atkinson Hyperlegible Next as the "Legible text" option [R2].
- Speakers get a name and an ink glyph, never colour alone ("Provide a visual indication of who is
  currently speaking" [S41]). Sound captions sit in brackets on their own toggle [S41]. Folio handwriting
  also gets a typeset transcription.
- **Plate contrast** uses WCAG relative luminance and (L1 + 0.05)/(L2 + 0.05) [S48]. Text `#F4ECDD` on
  plate `#1E1410` is **15.4:1** solid. Over pure white the plate needs ≥ 63.2% opacity for 4.5:1 (my
  calculation), so the slider floors at **70% (5.7:1)**.
- Reading rate ≤ 15 characters per second (recommendation; the guideline asks for an age-appropriate rate
  [S41]).

| Setting | Values | Basis |
|---|---|---|
| Captions, sound captions, speaker labels | On or off (captions on by default) | [S41] |
| Size, plate opacity, legible font | 100–200%; 70–100%; Newsreader or Atkinson | [S46]; contrast calculation |
| Cinematic motion | Full / Reduced / Still | Background movement [S44]; sudden movement [S45] |
| Background motion | 0–100%, driving `WindField.StrengthScale` | [S44][R6] |
| Skip method | Hold 1.0 s / press twice / Pause → Skip | Holding alternatives [S42]; bypass option [S41] |
| Flash safety | Always on; authored under the threshold | ≤ 3 flashes per second over ≥ 25% of screen [S47] |

**Reduced Motion keeps the composition.** Every shot declares its *hero poses*: the keyframed compositions
that matter.

- **Reduced:** moves of half a frame or less compress parallax around the nearest hero pose,
  p′ = 1 + (p − 1)·0.35, which leaves that pose identical (offset is zero at the anchor). Dolly ≤ 1.03.
  Longer travels become an ink-wash between hero poses, because compressing them would push far leaves out
  of composition. Lens-crossers are hidden.
- **Still:** no camera motion; moves become dissolves or cuts.
- **Both:** story accents such as the drifting page keep their timing; wind follows Background motion.

**Skip and replay**
- **Latency** ≤ **100 ms** from commit to the first post-skip frame. A skip evaluates the end state,
  applies every marker's side effects in order, keeps ambience, and fades the score over 250 ms. The skip
  ring appears only after an input.
- **Replay:** found folios are bound back into the Unfinished Atlas, the replay gallery ("Allow all
  narrative and instructions to be replayed" [S43]). Replay ignores `LedgerMarker`s.

**Budgets.** Target: GTX 1660 Ti laptop, 6 GB GDDR6, 192-bit, 1,536 shader units [S58]; i7-10750H, 6
cores and 12 threads, up to 5.00 GHz, 45 W [S59]; about 16 GB RAM (brief).

| Budget (recommendation) | Value |
|---|---|
| Frame pacing, 1080p and 1440p | 60 fps; ≥ 99% of frames ≤ 16.7 ms; none > 33.3 ms |
| GPU / CPU main thread | ≤ 11 ms average at 1440p / ≤ 6 ms, of which the director stack ≤ 0.5 ms |
| Garbage collection while Playing | 0 B per frame |
| Tableau leaves resident / transition peak / whole process | ≤ 256 MB / ≤ 512 MB / ≤ 4.0 GB of 6 GB |
| 2D light blend styles | ≤ 2 per scene (each creates a light texture [R3]); light render scale 0.5, the default [S26] |
| Overdraw | ≤ 6 full-screen layers on average; tight meshes on alpha leaves |
| Loading | Resident ≥ 2.0 s before the first frame; no synchronous loads while Playing |
| Leaf texture | ≤ 4096 px on the long side; larger leaves become gutter-safe tiles |

**Memory accounting**
- **Leaf bytes** = w × h × bpp / 8, × 4/3 with mips. BC7 (8 bpp [S32]) for alpha leaves, BC1 (4 bpp
  [S33]) for opaque skies. A 3584×2048 leaf with mips: 9.3 MB BC7, 4.7 MB BC1, 37.3 MB uncompressed
  (never shipped).
- **Upload buffer** sized to the largest leaf: resizing "can be a slow operation", so Unity advises "the
  largest texture in the Scene" [S31].
- **Bundles (M2+):** one per tableau, since memory is not freed "until the AssetBundle it belongs to is
  also unloaded" [S29] and small bundles "minimize the peak memory usage" [S30]. Keep current and next
  resident.

### 3.4 Identity guardrails

| Always | Never |
|---|---|
| Hand-painted gouache leaves | Superhero vocabulary: power poses, costume gloss, speed lines |
| Fountain-ink line to `art/spec/style.json` (ink, widths, boil) [R6] | Comic gutters, panels, boxed captions, speech bubbles |
| Living vellum: grain, fibres, light transmitted through it | Neon bloom: no Bloom override; nothing emissive above 1.0 |
| Warm sun or candle light (`sun_tint` [R6]), every light sourced | Generic lens flares, chromatic aberration, film grain |
| One world-space paper texture on every sprite and every leaf | Particle spam: ≤ 24 hand-drawn particles per shot |
| A unique blocking card per sequence | The same slow zoom with dust on every tableau |
| The Copyhouse unlit until Chapter 11 [R1] | Unedited raw AI illustration in any shipped leaf |

**Paper**
- A Shader Graph sub-graph, `PaperGrain`, samples `paper.png` in each leaf's *painted* coordinates (metres
  at the focal plane). It never samples in screen space, and never in the raw world metres of a
  depth-scaled card.
- One 1024 px tile spans 4 m, which is 256 px/m, the character density [R6].
- Gameplay and tableau materials multiply it in identically, so the grain moves with each painted sheet and
  never swims.
- **Proposed for art review:** smooth pages render with no grain at all. "It's too clean to be real" [R1].

**Repetition**
- The validator warns when two consecutive Mode B shots share a camera idea and an accent.
- At most 25% of Mode B shots may be dolly-ins.
- Dust appears only where there is dust: the cellar and the Copyhouse.

**Provenance**
- Every shipped leaf is painted by hand in Krita, and its source file and painter are logged in the import
  manifest.
- Generated images may only be private reference.

**Light**
- Proposed: the Seam's hairline light is the one non-warm light. Its colour is not canon.
- Light2D volumetric intensity stays ≤ 0.1 on a 0–1 scale [S27].

### 3.5 Technical standards for the 2.5D pipeline

#### 3.5.1 The leaf stack (5 to 9 leaves)

`p` is the parallax factor, relative to the focal plane (p = 1). Depth d = 10/p (in metres) is for Blender
staging, with the camera 10 m from the focal plane, matching the game camera's z = −10 [R6].

| Leaf | Content | p | d (m) | Notes |
|---|---|---|---|---|
| L1 extreme FG occluder | Shoulders, hands, hems, lantern strings | 2.5–4.0 | 4.0–2.5 | Defocused; crosses the lens at Z = p/(p−1) |
| L2 FG haze | Mist, steam, paper dust | 1.4–1.8 | 7.1–5.6 | Soft, wind-driven |
| L3 actors and props | Micro-rigged figures | 1.0 | 10 | Sharpest leaf; cloth from `WindField` |
| L4 near architecture | Terraces, workshops | 0.6–0.8 | 16.7–12.5 | Clean plate behind L3 |
| L5 far architecture | Copyhouse, Pillars | 0.35–0.5 | 28.6–20 | Its own light targets |
| L6 cliffs | Ochre cliffs | 0.2–0.3 | 50–33 | |
| L7 sky | Gradient, clouds | 0–0.08 | ∞–125 | Opaque, BC1 |
| L8–L9 | Extra separation | n/a | n/a | Adjacent leaves differ in p by ≥ 0.15 |

**Sorting.** Leaves sort by sorting layer, not by Z. Lights choose the layers they affect ("Sets the
sorting layers that this light affects" [S27]). That is how the sun skips the Copyhouse.

#### 3.5.2 Rig math: one function for orthographic and perspective

**Setup.** Leaves are painted at focal-plane scale, in painted coordinates x. The camera sits at c, and the
dolly factor is Z (Z = 1 is the gameplay framing). The orthographic camera has size 3.4/Z.

**Formula.** Each leaf i gets:

- `sᵢ = 1 / (Z − pᵢ(Z − 1))` as its local scale;
- `world(x) = c + sᵢ·(x − pᵢ·c)` as its placement;
- `mᵢ = Z·sᵢ` as its on-screen magnification.

**Why it is exact.**
- A perspective camera 10 m from the focal plane, dollied forward by δ (Z = 10/(10 − δ)), sees a card at
  depth 10/pᵢ, scaled by 1/pᵢ, at exactly these screen positions.
- I checked this numerically against a pinhole projection.
- At Z = 1 it reduces to classic parallax: x + (1 − p)·c.

**Consequences**
- **One implementation.** `ParallaxMath`, in Core and unit-tested, places Stage 0's far layers and every
  tableau. Tracks between play and painting need no swap.
- **Lens-cross.** A leaf with p > 1 grows without bound as Z approaches p/(p − 1): p = 3 crosses at 1.5,
  and p = 2.5 at about 1.67.
- **No card warping.**
  - Under translation, parallel cards only scale and shift.
  - In Blender staging, never rotate the camera: no pan, tilt or roll.
- **Dolly versus focal shift.**
  - Changing Z with per-leaf `sᵢ` is a dolly, and gives depth.
  - Changing only the orthographic size is a flat "focal shift". Use it to trim framing, at most 3%.
  - Dolly-zooms are banned by default.
- **Cinemachine roles.**
  - Position Composer "only changes the camera's position in space" and is "good for 2D and orthographic
    cameras" [S13]. It frames Mode A follow shots.
  - Spline Dolly carries c(t) [S14].
  - Z is a keyed curve on `ParallaxRig`.
- **No perspective lens at runtime.**
  - Blender stages at true depth, and `TableauImporter` converts depth to p.
  - The Brain can let cameras override the lens mode [S12], but a perspective shot cannot blend continuously
    into the orthographic gameplay camera. The orthographic rig already produces the same image.

#### 3.5.3 Pixel density: no leaf is ever upscaled

- **Texel ratio:** `rᵢ = P·mᵢ/ρᵢ`.
  - P is screen px per metre: 158.8 at 1080p, 211.8 at 1440p.
  - ρᵢ is the leaf's painted px per metre.
- **Rule:** **rᵢ ≤ 1.0 on every frame at both resolutions.** A warning fires below 0.5 (wasted VRAM,
  aliasing).
- **Mips:** on, trilinear, for any leaf with ink line.
- **Required density:** ρᵢ ≥ 211.8 × max mᵢ. At 256 px/m, the most a leaf can be magnified is 1.209× at
  1440p and 1.612× at 1080p.

| p | Z = 1.05 | Z = 1.10 | Z = 1.15 | Z = 1.20 |
|---|---|---|---|---|
| 3.0 | 1.167 | 1.375 | 1.643 | 2.000 |
| 1.6 | 1.082 | 1.170 | 1.264 | 1.364 |
| 1.0 | 1.050 | 1.100 | 1.150 | 1.200 |
| 0.45 | 1.022 | 1.043 | 1.062 | 1.081 |
| 0.05 | 1.002 | 1.005 | 1.007 | 1.008 |

- **Example:** a p = 3 leaf in a Z = 1.10 push needs 291 px/m.
- **Inserts** (pages, hands, prints) are painted at 2–3× the base density.
- **Cap:** Full allows a dolly of Z ≤ 1.15 per shot.

#### 3.5.4 Clean plates, coverage and edges

- **Clean plates.** Behind anything that moves or is revealed, the next leaf back is painted complete, by
  hand.
- **Coverage.**
  - The validator maps the frame rectangle into each leaf's painted space at every frame of every motion
    variant, using the inverse of `world(x)`.
  - It fails if the rectangle comes within 32 px of the painted bounds.
  - The check is exact, so a seam at a parallax extreme cannot pass.
- **Edges.** Every leaf's edge is painted out, feathered into haze or extended past the margin.
- **Baked blending.** The PSD Importer ignores "Channels, Blend Modes, Layer Opacity, and Effects" [S23], so
  leaves are exported with blends and opacity baked into the pixels.

#### 3.5.5 Selective motion

- **Wind.**
  - Shader Graph vertex sway reads `WindTexture` (64×1 `WindField` samples along the wind axis), so one gust
    crosses foreground, actors and background in order.
  - Gameplay `ScarfRibbon` cloth answers the same air.
- **Gusts on the beat.**
  - Gust k's centre crosses position a at t = t_k + (a + 40)/GustSpeed [R6].
  - `GustSolver` picks a strong gust and offsets wind time so that it lands on the beat.
  - The wind is never faked.
- **Light.**
  - Light2D cues for intensity, colour and angle.
  - Moving gobos use the Sprite light type ("emits light in the shape of a sprite" [S27]): window bars,
    glazing, a swinging lamp.
  - ≤ 2 blend styles [R3].
- **Accents.**
  - Smooth paper, ink drips and embers are flipbooks on twos, 12 drawings per second inside 60 fps [R2].
  - ≤ 3 accents per shot.
  - Particles may scatter hand-drawn flipbooks only.
- **Breath.** 2D Animation bones move 0.5–1.0% over 3–5 s, and pause on tension.

#### 3.5.6 Focus without depth of field

- Whether URP depth of field works under the 2D Renderer is **UNVERIFIED**. Community threads report
  failures and an unconfirmed workaround [S61].
- **Our approach:**
  - Always-soft leaves are painted soft, at full density.
  - Focus pulls use a mip-bias blur up to a bias of 2. That is a filter on a full-resolution source, not an
    upscale.
  - Heavier defocus crossfades to a pre-blurred version of the leaf at full density.

#### 3.5.7 Audio-first timing

1. Lock the animatic to the scratch read and room tone before painting final layers.
2. Each sequence has a silence map: the seconds with no score, and the one beat where ambience falls to
   room tone.
3. Picture events land on audio events: a gust swell, a type bar, a page's flutter.
4. A timing change after paint means re-approving the animatic first.

#### 3.5.8 Production steps

| # | Step | Tool | Gate |
|---|---|---|---|
| 1 | Beat sheet citing STORY.md lines | Text | Canon check |
| 2 | Value thumbnails (8–20) | Krita | Director |
| 3 | Scratch audio, silence map | DAW | n/a |
| 4 | Animatic | Krita or Blender Grease Pencil; FFmpeg for timecoded review MP4s | **Audio lock** |
| 5 | Depth layout | Blender "Add ‣ Image ‣ Mesh Plane", which sizes a plane to the image and textures it [S57]; exports p and camera keys as JSON | Density report |
| 6 | Clean plates, leaves | Krita `.kra`, exported to `.psd` (Krita writes PSD layers, groups and blend modes [S25]) with blends baked | Paint review |
| 7 | Import | PSD Importer: a `.psd` defaults to the Texture Importer until switched [S23]; or per-leaf PNG plus JSON via `tools/art` | `TableauImporter` report |
| 8 | Blocking | Timeline, Cinemachine, custom tracks | Animatic ± 1 frame |
| 9 | Selective motion | Shader Graph, Light2D, flipbooks, 2D Animation | Identity review |
| 10 | Final audio | DAW, Audio Mixer | Sync ± 1 frame |
| 11 | Captions, transcriptions | `CaptionTrack` | Layout and contrast |
| 12 | Reduced and Still variants | `MotionDamper`, plus hand fixes | Hero poses identical |
| 13 | Validation | `CinematicValidator` | §5 |
| 14 | Capture on the target machine | `CaptureDriver` + `CinematicCapture` | Sign-off |

**File sizes.** Whether Krita writes PSB is **UNVERIFIED**: its docs only mention PSD [S25]. The PSD
Importer favours `.psb`, which allows "up to 300,000 pixels in any dimension" [S23]. We stay within PSD
limits and split large tableaux across files.

### 3.6 Toolchain

#### 3.6.1 Recommended tools (repository first)

| Need | Tool | Status | Role |
|---|---|---|---|
| Sequencing | Timeline 1.8.13 | Add in M1 | Shots, markers, custom tracks |
| Cameras | Cinemachine 3.1.7 + Splines 2.9.1 | Add in M1 | Blends, Spline Dolly, Position Composer |
| Rendering | URP 17.3.0, 2D Renderer | Installed [R4] | Light2D, sorting, Sprite Lit |
| Shaders | Shader Graph 17.3 (a core package [S22]) | Present [R5] | `PaperGrain`, reveal, sway, focus |
| Layered import | PSD Importer 12.0.2 | First tableau | `.psd` → leaf prefab |
| Micro-rigs | 2D Animation 13.0.6 | First rigged actor | Sprite Skin, breath |
| Captions | uGUI 2.0.0 with TMP | Installed [R4][L1] | `CaptionPresenter` |
| Capture | `CaptureDriver` | In repo [R6] | Deterministic frames |
| Paint | Krita 5.3.4.1 [R3] | Local | Thumbnails, leaves, plates |
| Staging, animatics | Blender 5.3 [R3] | Local | Image planes, compositor, Cycles light passes for reference. Grease Pencil suits "traditional 2D animation, cut-out animation, motion graphics, or … a storyboard tool" [S56] |
| Multiplane trials | OpenToonz 1.8.0 [R3] | Local | Quick multiplane tests [S55] |
| Review encodes | FFmpeg | Local | Review MP4s only, never shipped cinematics |

#### 3.6.2 Audio: Unity Audio Mixer, not FMOD

**What we know about FMOD**
- **EULA** (updated 14 Aug 2026). It grants the FMOD Engine "without payment, for personal (hobbyist),
  educational (students and teachers) or Non-Commercial use", provided the product carries an in-game
  credit with "FMOD" and "Firelight Technologies Pty Ltd." [S38].
- **Commercial use.** A "Free Indie License [is] available for developers with less than $200k revenue per
  year, on a small (under $600k) development budget"; otherwise Indie is $2,000 per title [S37]. (Both pages
  are a JavaScript app; I read the text from the site's published bundle.)
- **Timeline.** FMOD has Event Tracks and Event Playables [S39, search summary only].
- **Footprint:** **UNVERIFIED**.

**Why the Unity Audio Mixer**
- It is already in the project [R4].
- It covers every need on this page:
  - snapshots for ducking and silence [S34];
  - Duck Volume side-chains [S35];
  - exposed parameters for the settings sliders [S35];
  - DSP scheduling through `PlayScheduled` [S36].
- It adds no authoring tool, no bank build, no native plugin and no credit obligation.
- It leaves one fewer integration to re-certify when the editor moves to CoreCLR in Unity 7 [R3].

**When to reopen:** if the score needs interlocking adaptive layers that snapshots cannot express. FMOD
would then be free for a private non-commercial build, with the credit line.

#### 3.6.3 Real time versus pre-rendered

- **Real time is the default.** Only real time keeps the chosen character, the live wind, the motion
  variants, live captions, continuous tracks into play, and the deterministic skip state.
- **Pre-rendering is justified only when** a sequence cannot meet the §3.3.2 budget after optimisation
  (merging leaves, smaller light textures, fewer blend styles).
- **If it is used:**
  - render from the engine;
  - one file per motion variant;
  - captions stay live;
  - H.264, "the optimal supported video codec for most platforms" [S40].
- **Never** for a sequence that hands back to play.

### 3.7 Roadmap and scope guard

**Milestone 1 is exactly:**
- character select with compact customisation;
- Gates 1–3 character animation and platforming;
- one Stage 0 exterior (The Sunlit Margin);
- three Stage 0 Pillar exteriors;
- the world-evolution foundation, with a dev-only Stage 0→1 simulator;
- ledger saves and economy proofs;
- capture, QA and profiling.

| Cinematics in M1 | Not in M1 |
|---|---|
| This document | Chapter cutscenes |
| Timeline 1.8.13, Cinemachine 3.1.7, Splines 2.9.1, compiling | Last Hour folios |
| Core: session, clock, skip, captions and contrast, parallax and damper, gust solver, budget, handback, all with EditMode tests | Interiors (cellar, Desk, Copyhouse) |
| Game: director (Manual evaluation, input lock, handback), `CaptionPresenter`, skip ring, Cinematic motion setting, `ParallaxRig` shared with Stage 0's far layers | Addressables, FMOD, voice-over, 2D Animation rigs, work-lapse hooks in the simulator |
| Optional: the prologue below, **only if** Gates 1–3 have passed and the Stage 0 leaf set is final | The PSD Importer, unless Stage 0's art adopts it |

**Cut rule:** a late prologue is dropped. The game starts in play by default, and nothing depends on it.

#### 3.7.1 Prologue tableau: "Morning, one page" (shipped as "The Unchecked Page"; see "Milestone 1, as built")

**Intent.** Morning light on the ochre cliffs. A single smooth page drifts down from the dark Copyhouse
window, and the frame settles, without a cut, into live Stage 0 play, with the chosen character idling.
Canon: "A smooth page drifts down from the Copyhouse", from "one high window, the only unlit building" [R1].

**Construction.** The tableau *is* the Stage 0 level on the shared rig. It adds a foreground leaf, a mist
band, and an upward extension of the far leaves.

| Leaf | Content | p | Source | Format | New VRAM |
|---|---|---|---|---|---|
| L1 | Paper-lantern string with a vellum sail edge, defocused | 2.5 | New | BC7 + mips, 3584×640 | 3.0 MB |
| L2 | Morning mist band | 1.6 | New | BC7 + mips, 3584×1024 | 4.7 MB |
| L3 | Stage 0 focal plane; the chosen character; page flipbook (10 drawings) | 1.0 | Stage 0 + new flipbook | BC7 | 0.3 MB |
| L4 | Terraces | 0.7 | Stage 0 | BC7 | 0 |
| L5 | Copyhouse, chains, shutters, one dark window | 0.45 | Stage 0, extended ~4 m up | BC7 + mips | ≤ 9.3 MB |
| L6 | Ochre cliffs | 0.25 | Stage 0, extended ~2.5 m up | BC7 + mips | ≤ 9.3 MB |
| L7 | Morning sky | 0.05 | Stage 0, extended | BC1 + mips | ≤ 4.7 MB |

**Budget:** new VRAM ≤ 48 MB; GPU no more than 1.0 ms above Stage 0 gameplay; no loading.

**Camera.** One continuous shot from c = (x₀ − 1.2, y₀ + 9.0), Z = 0.94, to exactly the `FollowCamera`
spawn pose (x₀, y₀), Z = 1.00. Peak speed 2.25 m/s: about 357 px/s at the focal plane at 1080p, and about
893 px/s for the defocused p = 2.5 occluder.

| Time (s) | Picture | Light | Audio |
|---|---|---|---|
| 0.00–0.70 | Ink-wash from the vellum ground (the game's clear colour) into the painting; camera static | Global light 0.92 | 0.3 s of digital silence, then the Stage 0 morning ambience fades in |
| 0.70–2.40 | **Earned stillness**: only mist and the lantern string move, on `WindField` | A warm Freeform sun rakes the cliffs; the Copyhouse is excluded from its targets, so the window stays dark | Room tone, distant wind |
| 2.20–2.40 | Held breath | n/a | Ambience −3 dB (snapshot) |
| 2.40 | A gust front reaches the window (`GustSolver`); the page slips out; flipbook on twos | n/a | Gust swell |
| 2.40–3.40 | The page slides downwind (+x); the camera does not chase | Sun +1° | Wind |
| 3.40–8.80 | Pedestal down 9.0 m, drift +1.2 m in x, dolly 0.94→1.00; ease in 1.2 s, out 1.6 s. **6.0–6.6:** lanterns cross the lens. **7.2:** the page exits right, toward the market terrace | Sun reaches +4°; global light 1.00 by 8.8 | Optional motif from 3.4 (ambience alone beats temp music); paper rustle as the lanterns pass |
| 8.80 | Arrival at the gameplay pose with zero velocity; the chosen character idles (Ishia adjusts her goggles, or Kai sights along a plumb-bob [R1]) | Stage 0 lighting | Motif resolves into ambience |
| 8.80–10.00 | Handback hold: the world is live, input still locked | n/a | Ambience unbroken |
| 10.00 | `InputUnlockMarker`; `FollowCamera` continues from the same pose; tableau-only leaves are disabled | n/a | n/a |

**Captions and skip.** No speech; with sound captions on, "[wind rises]" appears at 2.40. Skip at any
moment lands on the 10.00 state (page gone, ambience unbroken, motif faded over 250 ms) within 100 ms.

**Reduced and Still** share one variant, because the travel exceeds half a frame. 0.00–3.40 is identical
to Full, including the page's release. 3.40–4.60 is an ink-wash to the gameplay framing, where the same
page enters from above at 4.60 and exits right at 7.60. No camera motion, no dolly, no lantern leaf. Mist
and sway follow Background motion through `WindField.StrengthScale` [R6]. Handback stays at 10.00.

**Acceptance.** All applicable §5 checks pass; each variant captured twice at a locked 60 fps gives
identical frames; every leaf has r ≤ 0.83 at 1440p (Z ≤ 1, so m ≤ 1).

---

## 4. Shot-grammar glossary

| Term | Meaning |
|---|---|
| **Leaf** | One painted Z-layer with a parallax factor p |
| **Tableau** | A Mode B painting assembled from leaves |
| **Folio** | A Mode B sequence for one Last Hour page, staged through the page, never through the parents |
| **Work-lapse** | A time-lapse in which every change is made by named hands on screen |
| **Hero pose** | A keyframed composition that every motion variant reproduces exactly |
| **Earned stillness** | A deliberate hold where only air, light or breath moves |
| **Margin hold** | The 6–8 s closing still of a sequence, in room tone |
| **Lens-cross** | A foreground leaf passing through the lens, to carry depth or hide a change |
| **Lamp match** | A cut on a matching light source |
| **Ink-wash** | A dissolve shaped by ink spreading through the paper grain |
| **Vellum turn** | A transition by a real translucent page turning; Atlas and folios only |
| **Thumb-cut** | A match cut on a thumbprint whorl; exactly three in the game |
| **Air pass** | A transition carried by a real `WindField` gust |
| **Continuous track** | A camera move that carries the frame between play and tableau without a cut |
| **Breath** | Mesh motion under 1% on an actor |
| **Silence lane** | The stem that holds the score at digital silence |
| **Handback** | The marked frame where control returns, with camera and body continuous |
| **Insert density** | 2–3× base px/m, for pages, hands and prints |

---

## 5. Acceptance criteria and QA checklist (every cinematic)

| # | Check | Threshold | Method |
|---|---|---|---|
| 1 | Frame pacing | 60 fps; ≥ 99% of frames ≤ 16.7 ms; 0 frames > 33.3 ms; 1080p and 1440p, target machine | Player build, Profiler, capture frame-time log |
| 2 | VRAM | Tableau ≤ 256 MB; transition peak ≤ 512 MB; back to baseline ± 16 MB after unload | Memory Profiler snapshots |
| 3 | Loading / GC | No synchronous loads while Playing; resident ≥ 2 s ahead; 0 B GC per frame | Profiler |
| 4 | Caption contrast | ≥ 4.5:1 (WCAG [S48]), text against the plate composited over the worst-case background at minimum opacity | `Contrast` test; validator |
| 5 | Caption layout | ≥ 46 px at 1080p; ≤ 40 characters per line; ≤ 2 lines; ≤ 15 characters per second; speaker not shown by colour alone | `CaptionLayout` tests; validator |
| 6 | Captions before sound | Settings reachable before the first sound; sound captions present | Manual |
| 7 | Skip | ≤ 100 ms commit to frame; post-skip world-state hash equals full playback's | Capture with input timestamps; Core test |
| 8 | Determinism | Two locked-60 fps captures bitwise identical; at 30, 60 and 144 Hz, poses at equal t within 10⁻⁴ m | `CinematicCapture`; telemetry |
| 9 | No seams | Frame inside every leaf's painted bounds minus 32 px, on every frame of every variant, at 1080p and 1440p; edge-reveal capture shows 0 magenta px | Validator; debug shader |
| 10 | Density | r ≤ 1.0 for every leaf on every frame at both resolutions; warn below 0.5 | Validator |
| 11 | Motion variants | Hero poses within 0.5% of frame of Full; Reduced peak parallax velocity ≤ 40% of Full; Still has zero camera motion | Validator, capture |
| 12 | Flash | ≤ 3 flashes in any second over ≥ 25% of the screen [S47][S49] | Luminance-delta scan |
| 13 | Handback | Unlock on the marker frame; no movement from inputs made during the cinematic; camera jump ≤ 0.5 px | Telemetry |
| 14 | Audio | Cues within ± 1 frame; silence lanes silent; no clipping; sync holds ± 1 frame after pause | Capture, audio check |
| 15 | Replay | Writes nothing to the ledger | Core test |
| 16 | Identity | Unique blocking card; no bloom, flare or particle spam; provenance on every leaf | Review |
| 17 | Canon | Every element traces to a STORY.md line; parents never shown; the far end unrevealed before Chapter 11 | Narrative review |

---

## 6. Open questions and unverified items

**Canon questions for the story owner**
1. **Order of the Chapter 6–9 folios.** STORY.md lists three folios "(reverse order)" without saying which
   is found first. Is Noor's "same line three times" the crossed-out line written "in the last minutes"?
   That would make it the latest of the three.
2. **The first answer.** What does "the line that started everything" say, and how was it received before
   the Desk existed?
3. **The Binding.** Should rows 1.4 and E1 exist, and where are the rules first shown?
4. **Order of the last images.** The "final image" (the plan) comes before the Ending's "last shot" (the
   scaffold). The table orders them reveal → Ending → credits → scaffold.
5. **The scarf in R2.** Whether Ishia wore the scarf on the night of the fire is not canon. R2 avoids
   showing it.
6. **Seasons.** Do work-lapses show seasons inside the Town's one-year clock?
7. **Voice.** Is there any voice-over? Everything here works text-first.

**Unverified technical items:** depth of field under the URP 2D Renderer [S61]; Full Screen Pass with the
2D Renderer [S62]; the DSP clock's step size on the target machine; FMOD's footprint and its Timeline page
[S39]; whether Krita writes PSB [S25]; Mike Howie's ArtStation page [S3]; the video segment itself [S1];
which Addressables version to adopt [S21][L1].

---

## 7. Sources

**Repository and local**
- R1: [STORY.md](STORY.md)
- R2: [research/craft-story-type.md](research/craft-story-type.md) (Bordwell, animation craft, type, GAG;
  cites TIME, Unity's Hollow Knight case study and Game*Spark)
- R3: [research/engine-and-tools.md](research/engine-and-tools.md)
- R4: `unity/Ochrebound/Packages/manifest.json`
- R5: `unity/Ochrebound/Packages/packages-lock.json`
- R6: `ProjectSettings/ProjectVersion.txt`; the four `.asmdef` files; `WindField.cs`, `WindService.cs`,
  `FollowCamera.cs`, `PlayerInput2D.cs`, `PlatformerController.cs`, `CaptureDriver.cs`,
  `GateRoomBuilder.cs`; `ishia_atlas.json`; `art/spec/style.json`; `tools/art/gen_textures.py`; `README.md`
- L1: the editor's bundled package manifest,
  `/mnt/d/Unity/Editors/6000.3.28f1-user/Editor/Data/Resources/PackageManager/Editor/manifest.json`
- L2: Unity package registry metadata (`https://packages.unity.com/<package>`) and the `.asmdef` names in
  the published Cinemachine 3.1.7, Timeline 1.8.13 and PSD Importer 12.0.2 archives

**Web** (all read 2026-11-20)
- S1: https://www.youtube.com/watch?v=Q8fZuQKE06M (oEmbed metadata only)
- S2: https://atomhawk.com/project/injustice-2/
- S3: https://mikehowie.artstation.com/projects/gWw2K (HTTP 403, not read)
- S4: https://www.lospaziobianco.it/en/interview-to-atomhawk-design-injustice-2/
- S5: https://cosmicbook.news/watch-animated-character-endings-injustice-2
- S6: https://atomhawk.com/?p=1196
- S7: https://www.cbr.com/injustice-2-hellboy-sub-zero-raiden-endings/
- S8: https://docs.unity.cn/Packages/com.unity.cinemachine@3.1/manual/concept-timeline.html
- S9: https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/changelog/CHANGELOG.html
- S10: https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/InstallationAndUpgrade.html
- S11: https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineUpgradeFrom2.html
- S12: https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineBrain.html
- S13: https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachinePositionComposer.html
- S14: https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineSplineDolly.html
- S15: https://docs.unity3d.com/Packages/com.unity.timeline@1.8/changelog/CHANGELOG.html
- S16: https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/samp-custom-samples.html
- S17: https://docs.unity3d.com/Packages/com.unity.timeline@1.8/api/UnityEngine.Timeline.TrackAsset.html
- S18: https://docs.unity3d.com/Packages/com.unity.timeline@1.8/api/UnityEngine.Timeline.html
- S19: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/playables/directorupdatemode
- S20: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/playables/playabledirector
- S21: https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe
- S22: https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-core
- S23: https://docs.unity3d.com/Packages/com.unity.2d.psdimporter@12.0/manual/index.html
- S24: https://docs.unity3d.com/Packages/com.unity.2d.psdimporter@12.0/manual/PSD-importer-properties.html
- S25: https://docs.krita.org/en/general_concepts/file_formats/file_psd.html
- S26: https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2drenderer-data-overview
- S27: https://docs.unity.com/en-us/engine/6000.3/manual/unity2d/2d-urp/2d-index/2dlight-properties
- S28: https://docs.unity3d.com/Packages/com.unity.addressables@4.2/changelog/CHANGELOG.html
- S29: https://docs.unity3d.com/Packages/com.unity.addressables@2.10/manual/memory-assets.html
- S30: https://docs.unity3d.com/Packages/com.unity.addressables@2.10/manual/memory-assetbundles.html
- S31: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/loading-texture-mesh-data-asynchronously/configure-asynchronous-upload-pipeline
- S32: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/textureformat/bc7
- S33: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/textureformat/dxt1
- S34: https://docs.unity.com/en-us/engine/6000.3/manual/audio/mixer/overview
- S35: https://docs.unity.com/en-us/engine/6000.3/manual/audio/mixer/inspectors
- S36: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/audiosource/playscheduled
- S37: https://www.fmod.com/licensing (text read from https://www.fmod.com/bundle.js)
- S38: https://www.fmod.com/legal (EULA, "Last updated 14th Aug 2026"; same bundle)
- S39: https://fmod.com/docs/2.03/unity/timeline.html (search summary only)
- S40: https://docs.unity.com/en-us/engine/6000.3/manual/video/sources/file-compatibility
- S41: https://gameaccessibilityguidelines.com/full-list/
- S42: https://gameaccessibilityguidelines.com/avoid-provide-alternatives-to-requiring-buttons-to-be-held-down/
- S43: https://gameaccessibilityguidelines.com/allow-all-narrative-and-instructions-to-be-replayed/
- S44: https://gameaccessibilityguidelines.com/provide-an-option-to-turn-off-hide-background-movement/
- S45: https://gameaccessibilityguidelines.com/avoid-any-sudden-unexpected-movement-or-events/
- S46: https://gameaccessibilityguidelines.com/if-any-subtitles-captions-are-used-present-them-in-a-clear-easy-to-read-way/ (via R2)
- S47: https://gameaccessibilityguidelines.com/avoid-flickering-images-and-repetitive-patterns/ (via R2)
- S48: https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html
- S49: https://www.w3.org/TR/WCAG22/
- S50: https://www.mcvuk.com/development-news/unity-focus-making-ori-and-the-blind-forest/
- S52: https://unity.com/case-study/hollow-knight (via R2)
- S53: https://time.com/4123150/cuphead-preview/ (via R2)
- S54: https://www.gamespark.jp/article/2014/03/22/47241.html (secondary, via R2)
- S55: https://opentoonz.readthedocs.io/en/latest/creating_movements.html
- S56: https://docs.blender.org/manual/en/latest/grease_pencil/introduction.html
- S57: https://docs.blender.org/manual/en/latest/modeling/meshes/import_images_as_planes.html
- S58: https://www.notebookcheck.net/NVIDIA-GeForce-GTX-1660-Ti-Laptop-GPU-Review.419656.0.html
- S59: https://www.intel.com/content/www/us/en/products/sku/201837/intel-core-i710750h-processor-12m-cache-up-to-5-00-ghz/specifications.html
- S61: https://discussions.unity.com/t/depth-of-field-post-processing-for-2d-games/1523261 (community, unverified)
- S62: https://docs.unity.com/en-us/engine/6000.3/manual/post-processing-and-full-screen-effects/urp/custom-post-processing/renderer-feature-full-screen-pass
