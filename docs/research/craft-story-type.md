# Ochrebound research: animation craft, emotional story, nonlinear structure, type, accessibility

Compiled 2026-11-20 for the Ochrebound art, design and UI teams.

> Note (21 Nov, Milestone 1 WS5): the shipped type differs from the recommendation below. The owner's directive named
> Cormorant Garamond, Newsreader (evaluated), IBM Plex Sans and Amiri; the choice between them was made by measurement
> (docs/ART_DIRECTION.md, Type). This file is kept as the research record.

**How to read this file**
- Every factual claim comes from a URL that was actually fetched and read during this research. Each section ends with its source list.
- **[secondary]** marks a claim taken from a press write-up, wiki or AI-generated summary of a primary source (for example a talk video I could not watch). Treat it as likely, not certain.
- **UNVERIFIED** marks a claim that only appeared in search snippets, or that I could not read in any source. Do not build on it without checking.
- **Recommendation** marks my own synthesis for Ochrebound. It is not a sourced fact.
- Two corrections to the brief: the Cuphead GDC talk is from **GDC 2017**, not 2018 (Jake Clark, "Cuphead's Animation Process and Philosophy"). Rayman Legends "living environments / animated foliage" could not be verified from any primary page I could reach.

---

## Decision summary

1. **Shade the character flat and avoid real 3D lighting.** Ori's sprite renders were 100% self-illuminated diffuse from an orthographic side camera, with motion blur baked in. Guilty Gear Xrd's stated goal was to "kill everything that looks 3D". Both studios bent rigs per frame instead of trusting the model.
2. **Pick per-frame bone scale and deformation before you build the rig.** Ori squashed to about 10 px on landing and stretched the tail to 3x on spins. Xrd adjusted limb length and thickness every frame and enlarged the parts nearest the camera. If the Blender rig cannot scale bones non-uniformly, these cheats are impossible.
3. **Key the poses first and decide the frame count last.** Dead Cells times keys with as few frames as possible, then adds frames only before or after keys. Xrd treats every frame as a key with no in-betweening, and tested full animation but dropped it because it looked too 3D. That is the case for animating on twos and holding drawings.
4. **Decouple the animation rate from the game rate.** Cuphead holds 24 fps drawings inside a 60 fps game. Ori rendered locomotion at 4x (120 fps) so one cycle could play anywhere from slow to fast without a blend tree.
5. **Render a normal map with every frame** so lighting comes from the engine. Dead Cells exported a PNG plus a normal map per frame into a toon shader. Ori instead faked a directional light with a mask that stays correct when the sprite flips.
6. **Shape the emotional arc by deliberately slowing things down.** Journey's summit did not land until the team made the mountain longer, slowed the player's input and dimmed the light. After that, 3 of 25 testers cried at the end.
7. **Teach through events and say less.** Outer Wilds lets the cyclone throw you into space rather than warning you. GRIS has no fail state and uses colour as progression. Hollow Knight's maps "suggest just enough".
8. **Each nonlinear device needs a reason inside the story.** Bordwell's analysis of Nolan: Memento's reverse order is motivated by the hero's amnesia, and Nolan crosscuts across different time frames, not simultaneous action. Bordwell also notes that beyond about four or five timelines "most viewers will get lost".
9. **Choose typefaces whose default figures suit the HUD.** The Unity TextMeshPro feature enum covers only `kern`, `liga`, `mark` and `mkmk`, so `tnum`, `lnum`, `onum` and `smcp` never fire. A font's default figures are what ships unless you freeze the features into a renamed build (OFL allows this) or use the `<mspace>` tag.
10. **Proposed type system:** Fraunces for display (it has a SOFT "inkiness" axis and optical sizes 9–144), Literata for text (tallest x-height measured, 0.507 em at opsz 12), Alegreya Sans for UI with tabular lining figures frozen in, and Atkinson Hyperlegible Next as the accessibility fallback. None of the four covers Devanagari or Arabic.
11. **Accessibility minimums to meet:**
    - Text: 28 px at 1080p as a floor, and 46 px at 1080p for subtitles.
    - Contrast: at least 4.5:1.
    - Subtitles: at most 40 characters per line and 2 lines.
    - Flashing: no more than 3 flashes per second over 25% or more of the screen.
    - Controls: full remapping with prompts that update, and menus reachable with the same input as gameplay.
    - Background movement: an option to hide it. The guideline does not name parallax, but by our reading Ochrebound's parallax and foliage count as background motion.
12. **Do not ship a whole-screen colour-blind filter.** The guidelines call such filters "a blunt instrument". Give each colour cue a shape or icon backup and design for the most severe form of each colour-vision type.

---

## A. Animation production

### A1. Cuphead (StudioMDHR)
- **The talk.** Jake Clark (StudioMDHR) gave "Cuphead's Animation Process And Philosophy" at the GDC 2017 Animation Bootcamp. It was posted to GDC's YouTube channel (video RmGb-jU3uVQ). I did not watch the video, so no technique below comes from the talk itself.
- **Medium.** "All of the game's animated artwork has been drawn, penciled and inked on paper, and then colored in Photoshop." Backgrounds are "hand-painted watercolor" (Unity page).
- **Frame rates.**
  - "We purposely run all of the animation at 24 frames per second," while "our gameplay is at 60 frames per second." The animation "holds frames" (Chad Moldenhauer, TIME).
  - Cuphead is animated **on ones**: "hand-drawing and inking each frame, animating on the ones" (Chad, Unity page) and "We animated on the ones" (Maja Moldenhauer, Inverse).
- **Frame counts (sources conflict).** Unity says "50,000 frames". Inverse says "120,000-plus total frames". A 2015 forecast said about 15,000 [secondary, gameanim.com teaser].
- **Cost of a frame.** "Over 25 minutes of work goes into one frame" (TIME).
  - A new enemy attack can be "over 30 frames of animation plus all the implementation work".
  - One flower enemy needed "over 100 frames".
  - "We can't just move a hand up 30 pixels... the whole action has to be redrawn from scratch", so planning happens before final art (Game Developer, summarising GamesRadar+) [secondary].
