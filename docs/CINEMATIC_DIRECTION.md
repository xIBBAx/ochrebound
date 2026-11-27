# Ochrebound: Cinematic Direction

This page is the spec for how Ochrebound tells its story in motion: what is built, the decisions behind it, the shot grammar and the acceptance checklist. The research it rests on (references studied, the seven pillars in full, the CinematicDirector architecture notes, the 2.5D pipeline, the original prologue plan, sources) is in [research/cinematic-direction-research.md](research/cinematic-direction-research.md). It covers:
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
- (27 Nov 2026: removed with the dropped Sunlit Margin game.) - PlayMode (`OpeningTests`, 3, in the real Sunlit Margin at a fixed 1/60 s step): input locked every frame; the body does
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