- **Getting frames into Unity.** The Unity page credits "Sprite Renderer, Sprite Packer, 2D Physics, and particle effects". No atlas sizes or import tooling are published.
- **Team and loops.** The team grew to 17 after E3 2015. On loops: "the looping lends itself beautifully and fits the era" (TIME).

### A2. Ori and the Blind Forest (Moon Studios)
The talk is "Animation Bootcamp: The Animation Process of Ori", James Benson, GDC 2015 (30 min). Everything below comes from the zyzyz.github.io talk notes [secondary, a detailed attendee write-up].

**Pipeline**
- The rig was built with 3ds Max CAT. The project began in Unity 3. The team had no technical animator.
- **Making 3D read as 2D:**
  - The character is "100% self-illuminated diffuse" with a single texture and no lighting.
  - Ori is a near black-and-white silhouette so it reads against busy painted backgrounds.
  - The camera is orthographic and side-on, which hides perspective.
  - Motion blur, and depth of field on some characters such as the owl, were baked into the frames before atlasing.
- **Atlases** use a "dynamic chroma key": the tool picks the least-used colour as the transparent key and protects key colours such as red eyes.
- **Root motion** is exported with the frames, so cutscenes and scripted moves line up.
- **Fake lighting.** A shader mask (additive and multiply) fakes a directional moon light and stays correct when the sprite is flipped.

**Animation**
- **Non-uniform bone scaling:** Ori squashes to about 10 px on ground impact, and the tail reaches three times its length for a few frames during spins.
- **Cheats:** the arms shrink to nubs while running to avoid awkward 2D readings. Small life details include breathing, tail lengthening on jumps and pupil dilation.
- **Slopes:** Ori rotates to the surface normal, with authored look-up-slope and look-down-slope idles. Feet cannot be solved with IK on sprites.
- **No blend trees.** Walk, jog and run were rendered at 4x the normal frame rate. The 120 fps walk plays at the fastest threshold and slows to 30 fps for minimal stick input, with a transition covering the threshold switch.
- **Swimming:** a horizontal swim idle plus 11 concave and 11 convex additive back-twist versions. Code picks between them by travel angle.

**Trade-offs (from the talk)**
- **Pros:** free object motion blur and depth of field; no bone compression; no polycount or bone limits; every frame is authored, with no engine and playblast mismatch.
- **Cons:** texture memory; a look change means re-rendering every frame; no IK; no runtime costume changes (per the notes, a boots upgrade would have doubled the character's memory); no head tracking.

### A3. Guilty Gear Xrd (Arc System Works)
The talk is "GuiltyGearXrd's Art Style: The X Factor Between 2D and 3D", Junya Christopher Motomura, GDC 2015 (GDC Vault page read). The handout PDF at ggxrd.com refused connections over both HTTPS and HTTP.

**From Game Watch's Japanese report of the talk (read)**
- The output target moved from 480p (the 2D games) to 1080p. Each character is about **40,000 polygons**. Tools were Unreal Engine 3 and Softimage.
- The team does **not rely on normal maps**. Cel shading is controlled directly by designers rather than computed automatically.
- Each character has **its own light**, independent of the stage, so faces stay readable. Face shadows are hand-tuned.
- Animation is **keyframe only, with no in-between correction**, borrowing from sprite and cel practice.
- The stated principle: "すべての3Dらしさを殺す" ("kill everything that looks 3D").

**From an AI summary of the official GDC video (videohighlight.com) [secondary; timestamps unchecked]**
- Full animation was tested and dropped because it "looked too 3D". Each frame is treated as a key, stop-motion style.
- Meshes are deformed per key to add deliberate imperfection. Characters have about 500 bones, and scale animation was done by hand.
- Vertex normals are hand-edited instead of using normal maps.
- Vertex-colour channels control the shadow threshold and the outlines.
- Outlines use an inverted hull. Inner lines are texture lines aligned to UV U, which stay sharp in close-ups. Textures are point-sampled without mipmaps.
- Texture budget per character: one 2K and two 1K textures.
- Real-time self-shadowing was rejected as unpredictable on hair and coats; shadows were painted with vertex colour instead.

**From Famitsu's report of the CEDEC 2015 cutscene talk (Hidehiko Sakamura, read)**
- Limb thickness, limb length and hair are adjusted **every frame** to imitate hand-drawn wobble.
- Parts nearer the camera are enlarged, while farther parts are made thinner and longer.
- Camera **pans** read as 2D; camera orbits read as 3D.
- The engine was changed from playing back by seconds to playing back **by frame**, so character and camera stay in sync.
- Light direction and shadow colour are set per scene.

### A4. Dead Cells (Motion Twin): the closest analogue to Ochrebound
Source: Thomas Vasseur, "Art Design Deep Dive: Using a 3D pipeline for 2D animation in Dead Cells" (Game Developer, 25 Jan 2018, read).

**Pipeline**
- Characters are modelled and skeletoned in 3ds Max from a 2D pixel model sheet, then exported as FBX. Modelling stays basic because characters are only about 50 px tall.
- A "little homebrew program" renders each frame at a very small size "without antialiasing", which gives the pixel look.
- Each frame is exported as a PNG "along with its normal map". A "basic toon shader" adds volume, and the game's lighting system adds shadows, so shadows are never hand-drawn.

**Animation approach**
- Animations are "designed, like 2D animations, on key frames".
- Once timing works with the "least amount of frames possible", interpolation frames are added **before or after** keys, never in between.
- Attacks are pose-to-pose, and VFX carry the sense of impact.
- To fix timing, move the keys and adjust the poses. Timing retakes can be made "dozens of times in minutes".

**Pros and cons (as listed)**
- **Pros:** "No need to redraw each frame"; the same animation can be reused on different models; armour is added to existing models; "sparing me hundred[s] of hours".
- **Cons:** "we still haven't found any solution for flickering pixels"; a "disappointing level of details".

### A5. Rayman Legends and the UbiArt Framework (Ubisoft Montpellier)
- **The talk.** "Rayman Legends: The Design Process Within the UbiArt Framework", Chris McEntee, GDC 2014. Per the GDC Vault abstract, it covers prototyping and pre-production level design and shows in-engine demo footage.
- **From Game*Spark's Japanese report of the talk (read):**
  - The engine is 2D-only and targets 60 fps at full HD.
  - Designers drag, scale, add and remove objects in real time **while the game runs**, much like painting in Photoshop or Illustrator.
  - Lua handles scripting, and a sequence editor handles cutscenes.
  - Character animation uses "GenAnim", a hybrid of hand-drawn key animation and bone animation.
  - Design decisions lived in the running build rather than in design documents.
- **From Wikipedia (read):** UbiArt is described as a 2.5D engine that turns 2D animated art into playable games "without extensive coding". Ubisoft's CEO called the tools "difficult to use" in 2019.
- **UNVERIFIED (search snippets only).** The UbiArt blog, as quoted by Giant Bomb, says animators pose characters while the tool warps sections of art with tunable 2D "patches", and that any scanned art can be split into pieces. The Rayman Origins trailer ran at 1080p and 60 fps.
- **Not found.** No primary source described layered parallax or procedurally animated foliage in Rayman Legends. Find the GDC 2013 talk "How Ubisoft reinvented Rayman" (Dusautois and Villez, YouTube p-8eNkUCvnw) before relying on any such claim.

### A6. Hollow Knight (Team Cherry)
- **From Unity's case study (read):**
  - Art was hand-drawn, with traditional-style animation made in Photoshop and exported as plain PNGs.
  - Only `sprite_default` and `sprite_diffuse` shaders were used, with minor changes.
  - Lighting was faked with "soft transparent shapes".
  - Levels were built by "layering 2D assets inside a 3D environment".
  - Tools: 2D Toolkit, Playmaker (used for all enemies and interactive objects), Sprite Packer and the Particle System.
- **From Game Informer's "The Making of Hollow Knight" (read):**
  - Ari Gibson photographed sketches with his phone, cleaned them up on a computer, and placed them in the engine "piece by piece".
  - The visual rule was "Keep it simple".
  - Maps aimed at "a visual balance... that suggested just enough".
- **Team Cherry's blog** has no art-process posts (checked 2026-11-20). No GDC talk by Team Cherry was found.

### A7. Planet of Lana II (Wishfully)
- **From the Unity blog (read):**
  - The target was 60 fps on most platforms, reached by starting from a low-spec baseline pass.
  - The team ran automated per-level snapshots and a continuous loop of finding draw-call and framerate problems, optimising, and repeating.
  - Memory profiling covered asset loading.
  - One Unity project with no platform forks, plus a custom quality-tier system that can be previewed in the editor.
  - Sprite Atlases with size limits per hardware tier.
  - The C# Job System and Burst run the fire, heat and water simulation and the snow-deformation system.
  - **The blog publishes no ms budgets or draw-call numbers.**
- **From GamingBolt (read):** 4K60 on PS5 and Series X, 1440p60 on Series S, and on Switch 2 720p60 handheld and 1080p60 docked. The lighting system was overhauled for "more moody scenes".
- **From Creative Bloq (read via the page HTML):**
  - Stjärnljus: "we finally found the style of 2.5D, where we mix these 3D and 2D elements to create this depth... but still [have the] feel of a concept drawing."
  - Stjärnljus: "we're not making a full 2D game and we're not making a full 3D game... a mix of a lot of sprites and 3D."
  - Art director Jimmy Chan: alien trees "didn't quite work"; environments must be "closer to Earth to make it believable". Biomes change from the start of an area to its end as environmental storytelling.

### A8. Principles: squash and stretch, smears, walk and run keys, timing
- **Squash and stretch** keeps volume constant ("an object's volume does not change when squashed or stretched"). The other principles relevant here are anticipation, slow in and slow out, arcs, overlap, and straight-ahead versus pose-to-pose. Source: Thomas and Johnston, *The Illusion of Life* (1981), via Wikipedia's summary.
- **Smears** are drawn motion blur (Cartoon Research's history).
  - Kinds: the **elongated in-between** (Ken Harris's term, reported by Richard Williams); Eric Goldberg's **long smears and mini smears**; **multiples**; **drybrush and speed lines**, which do not deform the character; **trails**, which suit strength moves.
  - A "take" smear deforms the character "within one frame".
  - A reader comment there warns that smears held on twos or threes look poor. That is a reader's opinion, not the article's guidance.
- **Walk keys** are contact, down, passing and up (Wikipedia). Monmouth's example for a 24-frame walk at 24 fps: contacts on frames 1, 13 and 25; downs on 4 and 16; push-offs on 10 and 22.
- **Run keys** are contact, down, push and peak, with more airtime than a walk and the knees holding through the peak (AnimSchool).
- **Timing at 24 fps (frames per step), Brian Lemay's chart:**

| Frames per step | Use |
|---|---|
| 4 | "A really fast run" |
| 6 | "A fast run" |
| 8 | "A normal run" or "a really fast walk" |
| 10 | Jog |
| 12 | "A marching step", two steps per second |
| 16 | Attitude walk |
| 18 | Deliberate walk |
| 24 | Slow, tired walk or sneak |

  Lemay also says "Most animation is done on twos", with ones kept for camera moves and fast actions. Monmouth's chart agrees: a 24-frame walk cycle (12 per step) is a "natural walk", 16-frame cycles are a "slow run or 'cartoon' walk", and 8 to 12-frame cycles are a run.
- **UNVERIFIED.** Richard Williams' own numbers in *The Animator's Survival Kit* (the 4-, 3- and 2-drawing run formulas) were not read. Only a table of contents snippet was seen.

### A9. What this means for Ochrebound's Blender pipeline (Recommendation)
- **Keys and frame rate.** Author pose-to-pose keys with **constant (stepped) interpolation** at 12 drawings per second (on twos at 24). Add ones only on contact and impact, and smear frames as single frames. This follows Lemay, Dead Cells and Xrd.
- **Locomotion.** Rendering at 4x and resampling, as Ori did, conflicts with on-twos timing. Instead, author separate walk, jog and run cycles at 12, 10, 8 and 6 frames per step and cross-fade only at contact frames. Hold drawings within the 60 fps game, as Cuphead does.
- **Rig.** Allow per-bone non-uniform scale and per-frame shape keys for the cheats both Ori and Xrd used: shrunken arms, foreshortening, stretched tails and scarves.
- **Shading and line.**
  - Render flat-lit colour and ink line art plus a normal or shading-mask pass per frame (Dead Cells and Ori).
  - Disable real self-shadowing. Paint the shadow threshold into vertex colour or texture (Xrd), so terminator lines stay designed.
  - Use point-sampled, mip-less line textures only if lines are baked into textures; otherwise render the line pass at final resolution.
- **Runtime cloth vs baked frames.** Ori's warning applies: baked frames cannot change at runtime. Keep the scarf and coat cloth as separate runtime layers attached to sockets exported per frame. This is the same idea as Ori's root-motion export, applied to attach points.

**Sources (A)**
- https://www.gamedeveloper.com/production/video-inside-the-process-and-philosophy-of-animating-i-cuphead-i-
- https://www.gameanim.com/2017/08/18/cupheads-animation-process-philosophy/
- https://www.gameanim.com/tag/cuphead/
- https://unity.com/made-with-unity/cuphead
- https://www.inverse.com/article/36647-xbox-one-cuphead-animation
- https://time.com/4123150/cuphead-preview/
- https://www.gamedeveloper.com/design/the-unique-development-constraints-of-i-cuphead-i-s-painstakingly-hand-drawn-art
- https://gdcvault.com/play/1021791/Animation-Bootcamp-The-Animation-Process
- https://zyzyz.github.io/en/2018/01/GDC2015-Animating-Ori
- https://gdcvault.com/play/1022031/GuiltyGearXrd-s-Art-Style-The
- https://game.watch.impress.co.jp/docs/news/20150307_691725.html
- https://videohighlight.com/v/yhGjCzxJV3E [AI summary of the official talk video]
- https://www.famitsu.com/news/201508/27087024.html
- https://www.gamedeveloper.com/production/art-design-deep-dive-using-a-3d-pipeline-for-2d-animation-in-i-dead-cells-i-
- https://gdcvault.com/play/1021191/Rayman-Legends-The-Design-Process
- https://www.gamespark.jp/article/2014/03/22/47241.html
- https://en.wikipedia.org/wiki/UbiArt_Framework
- https://www.gamedeveloper.com/design/video-how-ubisoft-reinvented-i-rayman-i-
- https://unity.com/case-study/hollow-knight
- https://www.gameinformer.com/2018/10/16/the-making-of-hollow-knight
- https://www.teamcherry.com.au/blog
- https://unity.com/blog/wishfully-planet-of-lana-II
- https://gamingbolt.com/planet-of-lana-2-children-of-the-leaf-interview-art-direction-varied-environments-hybrid-robots-and-more
- https://www.creativebloq.com/3d/video-game-design/why-ghibli-inspired-planet-of-lana-ii-is-working-against-unity-to-achieve-its-unique-2-5d-aesthetic
- https://en.wikipedia.org/wiki/Twelve_basic_principles_of_animation
- https://cartoonresearch.com/index.php/the-partial-and-mostly-lost-history-of-animation-smear-terminology/
- https://en.wikipedia.org/wiki/Walk_cycle
- https://animation.monmouth.edu/instruct/?p=351
- https://blog.animschool.edu/?p=634
- https://www.brianlemay.com/Pages/animationschool/animation/lipsyncbook/timing.html

---

## B. Emotional storytelling: techniques only

### Journey (thatgamecompany): Jenova Chen, "Designing Journey", GDC 2013
- **Arc structure.** Chen aligned the Hero's Journey with a three-act structure and a human lifespan: "a hero's journey that's also a human's life". The arc then set "the mood, colors, and details of each area". A finer emotional arc was mapped to specific gameplay and split into larger and smaller levels.
- **Fixing the summit.** After two years, testers "still weren't experiencing the journey as they'd intended", because the high after the mountain "wasn't enough of a rise from the lowest low".
  - Fix: the mountain level got longer, hundreds of animations were added so the character looks "weak against the wind", and the team kept "continuously slowing down the player's input and dimming the light".
  - Result: 3 of 25 testers had tears in their eyes. "That's how we knew the emotion was working."
- **Restraint.**
  - No usernames or voice chat; partners are anonymous and names appear only after the journey.
  - Infinite resources removed any sense of possession.
  - Collision was removed so players could not shove each other. Helping gets feedback; harming gets none.
  - The world "could not be noisy" and "There could be no guns".
- **Agency at the end.** "Even walking into the light and triggering the end of the game is the player's decision."

### Ori (Moon Studios)
- Thomas Mahler says detailed animation conveys characters' "mood, personality, and intention completely wordlessly". He calls motion capture "stilted and wooden" (GamesRadar interview, reposted on orithegame.com).
- **UNVERIFIED (snippets only).** The E3 2014 room "went quiet" during the prologue. Blind Forest is "a bit inspired by my own mother".

### GRIS (Nomada Studio)
- **Colour as progression.** Conrad Roset's founding idea was "a colorless world that recovered it's color as the player advanced". The game starts black and white, and each chapter adds a colour. Tech director Adrián Cuevas: "The most important thing in the game are the colours."
- **Feel rather than explain.** Cuevas: "what we want you is to feel what Gris is feeling"; "we didn't want to explain it completely". Roset: "We just say what we have to say... and then let the public decide what it means."
- **One continuous illustration.** Roset wanted the game "to feel as a whole illustration", which made repeated assets hard to use.
- **Low friction.** Roger Mendoza: "if there's a puzzle you can probably finish it at the second or third try"; "When the puzzle is more complicated, we give the player options." Source: GamesIndustry.biz, via GoNintendo [secondary].

### Spiritfarer (Thunder Lotus): Nicolas Guérin, creative director
- **Care as mechanics.** The hug became a key way to "reinforce mechanical ways to take care of others".
- **Characters from real experience.** Guérin met people who give and receive care in facilities for the dying. Memories of people the team had lost "ended up being the core identities of Stella and the Spirits".
- **The farewell space.** The Everdoor is a semicircular bridge over water, meant as "a symbolic place of respite and grandeur, neither fear-inducing nor too whimsical".
- **Tone and music.** The goal was death treated in a "cozy and wholesome way", balancing weight with levity. The score mostly supports and rises only at key moments.

### Hollow Knight (Team Cherry)
- The protagonist is silent and nameless. Lore comes from environments, sparse signs and hidden characters.
- Places carry history: the City of Tears has rain past tall windows; the Queen's Gardens are choked with thorns.
- A familiar area changes late in the game. The Infected Crossroads gets orange goo and mutated enemies. William Pellen: "gives you the sense the world is more dynamic and alive than you realized."
- Getting lost is intended. Gibson: "giving them interesting things to stumble on."

### Outer Wilds (Mobius Digital)
- **Knowledge as the only progression.** Alex Beachum: "knowledge being the only real thing of value in this world"; "the only thing you can bring back in time with you is your memories."
- **A world that does not revolve around the player.** "Everything is on its own clock... whether you're there or not."
- **Show, don't tell.** Kelsey Beachum, GDC 2021: an NPC warning about Giant's Deep's cyclones would have "robbed [the player] of a valuable... moment of enlightenment". Found text is placed non-linearly, but "it's not going to be as interesting as getting sucked into a cyclone".
- **Relatable lore.** Loan Verneau: players care when the people in the lore are "going through the same things".

### Transferable techniques for Ochrebound (Recommendation, drawn from the above)
1. Write a one-page emotional curve before level layout, and map each level to a point on it (Journey).
2. Make the low point physical: slower input, less light, heavier animation (Journey). For Ochrebound that could mean wind in the scarf cloth and dimmer gouache.
3. Use colour or palette recovery as visible progress, with no text needed (GRIS).
4. Show loss through a returning place that has changed (Hollow Knight) and through a care verb, such as a hug or a mended thing (Spiritfarer).
5. Let events teach and keep found text second (Outer Wilds).
6. Give the companion or world its own clock (Outer Wilds) so the town feels alive without the player.
7. Remove anything that lets players hurt the bond (Journey's collision and possession). Make no fail state in emotional set pieces (GRIS).

**Sources (B)**
- https://gdcvault.com/play/1017700/Designing
- https://adventuregamers.com/article/designing_journey
- https://adventuregamers.com/article/designing_journey?cp=2
- https://www.orithegame.com/gamesradar-moon-studios-thomas-mahler-on-the-art-science-and-magic-behind-ori-and-the-will-of-the-wisps
- https://whatoplay.com/post/conrad-roset-interview
- https://www.gamereactor.eu/what-does-gris-mean-we-talk-to-nomada-studio/
- https://gonintendo.com/stories/326521-gris-devs-discuss-the-importance-of-making-the-game-s-mechanics-a
- https://www.gamedeveloper.com/design/inside-the-thoughtful-design-of-thunder-lotus-i-spiritfarer-i-
- https://www.gameinformer.com/2018/10/16/the-making-of-hollow-knight
- https://www.gamedeveloper.com/design/live-die-repeat-how-i-outer-wilds-i-piques-curiosity-in-an-ambivalent-solar-system
- https://www.gamedeveloper.com/business/explaining-the-value-of-show-don-t-tell-storytelling-in-i-outer-wilds-i-
- https://gdcvault.com/play/1027008/Independent-Games-Summit-Sparking-Curiosity

---

## C. Nonlinear, "Nolan-style" structure

### C1. Defining devices, with critical and academic sources
1. **Phased timelines, crosscut.** Bordwell says *Following*, *Memento* and *The Prestige* take "a story that could be told in straightforward chronology and [break] it into two or three discrete phases". Markers keep the phases distinct: black frames, film stock, colour. "Eventually all three phases get linked up."
2. **Crosscutting across different time frames.** Traditional crosscutting shows simultaneous action. "Nolan's interest in crosscutting various time frames doesn't quite square with tradition" (Bordwell, Revisiting Inception).
3. **Braiding with offset clocks and one convergence.** *Dunkirk* runs the mole over one week, the sea over one day and the air over one hour.
   - "Nolan avoided block construction and went for braiding." The strands are "laid atop one another and offset".
   - At least once "all three lines converge". After the titles "we get no more explicit markers".
   - Nolan: "three different intertwined storylines... peaking at different moments" (Bordwell, Dunkirk part 2).
4. **Nested stories and multiple deadlines.** The *Inception* climax "intercuts four embedded timelines, all of them framed by a fifth", and uses the climactic deadline "(actually, four of them)". Warning: "it's possible that Nolan has hit a recursive limit. Any more timelines and most viewers will get lost."
5. **Formal choices motivated by the story.** In *Memento*, "a reverse-order plot suppresses our knowledge of the recent past". The amnesiac hero motivates the form, and film noir motivates the sense of doom (Bordwell).
6. **Rule-bound fiction.** Bordwell and Thompson describe Nolan's work as "a continuing experiment with time, crosscutting, and stories within stories", relying on "rule sets" that create distinct worlds (book page). Thompson: in *Inception* "the heist explanation becomes nearly continuous", but the cost is "dissatisfaction at not being able to get close to the characters".
7. **Physical process over backstory.** "Nolan has purged the characters of backstory." Nolan: "Dunkirk is all about physical process, all about tension in the moment, not backstories."
8. **The mind-game / puzzle-film frame (academic).** Elsaesser's features, as relayed by Buckland, include:
   - events that "do not follow cause-effect logic/linear progression";
   - a deluded protagonist whose experience the spectator shares;
   - a protagonist who questions their own identity;
   - a "dramatic plot twist".

   He also names the techniques: "unreliable narrators, the multiple time-lines, unusual point of view structures, unmarked flashbacks... unexpected causal reversals and narrative loops". *Memento* is listed among the films that prompted Buckland's "puzzle film" concept. Elsaesser called the mind-game film "a mode or tendency", not a genre.
9. **Practical grounding.** On *Tenet*, VFX supervisor Andrew Jackson describes Nolan's ranking: in-camera effects first, then a 2D composite of filmed elements, then a CG element in a practical plate, with full CG "always... the last resort".
   - The 747 crash was "almost all in-camera".
   - Reverse-motion stunts were rehearsed by filming and reversing them.
   - "It was very important to Chris that it didn't feel like magic or fantasy."

### C2. Games that used nonlinear structure well
- **Outer Wilds: a time loop with knowledge-gated progression.** Memory is the only thing that persists. The world runs on its own clock. Text is discovered out of order, and the team "carefully gated information" so players are ready to care about it.
- **Braid: the ending recontextualises the story.** Jonathan Blow: "the Epilogue basically requires anyone who's paying attention to reconsider their interpretation." The reveal "was definitely designed to be an emotional or revelatory moment" but "interpretable and analytical"; "the meaning of the fiction is very, very closely related to what you're doing from minute to minute." World 1 is actually the final world (AV Club).
- **Return of the Obra Dinn: frozen moments seen out of order.**
  - The player rebuilds the order of events from the frozen moments.
  - Fates are validated "only in sets of three" so players cannot guess their way through.
  - Ten catalyst events were added as chapters, and the logbook doubles as the timeline. This followed a PAX Australia 2016 demo where "the deaths were presented out of chronological order" and confused players (Wikipedia, citing Eurogamer and RPS) [secondary].
  - Lucas Pope needed "this almost unbroken chain of bodies going back through time"; "you can only tell the story when somebody dies"; he capped the cast at 60 (Game Developer).

### C3. Applying this to a platformer (Recommendation)
- **Two or three phases at most** (Bordwell's limit), each with its own palette or paper tint as the time marker: morning ochre, dusk blue, archival sepia. Ochrebound's "black frames and film stock" can be paper changes.
- **Motivate the order in the fiction.** For example, a mended letter or map gives the order of memories, as Memento's amnesia does.
- **Plant rules early and pay them off late.** One rule-set, stated through play, should make the final reveal readable on a second pass (Braid, Obra Dinn).
- **Batch confirmation.** If players reorder events, confirm deductions in batches, as Obra Dinn's sets of three do, to stop brute-forcing.
- **Keep it physical.** Use real-world tactile process (inking, weaving, kiln) rather than exposition, following Dunkirk and the practical ethos.

**Sources (C)**
- https://www.davidbordwell.net/blog/2010/08/12/revisiting-inception/
- https://davidbordwell.net/blog/2017/08/09/dunkirk-part-2-the-art-film-as-event-movie/
- https://davidbordwell.net/books/nolan.php
- https://radar.brookes.ac.uk/radar/file/04ca24b5-222a-40e2-bbd3-25792899c751/1/Mind%20game%20film%20-%209780415968126%20-%202021%20-%20Buckland.pdf (Buckland, "The Mind-Game Film: Provenance of a Concept", the foreword to Elsaesser 2021)
- https://beforesandafters.com/2020/10/23/heres-how-the-effects-teams-on-tenet-pulled-off-those-crazy-time-bending-scenes/
- https://www.gamedeveloper.com/design/live-die-repeat-how-i-outer-wilds-i-piques-curiosity-in-an-ambivalent-solar-system
- https://avclub.com/game-designer-jonathan-blow-what-we-all-missed-about-b-1798214678
- https://en.wikipedia.org/wiki/Return_of_the_Obra_Dinn
- https://www.gamedeveloper.com/design/for-lucas-pope-i-return-of-the-obra-dinn-i-was-a-bunch-of-appealing-design-problems

---

## D. Typography for a gouache, ink and vellum fantasy UI

**Method.**
- Licence, subsets and axes come from the google/fonts repo (`ofl/<family>/METADATA.pb`, `OFL.txt`) and the Google Fonts family metadata JSON (`fonts.google.com/metadata/fonts`), all fetched 2026-11-20.
- x-height (x/UPM, the height of the letter "x" as a fraction of the em) and the default figure style were **measured** with fontTools 4.68 on the google/fonts TTFs. Variable fonts were instanced at wght 400 and opsz 12; Fraunces was measured at SOFT 0 and WONK 0.
- At the same pixel size, a higher x/UPM means bigger-looking lowercase, which helps small UI text.
- None of the checked OFL headers declares a Reserved Font Name, so a renamed modified build (for example with frozen figures) is permitted. Keep the licence file with the build.

**Unity constraint.** TextMeshPro's `OTL_FeatureTag` enum lists only `kern`, `liga`, `mark` and `mkmk`. So `tnum`, `lnum`, `onum`, `smcp` and `case` will **not** apply at runtime, and you get each font's default figures.
- Workarounds:
  - **Bake the features in.** Make a renamed subset with `tnum`/`lnum` frozen into the default glyphs, for example with a feature-freezing tool or fontTools. The tool choice is a Recommendation.
  - **Use `<mspace=…em>`**, which "gives all characters the same amount of horizontal space".
- **Script shaping (inference, untested).** The enum also implies no exposed contextual shaping features for Arabic joining or Devanagari conjuncts. Treat both scripts as **untested in TMP** until tried.

| Family (designer) | Licence | Axes on Google Fonts | Weights / styles | Subsets | x/UPM (measured) | Default figures (measured) | Numeral features present | Small-size verdict and role |
|---|---|---|---|---|---|---|---|---|
| Fraunces (Undercase Type) | OFL | opsz 9–144, wght 100–900, SOFT 0–100, WONK 0–1 | 100–900 + italics | latin, latin-ext, vietnamese | 0.470 | proportional lining | none (only ss01, case) | **Display.** SOFT controls "wetness or inkiness". WONK switches off at ≤18 opsz. The README warns wonky traits are "less desirable for more continuous reading". |
| Alegreya (Huerta Tipográfica / HT Fonts) | OFL | wght 400–900 | 400–900 + italics; SC sibling | latin(+ext), cyrillic(+ext), greek(+ext), vietnamese | 0.456 | proportional oldstyle | tnum pnum lnum onum smcp c2sc frac | **Text (literary).** Described as "originally intended for literature" with "calligraphic" rhythm. Oldstyle default figures are wrong for a HUD. |
| Alegreya Sans (HT Fonts) | OFL | static | 100, 300, 400, 500, 700, 800, 900 + italics; SC sibling | as Alegreya | 0.461 | proportional oldstyle | tnum pnum lnum onum smcp c2sc frac | **UI.** A humanist sans "with a calligraphic feeling", matching Alegreya. Needs frozen lnum and tnum for counters. |
| Cormorant / Cormorant Garamond (Christian Thalmann) | OFL | wght 300–700 | 300–700 + italics; also Infant, SC, Unicase families | latin(+ext), cyrillic(+ext), vietnamese | 0.386 (lowest measured) | proportional oldstyle | tnum lnum onum smcp zero | **Display only.** Self-described "display type family". Lowercase is too small for UI. |
| IM Fell English (Igino Marini) | OFL | static | 400 + italic only | latin only | 0.458 | proportional oldstyle | none (ss01) | **Prop or diegetic text only.** A revival of the 17th-century Fell types. 352 cmap entries, with no extended Latin beyond basics. |
| Newsreader (Production Type) | OFL | opsz 6–72, wght 200–800 | 200–800 + italics | latin, latin-ext, vietnamese | 0.469 | **tabular lining** | tnum pnum | **Text.** "Continuous on-screen reading". Default figures already suit a HUD. |
| Literata (TypeTogether) | OFL | opsz 7–72, wght 200–900 | 200–900 + italics | latin(+ext), cyrillic(+ext), greek(+ext), vietnamese | **0.507 (highest)** | proportional lining | tnum pnum lnum onum smcp c2sc frac zero | **Text.** "Headline, paragraph, and caption text"; "every-device font". |
| Spectral (Production Type) | OFL | static | 200–800 + italics | latin(+ext), cyrillic(+ext), vietnamese | 0.450 | **tabular lining** | full set incl. smcp zero | **Text, alternative.** "Designed for on-screen performance". Built for Google Docs and Sheets. |
| EB Garamond (Duffner, Pardo) | OFL | wght 400–800 | 400–800 + italics | latin(+ext), cyrillic(+ext), greek(+ext), vietnamese | 0.405 | **tabular lining** | full set | **Display or long text at larger sizes.** A Garamond revival from the 1592 Berner specimen. Small x-height. |
| Atkinson Hyperlegible Next (Braille Institute, ADW, Letters From Sweden) | OFL | wght 200–800 | 200–800 + italics; Mono sibling | latin, latin-ext ("over 150 languages") | 0.496 | proportional lining | tnum pnum frac case | **Accessibility fallback.** "Designed to improve legibility... for individuals with low vision". Confusable characters (1 I l, O 0) are "distinctly different". |
| Source Serif 4 (Grießhammer), reference | OFL | opsz 8–60, wght 200–900 | 200–900 + italics | latin(+ext), cyrillic(+ext), greek, vietnamese | 0.497 | tabular lining | full set | A neutral fallback text serif with optical sizes. |

**Devanagari and Arabic.** None of the families above includes them. OFL options on Google Fonts:
- **Devanagari:**
  - Eczar (Rosetta / Vaibhav Singh): Devanagari + Latin + Greek, wght 400–800, x/UPM 0.468, proportional lining figures.
  - Tiro Devanagari Hindi (Tiro Typeworks: John Hudson, Fiona Ross): 400 and italic.
  - Noto Serif Devanagari: wdth 62.5–100, wght 100–900.
- **Arabic:** Amiri (Khaled Hosny): 400/700 + italics. Noto Naskh Arabic: wght 400–700.
- Shaping must be tested in TMP first (see the constraint above).

### Recommended four-part system (Recommendation)
1. **Display** (title, chapter cards, boss names, at 48 px and up at 1080p): **Fraunces**.
   - opsz 72–144, wght 500–700, SOFT 50–100 for ink bleed that suits dip-pen and gouache.
   - WONK on for the logo and title words only.
   - Never use it for essential information at small sizes.
   - Alternative "printed relic" voice: IM Fell English, for in-world posters and letters only.
2. **Text** (dialogue, letters, lore, default subtitles): **Literata**.
   - Set opsz to the rendered size (TMP renders one static instance per font asset, so bake one instance around opsz 12–16 for body and one around 24–36 for headings).
   - Weights 400 and 600; italic for in-world voice.
   - It had the tallest measured lowercase and is designed for "caption text".
   - If art direction wants more pen in the text, swap to Alegreya and accept a smaller x-height and oldstyle figures.
3. **UI and numerals** (menus, settings, button prompts, HUD counters): **Alegreya Sans**, as a renamed build with lining tabular figures as the default (frozen `lnum`+`tnum`). Weights 500 and 700. The calligraphic sans pairs with the serif tier in spirit.
   - If no build step is wanted, use Newsreader or Spectral numerals, which are tabular lining by default, or `<mspace>`.
4. **Accessibility fallback** (a "Legible text" option): **Atkinson Hyperlegible Next**, replacing the Text and UI tiers together, with size scaling.
   - The display tier stays decorative, so every display string must also exist in a fallback-rendered form.
   - The Mono sibling can serve numerals if alignment matters.

**Sources (D)**
- https://fonts.google.com/metadata/fonts (family metadata JSON: axes, subsets, styles)
- https://github.com/google/fonts/tree/main/ofl (METADATA.pb, DESCRIPTION.en_us.html, OFL.txt and TTFs for fraunces, alegreya, alegreyasans, cormorant, cormorantgaramond, imfellenglish, newsreader, literata, spectral, ebgaramond, atkinsonhyperlegiblenext, sourceserif4, eczar, tirodevanagarihindi, amiri, notonaskharabic, notoserifdevanagari)
- https://fonts.google.com/specimen/Fraunces · https://fonts.google.com/specimen/Literata · https://fonts.google.com/specimen/Alegreya+Sans · https://fonts.google.com/specimen/Atkinson+Hyperlegible+Next (human-readable specimen pages, not fetched; the data above came from the metadata JSON and the repo)
- https://github.com/undercasetype/Fraunces
- https://www.productiontype.com/family/spectral
- https://www.brailleinstitute.org/freefont/
- https://docs.unity3d.com/Packages/com.unity.ugui@2.0/api/UnityEngine.TextCore.OTL_FeatureTag.html
- https://docs.unity3d.com/Packages/com.unity.textmeshpro@4.0/manual/RichTextMonospace.html

---

## E. Game accessibility (gameaccessibilityguidelines.com) for a platformer menu and HUD

**Basic tier items that apply**
- **Text size.** "Use an easily readable default font size": "28px minimum when viewed on a 1080p screen... a minimum rather than a target". Letting players choose the size is "the ideal solution".
- **Contrast.** "Provide high contrast between text/UI and background": aim for "at least 4.5:1". Prefer a plain backing; otherwise use "prominent outlines and shadows".
- **Subtitles.**
  - Present them clearly: "no smaller than 46px@1080p", mixed case, on a solid or semi-opaque backing, "no more than 40 characters per line, and two lines", at the bottom or middle with no UI overlap.
  - "Art direction should not take precedence over readability."
  - Also provide subtitles for all important speech.
- **Colour.** "Ensure no essential information is conveyed by a fixed colour alone."
  - Red/green deficiency affects "around 8-10% of males".
  - Back colour up with a symbol, shape or pattern. Orange vs blue works for the three common types.
  - Whole-palette filters are "a blunt instrument". Test the most severe form with a simulator such as Colour Oracle.
- **Remapping.** "Allow controls to be remapped / reconfigured": offer presets plus a "custom" full remap, prompts that "reflect the current mapping", and settings "where players expect to find them". "System level remap is provided as a safety net, not as a substitute."
- **Controller parity.** "Ensure that all areas of the user interface can be accessed using the same input method as the gameplay". One quoted failure is menus that work with the D-pad but not the sticks.
- **Flicker.** "Avoid flickering images and repetitive patterns":
  - no "more than three flashes in a single second, covering 25%+ of the screen";
  - moving repeated patterns must stay under 25% of the screen, static ones under 40%;
  - no more than 8 static or 5 moving high-contrast stripes;
  - do not call a setting "epilepsy safe".
- **Other basics:**
  - Let players progress text at their own pace.
  - Allow starting without deep menus.
  - Use simple, clear language and formatting.
  - Provide separate volume sliders for effects, speech and music.
  - Add a game-speed option, a haptics toggle, and a wide choice of difficulty.
  - Save all settings.
  - Describe the accessibility features in-game and on the store page.

**Intermediate tier items that apply**
- **Background movement.** "Provide an option to turn off / hide background movement", for distraction and attention conditions such as ADHD. For Ochrebound this should cover parallax foliage, crowds and drifting dust (Recommendation).
- **Interface layout.** "Allow interfaces to be resized" and "...rearranged".
- **Contrast and colour options.** "Provide a choice of text colour, low/high contrast choice as a minimum" and "Provide an option to adjust contrast".
- **Inputs:**
  - "Avoid / provide alternatives to requiring buttons to be held down".
  - "Avoid repeated inputs (button-mashing/quick time events)".
  - "Ensure that all key actions can be carried out by digital controls".
- **Subtitle extras:**
  - "Allow subtitle/caption presentation to be customised".
  - "Ensure subtitles/captions are or can be turned on before any sound is played".
  - "Provide a visual indication of who is currently speaking".
  - "Provide captions or visuals for significant background sounds".
- **Reminders and placement:**
  - "Indicate / allow reminder of controls during gameplay".
  - "Indicate / allow reminder of current objectives".
  - "Avoid placing essential temporary information outside the player's eye-line".
- **Practice and difficulty:**
  - "Include a means of practicing without failure".
  - "Allow difficulty level to be altered during gameplay".
  - "Offer a means to bypass gameplay elements that aren't part of the core mechanic".
  - "Include assist modes".
- **Playtesting.** "Include some people with impairments amongst play-testing participants."

**Ochrebound HUD and menu checklist (Recommendation, from the above)**
- 28 px at 1080p as the smallest UI string.
- Subtitles at 46 px or more, on a vellum-tinted plate with an ink outline, checked at 4.5:1 or better against the brightest gouache sky.
- Every colour-coded pickup or hazard also gets a distinct ink glyph.
- A visible focus ring on every menu item, reachable by D-pad *and* stick.
- Full remap with live prompt glyphs.
- Separate "screen flash effects", "camera shake" and "background motion" toggles, named for what they do.
- A text-speed setting.
- Atkinson Hyperlegible Next as the "Legible text" option.

**Sources (E)**
- https://gameaccessibilityguidelines.com/basic/
- https://gameaccessibilityguidelines.com/intermediate/
- https://gameaccessibilityguidelines.com/use-an-easily-readable-default-font-size/
- https://gameaccessibilityguidelines.com/provide-high-contrast-between-text-ui-and-background/
- https://gameaccessibilityguidelines.com/if-any-subtitles-captions-are-used-present-them-in-a-clear-easy-to-read-way/
- https://gameaccessibilityguidelines.com/avoid-flickering-images-and-repetitive-patterns/
- https://gameaccessibilityguidelines.com/ensure-no-essential-information-is-conveyed-by-a-fixed-colour-alone/
- https://gameaccessibilityguidelines.com/allow-controls-to-be-remapped-reconfigured/
- https://gameaccessibilityguidelines.com/provide-an-option-to-turn-off-hide-background-movement/
- https://gameaccessibilityguidelines.com/ensure-that-all-areas-of-the-user-interface-can-be-accessed-using-the-same-input-method-as-the-gameplay/

---

## Open items worth a follow-up
- **Talk videos not watched** (all on GDC's YouTube channel): Cuphead (RmGb-jU3uVQ), Guilty Gear Xrd (yhGjCzxJV3E) and Rayman (p-8eNkUCvnw). The Xrd handout PDF (ggxrd.com) was unreachable. The Xrd details above marked [secondary] should be confirmed against the video.
- **Williams numbers.** The *Animator's Survival Kit* run and walk numbers need a physical copy of the book.
- **Rayman foliage.** Rayman Legends' foliage and environment animation remains UNVERIFIED.
- **Hollow Knight layers.** Hollow Knight's parallax layer counts are unpublished in any primary source found.
- **Planet of Lana II budgets.** Its frame-time budgets (ms) and draw-call numbers are unpublished.
- **TMP shaping test.** Test Devanagari and Arabic shaping in the project's TMP or uGUI version before committing to those scripts.
