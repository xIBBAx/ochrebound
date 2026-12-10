# Handoff: Chapters 1 to 5, The Desk Wakes to The Smooth Page, and the quarter's night (10 Dec 2026)

> **Status:** on `main` (fast-forwarded from the cloud agent's working branch, every commit kept; that branch is
> deleted), compiled for the editor and for WebGL in the cloud check, Core tests green. **Not yet run in the Unity
> editor, not built, not deployed.** A push to `main` runs only the GitHub checks; the live site still serves the last
> build deployed from the laptop. Everything below the "Local steps" heading is for the owner's machine and is to be run
> only when the owner asks for local Unity tests and a deploy.

## What came in

| Commit | What it is |
| --- | --- |
| `b3c5ccb6` | The M2 night pass rebuilt (moonlit walls, giants' ink edge only at the outline) |
| `627278de` | Chapter 1's story engine in Core, engine-free: the story's beats, the Desk lesson as a proposal with its review and verdicts, every line of the chapter, the Last Hour's folios, 14 EditMode tests |
| `717db6e0` | `tools/qa/cloud_check/`: compiles every assembly against the Unity 6.6 editor's managed assemblies, no licence |
| `f3c65c54` | Chapter 1 playable in the street, the Last Hour in the world and the Field Ledger, STORY on the title, `ChapterOneTests`, docs |
| `c480490b` | Chapters 2 and 3 playable after it: Hesper's sum and Orrin's index at the Desk, the town building what they got right, seals II and III, `LessonTests` (8), two more `ChapterOneTests`, docs |
| `e64dbc51` | The High Parapet's lit windows re-picked on the painting (87, none in the sky), brighter, lit from dusk, with warm air over the lit clusters; `VistaWindowTests` |
| `7a57e53a` | The street's lit windows: every light moved onto its measured window, lit only through the painted opening (glass, lattice, shutter gaps), brighter, lit from dusk, six more windows lit; `StreetWindowTests` |
| `5935261d` | Chapter 4, "What the gauge kept": Saba's watering at the dye vats, the Desk's first four-change page, seal IV; the First Pillar's path set at five seals; three more `LessonTests`, one more `ChapterOneTests` |
| `ec1f88de` | Chapter 5, "The smooth page": the Desk's second way of reading (a page traced line by line to its sources), the siblings' first real disagreement, the crossed-out line, seal V and the Second Pillar tuned in the ledger; four more `LessonTests`, one more `ChapterOneTests` |
| `96e3d5df` | The quarter's night, house by house: every lit street window keeps its household's hours (the lamps going out one by one, the bakers up before the light), someone seen crossing the lit rooms, and a better lamp for Hesper, Orrin and Saba once they have built what they learned; `TownNightTests` (11), one more `StreetWindowTests` |

### The player-facing change

- **The hatch.** Reading the orphan page (Noor's hand, by the Walled-Up Arch) opens a hatch beside the press and
  takes Comma off her stack; one "yowl" news slip tells the player, wherever they are.
- **The Listening Desk** (`Runtime/Game/Story/ListeningDesk.cs`): a full-screen cellar page drawn in code, in the
  menu's own type and inks. Arrival, greeting, Kai's tally, the reading (ask / press / strike each change, then send
  it back), the page's answer, the Proof-Seal held down, the page in Noor's hand, and a quiet revisit afterwards.
  `Esc` climbs back up at any moment and the next visit picks up where the story stands.
- **The first Proof-Seal** is recorded in `progress.ochre` as the seal the Atelier's tunic and coat have always
  asked for. Nothing else in the economy changes.
- **The Last Hour** (`FolioReader.cs`, `StreetInspections.Story.cs`): after the chapter, four folded pages at the
  well, the dye-makers' stair (day), the smithy door (night) and the Scar, always read backwards (11.58 first).
- **Field Ledger:** a third tab, *The Last Hour*, once the lesson is done: the seal, the Desk, the orphan page and the
  folios found.
- **Title:** STORY's leaf now begins Chapter 1 (its word reads Begin / Continue / Return to the Desk); the web title's
  Story leaf gains a **Chapter 1** button that goes straight in (`straightIn("chapter-1")`, no film). WANDER is
  unchanged and reaches the hatch the organic way.

### Where it is kept

`story.ochre` beside `progress.ochre` (same hardened `SaveStore`; the web flushes it through `WebSync`). The editor
keeps the story in memory only, so a test or a Play in the editor never touches the owner's save. QA jumps:
`-ochre-story ch1.hatch` (or any beat, or `fresh`) on desktop; `?ochre-story=ch1.hatch` on the web, honoured only on
localhost or with the QA token (the public page strips `ochre-` parameters). Beats: `smooth.all`, `orphan.read`,
`ch1.hatch`, `ch1.desk`, `ch1.lesson`, `ch1.done`, `folio.<well|forge|steps|scar>`.

### Files touched outside the new ones

`MenuRoot.cs` (Blocking includes the Desk and the reader; STORY leaf; `chapter-1` page mode), `PauseMenu.cs` (no
pause on the Esc that shut the Desk), `FieldLedger.cs` (third tab), `StreetInspections.cs` (hidden sites, story
hooks), `StreetInspections.SmoothPages.cs` (`AddOrphan(drop)`), `CommaCat.cs` and `NightOfTheBasin.cs` (Comma's
presence fade, applied every frame by the night system), `webgl_living.html` (Chapter 1 button),
`LiveStreetTests.cs` (Setup sandboxes the story, since checking the smooth pages now walks it to the hatch),
`copy_audit.py` (the new files' slip titles and headings count as headings).

### Chapters 2 and 3 (`c480490b`)

- **Lessons as data** (`Runtime/Core/Story/DeskLessons.cs`): Chapter 1 wrapped as lesson One; lesson Two, Hesper's
  sum for the dye cart (her multiplication slip, the true total against her sand sacks, and the Desk's guess: a span
  rating of 900 kg written over the one thing she tested); lesson Three, Orrin's index (two notices numbered 3, a
  plainer word, and the Desk's guess: Hesper's name "corrected" to a commoner spelling). `DeskSession` reads whichever
  lesson the story stands at; with nothing brought down, the Desk only listens. The Desk's three fixed rituals are
  shared constants on `DeskChapter`.
- **The story line** (`StoryLedger.cs`): one ordered line through `ch2.asked`, `ch2.desk`, `ch2.lesson`, `ch2.done`,
  `ch2.built`, then the same for `ch3`. A beat is refused unless the one before it is recorded.
- **The street** (`StreetInspections.Story.cs`): a new place on the Shared Bridge's walkway (x 9.05) with Hesper's
  chalk and her page under a stone (both drawn in code, shown only while she is asking); E reads it, E again takes the
  page. Orrin asks at the press once the braces are in (day: aloud; night: a note on the cold platen); E twice copies
  the index. When the Desk closes on a true page a news slip carries the town's answer, and the work is finished 75 s
  later once the children are 12 m off (210 s at most), with a second news slip. A chapter closed last session is
  built on the next load. The hatch, the Atlas and the arch read differently as the story moves.
- **Progress** (`StoryService.cs`): each lesson's seal (`ProofSealEarned`) and the braced bridge (the catalog's own
  `WorldEvent`) go into `progress.ochre`, never from a sandbox. The title's word reads *Continue* while a page is
  waiting.
- **Field Ledger:** the Last Hour page shows a print for each seal pressed, the newest named, and Kai's tally follows
  the latest chapter.
- **QA:** `StreetInspections.Building`, `FinishWorkNow()`, `TakeHespersPage()`, `CopyOrrinsIndex()`, and jumps such as
  `-ochre-story ch2.asked` or `ch3.done`. A jump to `ch2.done` or `ch3.done` comes up built, as a reload would.

### The High Parapet's lit windows (`e64dbc51`)

From the parapet at night the town's lights did not match its houses: of the 55 windows in
`art/spec/world/night_vista_windows.json`, five hung in the sky through the painting's cut-out skyline and about twenty
more sat on blank plaster, roof tiles or cypresses. The painting's own registration was right; the list was wrong.

- **`VistaWindows.cs`** (new, Game): 87 windows read off the painting window by window, in its own pixels (7923 x
  1781, y from the top), with doors and arches added by hand, and 7 clusters of warm air over the lit houses. Every
  centre is on an opaque pixel of the painting.
- **`NightOfTheBasin.BuildVistaWindows()`** builds them when the scene starts, as children of the painting (so the
  camera's glide on the terrace cannot slide them off their windows), and destroys whatever the scene baked. No rebake
  is needed for the fix to show. The glow and pane drawings and the additive material are copied from the night's own
  lights.
- **Brighter:** spill 0.46 (far 0.34) instead of 0.28 (0.22), pane 0.80 (0.62) instead of 0.58 (0.44), heart 0.90
  (0.70) instead of 0.66 (0.48); far windows are drawn at least 8 x 12 painting pixels so they read as points of
  light; the warm air is 0.12 over each cluster, breathing slowly.
- **Lit from dusk:** the vista follows the street's lamp weight (about half its night glow when the light goes amber),
  not only full night.
- **`NightBuilder`** no longer bakes vista windows (it still wires `VistaPainting`); the old JSON is removed.
- **`VistaWindowTests`** (EditMode, 3): the table is whole and inside the painting, the grid is the painting's sprite
  (7923 x 1781, pivot bottom-left), and every window is on paint. The last one fails on the old list's five sky lights.

### The street's lit windows (`7a57e53a`)

In the street at night the windows' light did not match the windows either. The fourteen lights in
`art/spec/world/night_lights.json` sat roughly on their windows, but not exactly: the printer's lit rectangle hung 16 cm
above its window (the bottom of the lattice stayed dark), the potter's shutters were lit 11 cm to the right in a box too
tall and too narrow, the smith's shutters 8 cm high, the banked oven's glow too wide. And every light was a flat
amber rectangle laid over arched, latticed and shuttered windows, so the frames, the bars and the shutter boards glowed
as much as the glass. Only about half the street's windows were lit at all.

- **`StreetWindows.cs`** (new, Game): 20 lights measured on the panel paintings themselves (each window boxed on a 5 cm
  grid, its dark opening found), in the planes' own metres: the 14 baked ones moved onto their windows, and six the
  bake had left dark (the arched window over the well's passage on L4; on the far terrace the green-shuttered window,
  the two small windows by the steps, the east court's shuttered window and the grilled window by the arch door). Each
  window carries its opening's brightness ramp, read on the painting.
- **`Resources/Shaders/OchreNightPane.shader`** (new): the lit pane is a quad a little larger than the opening that adds
  light only where the panel painting under it is dark, so the light takes the window's own shape: through the
  printer's lattice, between the mullions, in the gaps round closed shutters. A door gets light only round its edges,
  most along the sill. Soft at the quad's edges, additive like the other night glows. The painting is read in display
  values (the project is linear, the panels sRGB), as the ramps were measured.
- **`NightOfTheBasin.BuildStreetWindows()`** does it when the scene starts: moves each baked spill and pane onto its
  window, turns the pane into the shaped quad, moves the light's pool on the paving with it, and adds the missing
  windows on their planes. No rebake is needed. If the shader is missing or cannot run, the old rectangles stay (moved
  onto their windows) and nothing is added; the console says so.
- **Brighter:** pane 0.95 (shutters 0.90, the door 1.0) where it was 0.10 to 0.38 over the whole rectangle; spill on
  the wall 0.20 to 0.24 where it was 0.08 to 0.18; the oven 0.36.
- **Lit from dusk:** the street's windows follow the lamps' weight, as the vista's do (about half their night glow when
  the light goes amber), instead of waiting for full night while the lanterns were already lit. The pools on the paving
  still come with the night.
- **`night_lights.json`** carries the measured boxes now, so a rebake agrees with the table (two far-terrace lights are
  windows, not shutters); `NightBuilder` only notes where the runtime takes them.
- **`StreetWindowTests`** (EditMode, 5): the table is whole; the panels are where the scene has them (read from the
  scene file: plane, painting, position, scale 1, not flipped, pivot bottom-left); every window is on its painting and
  its box holds a dark opening (8 to 97 % of it); the baked list agrees with the table; the shader loads and reads the
  painting in display values. `LiveStreetTests`' night test now also asks for 6 added windows and 19 shaped ones.

### Chapter 4, What the gauge kept (`5935261d`)

The last of "Things that hold weight" (docs/STORY.md): a watering schedule Saba can measure.

- **Who asks.** Once Orrin's index is pegged, Saba hears the Desk can file. About 26 s later (only if the children are
  not already at the vats) her voice carries down the street, "Orrin! If it can file, it can measure.", and a page goes
  up on the drying frame's post by the dye vats, numbered 212 in the corner. The vats are a new place to read from the
  start (x 40.62, reach 0.72: clear of the potter, 39.71, and of the stair's reach, 41.85). E reads the page, E again
  takes it (`ch4.asked`).
- **The page.** Her gauge is read and emptied every morning; nobody read it on Thursday, so Friday's 4 mm holds two days,
  and she wrote so. Her week (12 mm), her shortfall (8 mm) and her area (15 m²) are right; her litres reuse last week's
  shortfall (6 × 15 = 90) and her trips follow them (9). The Desk proposes four changes for the first time: the litres
  (120) and the trips (12), which depend on each other; a harmless reordering; and its guess, which fills Thursday with
  the other days' average. Pressed, the guess writes a reading nobody took and counts Thursday's rain twice, because the
  gauge had already kept it in Friday. Its "where from" says so: "Nothing anyone read."
- **The town builds.** When the Desk closes on a true page the street hears Saba find her own mistake ("Twelve. Not
  nine. Who wrote me nine?" A pause. "I did."). Three watering cans stand filled by the vats while the trips are carried
  up the stair, on the same clock as the braces and the index; then the cans are gone and her slate hangs where the page
  was, the week chalked on it with Thursday ringed and still not read (`ch4.built`). A chapter closed on the last visit is
  carried by the next. The Atlas then shows the parents' rain notes: a dash for every missed day, never a number.
- **The Desk** lays out four changes in the same vellum by setting the page and the rows a little closer when there are
  more than three (`ListeningDesk.Layout`). The hatch, the Field Ledger's tally and the seal stack know the fourth.
- **Seals and the Pillars.** The First Pillar's path is five chapters (docs/STORY.md: Chapter 5 is "the end of the First
  Pillar path", and its seals tune the Second Pillar), so the progress catalog now holds `seal_claude_1` to `_5` and the
  Second Pillar asks for all five (`Catalog.FirstPillarSeals`); the Third asks for those and the Second's three. No save
  can hold a Pillar unlock yet (nothing in the game records one), so no save becomes invalid. The economy's breadth-first
  search now explores 106,496 states (26,624 before), every one with a non-negative balance and every Pillar reachable;
  its state key was widened to hold eleven seals.
- **Drawn in code:** Saba's page (pinned with an ochre-headed pin, lifting in the wind, still with Reduced Motion), her
  slate (oak frame on a cord, four lines of chalk over last week's haze) and the watering can (galvanised, a D handle,
  a spout rising to its rose, outlined in the street's ink). No new image files.
- **Tests.** `LessonTests` (11): Saba's week is checked from her own page (Thursday blank, Friday holding two days, the
  litres and trips following her lines, the guess being the other days' average and over-counting the week), the two
  needed changes depending on each other, the chapter walked to the fourth seal, and the whole First Pillar path tuning
  the second. `ChapterOneTests.SabaAsksAtTheVatsAndHerSlateKeepsThursdayBlank` walks it in the street.

### Chapter 5, The smooth page (`ec1f88de`)

The end of the First Pillar's path (docs/STORY.md): a page claiming to be in Noor's hand, dated after the fire.

- **Who brings it.** Once Saba's slate is up, a page comes under the Presshouse door in the night. About 28 s later
  (unless the children are already at the press) Orrin calls them in, "Come and see what the cat is asleep on.", and a
  sheet whiter than any in the quarter hangs over the front of Comma's stack, under her. E on the press reads it, E again
  takes it (`ch5.asked`). At night it is under the cold platen with Orrin's note, "Not mine to read." The hatch's slip
  points at the press while it waits.
- **The fight.** On the steps down, Ishia says it is her mother's hand; Kai says every g is the same g, and Noor never
  wrote the same g twice. "You don't want it to be her." "I want it more than you do. That's why I'm checking it."
- **The Desk's second way of reading** (`Provenance.cs`, `Trace`; `ListeningDesk.Trace.cs`). No proposal: the page's five
  lines are the rows, and each is traced to where it came from among the pages the children have read: Hesper's page,
  Orrin's board, Saba's page 212, the page by the arch, only the Desk's struck guesses, or nowhere they have read. The
  chosen line opens one page at a time beside it ("Compare it with « ORRIN'S BOARD »", left and right to turn), shown
  in full so the line can be compared word for word; E writes that page in the margin, in rubric, and the reading moves
  on to the next bare line. LAY IT OUT sends it once every line has a note. A wrong note comes back struck through, with
  its line chosen and one of the siblings saying what is wrong with that note only; the others stay as written.
- **What it shows.** The page is the arch page's first line, notice one from Orrin's board, and two lines only the Desk
  ever proposed and the children struck (Hester Quill and a 900 kg rating; a Thursday reading of 3): no page in the
  quarter holds them. "Then something reads this roll as I do. It kept what you struck, and left what you kept." The
  fifth line, "Finish the Gloss. It was always yours.", is crossed out and comes from nowhere, and copies never keep a
  crossing-out. The coda asks what a gloss is: "A note in a margin that says where a line came from." "Like the ones we
  just wrote."
- **Fair by construction.** Each line carries the words that tie it to its source; `Provenance.Validate` and
  `LessonTests.EveryLineOfTheSmoothPageHasExactlyOneSourceACarefulReaderCanFind` check that exactly one page holds all of
  them (none for the crossed line), that the sources are the very pages read in Chapters 1 to 4, and that the Desk's
  guesses appear in no true page. The answer is always found by reading, never guessed.
- **The Second Pillar.** Pressing seal V records the fifth First Pillar seal, and with it the progress ledger's first
  Pillar unlock, the Second Pillar's (`StoryService.Record`, from the lesson's `Tunes`, `StoryBeats.SecondPillar`); the
  ledger refuses it unless all five seals are kept. When
  the Desk closes the street hears one shutter of the Octagonal Spire, shut since the fire, bang open and stay open.
  Orrin pins the traced page on the wall beside his press, next to the notice he already keeps there, and adds "Not
  ours." under the crossed line. The Field Ledger's tally knows the fifth print.
- **Drawn in code:** the smooth sheet on Comma's stack (cold, even white with no grain, two rows of identical loops) and
  the traced page on the press's wall (rubric notes in the margin, the last row struck through, a pin). Both are placed by
  the painting's own drawings: the "Still" sprites of Comma's book and the press's book, so they follow the builder.
- **Tests.** `LessonTests` (15): the smooth page's fairness checked independently of `Validate`; a trace true only with
  every source right, naming the first wrong one; Chapter 5 walked from the page to the fifth seal through a wrong note
  and back; each wrong note answered by its own line; the story one line through five chapters; the Second Pillar tuned
  on the path's last seal and only then. `ChapterOneTests.TheSmoothPageIsTracedLineByLineAndTheSpiresShutterOpens` plays
  it in the street with the arrows and E.

### The quarter's night, house by house (`96e3d5df`)

The street's night was lit and then frozen: every window burned from dusk to dawn at the same strength, and the only life
behind them was a uniform dimming now and then. docs/STORY.md promised more: "a better lamp in a window", made by the
people who learned something.

- **`TownNight.cs`** (new, Core, engine-free): a household behind each of the 19 lit windows (the banked oven is no one's
  lamp), each with the hour its lamp is lit (the potters' upstairs window only after the shop is shut), put out, and lit
  again before the morning (the bakers at 03:40, the east court, the hillside cottage, the smith). One lamp is always
  left burning behind the round house door and the scribe copies until 04:15, so the street is never all dark. The
  town's hour is the player's own clock when the hour follows it ("As outside"); with the Night chosen by hand it starts
  at 21:00 and runs at 0.75 minutes a second, so the whole arc (the first lamp out after about 33 s, the bakers up at
  about 9 min) plays and then holds at 04:40. A night brought on again starts again at nine. QA stills can fix the hour:
  `-ochre-town-minute=23:30`.
- **Someone in the room.** `TownNight.FigureAt` is each window's own deterministic schedule: about one figure every
  minute and a half, most crossing the room, some coming to the glass to stand 2.5 to 5 s and look out, each entering
  and leaving wholly outside the lit pane. Going to bed: someone walks to the lamp (1.5 s), stands at it (0.7 s), and the
  light goes down while they are there (1.1 s). Getting up: the wick takes with a small flare, they stand a moment, and
  walk off. Only windows at least three tenths of a person wide get figures (11 of 19; not shutters, slits or the door);
  the others keep the old breath of shadow. A figure already in the room when a window comes into the light is never
  shown. Reduced Motion keeps the hours (a lamp only goes down or comes up) and shows nobody walking.
- **`OchreNightPane.shader`**: `_Figure` (where, the step's bob, how much shows) and `_FigureQuad` (the quad's size, the
  person's height on that plane, the head's height) take a soft silhouette (head a little taller than wide, shoulders,
  body, a smooth neck) out of the lit opening, at 82 %, so the room's light still wraps it. A person is 0.72 plane units
  tall on L4 and 0.56 on L3 (from the painted doors and windows); `TownNight.HeadY` puts the head in the glass for any
  window, never under the lintel or sunk below the sill.
- **The better lamp.** After `ch2.built`, `ch3.built` and `ch4.built`: the crane house (Hesper's crew; the house with the
  cranes is the natural home for the bridge crew, an assignment the owner can move), the Presshouse window (Orrin), the
  small window over the steps (Saba, by the dye beds). Each burns 1.28 times as bright, whiter (pane 1.00, 0.84, 0.58;
  spill 1.00, 0.66, 0.34), with a third of the flicker, its pool brighter too, and stays up later (01:10, 01:40, 00:50).
  The first night each is seen lit on screen, with nothing else open, the street whispers it once (`Postcard.Whisper`),
  a few seconds apart.
- **`NightOfTheBasin.Households.cs`** (new partial; `NightOfTheBasin` is now `partial`): builds the households from
  `BuildStreetWindows`, runs the hours in `WindowLife` (a jump of the clock, such as the hour changed by hand, sets the
  windows as they are at the new hour, without everyone walking to their lamps at once), drives the figures, and shows
  the QA counters `TownClock`, `HouseholdCount`, `HouseholdsLit`, `BetterLamps`, `FiguresSeen`, `LampsPutOut`.
- **Tests.** `TownNightTests` (11, Core, run in the cloud): every household one window with sensible hours; never fewer
  than two lamps from 16:00 to 07:30 under every combination of better lamps; no two lamps change within ten minutes;
  the potters go upstairs; nobody in bed when the night falls on any day of the year (against `HourClock`); the bakers
  first to bed, first up, and up while it is still night every day of the year; the better lamps later but never the
  last; the player's night reaching its first bedtime after 30 to 60 s and the bakers within ten minutes, only forward,
  then holding; 12 hours of figures in four window sizes with none entering or leaving inside the pane, none jumping,
  about 0.7 a minute, some visits; head heights; going to bed and getting up whole, never flaring on the way out, nobody
  walking under Reduced Motion. `StreetWindowTests.EveryLitWindowHasAHousehold` ties the names to the street's table.
  `LiveStreetTests`' night test now asks for 19 households, the lamps lit as the night falls, and the town's night
  running on.

## Checked in the cloud

| Check | Result |
| --- | --- |
| `tools/qa/cloud_check/check.sh`, editor variant | Core, Game, Editor, Tests.EditMode (31 files, with `VistaWindowTests`, `StreetWindowTests` and `TownNightTests`), Tests.PlayMode: 0 errors (1 earlier warning in `WorldSoundscape.cs`) |
| Same, WebGL variant | Core, Game: 0 errors, 0 warnings |
| Core tests on .NET 8 | 124 / 124 passed (98 before Chapter 2, `LessonTests`' 15, `TownNightTests`' 11) |
| Economy exploration (`EveryReachableEconomyStateKeepsEveryPillarReachable`) | 106,496 reachable states with the First Pillar at five seals, every invariant held |
| Saba's page, cans and slate over the painting (Python, the sprites drawn as the C# draws them, at the painting's scale) | On the drying frame's post and in front of the red vat; the can reads as a watering can, the slate as chalk |
| The smooth sheet and the traced page over Comma's and the press's books (Python, the same drawing and placement) | The sheet hangs over the stack's front edge clear of the cat; the traced page sits on the dark boards beside Orrin's notice |
| The Desk's tracing page laid out with the real Cormorant faces (Python, every line chosen with every source shown) | Tallest case 530 of the vellum's 690 units; the margin notes clear of the lines |
| Glyphs of every new line against the four serif atlases | All present (« and » included) |
| `copy_audit.py` | 0 findings |
| `docs_media_audit.py` | All passed, 0 em dashes, meta pairing clean |
| Vista windows against the painting (Python, the same test as `VistaWindowTests`) | 87 / 87 on paint; the old list: 5 of 55 in the sky |
| Someone in each window (Python, the shader's silhouette over the real panels, standing and mid-crossing) | Reads as a person from the chest up in all 11 figure windows on both planes; head in the glass, shoulders wider than the head |
| The lane at 21:00, 22:10, 23:30 and 03:50 (Python, the hours of `TownNight` over the L4 panels) | The lamps go out as the table says; at 03:50 the scribe, the round house door and the bakers |
| Household names against `StreetWindows` (Python, the same check as `EveryLitWindowHasAHousehold`) | 19 / 19; only the banked oven has none |
| Street windows against their panels (Python, the same reading as `StreetWindowTests`) | 20 / 20 on paint; dark opening 11 % (shutters) to 65 % (the printer's lattice) of each box; the scene's panels read as the test reads them |

## Not yet checked (needs the editor)

1. **`ChapterOneTests` and `LiveStreetTests` have never run.** They compile against the real APIs; their timings
   (unscaled waits, 3-frame key taps) follow `LiveStreetTests`' own patterns, but a first run may need a wait or a
   tap count adjusted.
2. **The Desk and the folio reader have never been seen rendered.** The layout is computed for 1920x1080 reference
   with the player's UI scale; check 1280x720, 4:3 and 21:9, UI scale 0.9 and 1.3, and Reduced Motion (the seal's
   shake held still).
3. **Comma's fade** now goes through `NightOfTheBasin.ApplyComma` every frame: check her day and night sprites fade
   out together when the hatch opens and come back after the chapter, and that waking her is refused while she is away.
4. **The web title's Chapter 1 button** was seen only in a headless browser over a stubbed build (1600x900,
   1280x720, 1024x768: the button inside the frame, Esc back, Enter starting the chapter); not yet over a real build.
5. **Hesper's page and stone on the bridge deck** have never been seen. They are drawn at sorting order -19 and -18,
   above the bridge's painted plates (-24 and lower); check they sit on the deck at x 9.35 by day and night, and that
   the bridge's E cue (1.6 m over the deck) clears the children's heads.
6. **The town's timing** (75 s after the Desk closes, once 12 m away, never later than 210 s) is a first guess; it
   should feel like work happening while you were elsewhere, not a wait.
7. **The vista's lit windows have only been seen in a simulated night** (the painting tinted to match a real night
   capture, the shells added as the glow shader adds them). Check them from the parapet at night and at dusk: each on
   its window, the cottage's big window on the left not over-bright, and the warm air felt rather than seen.
8. **The street's shaped windows have only been seen in a simulated night**, and the NightPane shader has never been
   compiled by Unity (the cloud check compiles C#, not shaders). Check the console for the NightPane warning, then at
   night and at dusk: each light inside its window, the printer's lattice and the shutter gaps lit with the frames
   dark, the round house door lit only round its edges, the far terrace's windows not brighter than the near street's.
   If a window reads too dark or too full, its ramp (`Lo`, `Hi` in `StreetWindows.cs`) is the knob: raise both to
   light more of the opening. The ramps assume the project's linear colour space and sRGB panels, as they are now.

9. **Saba's corner has only been seen simulated over the painting.** Check by day and night that the page hangs on the
   drying frame's middle post (x 40.55), that the cans stand on the paving in front of the red vat and the slate on the
   post, and that the vats' E cue (1.56 m over the paving) clears the children's heads. Check the Desk's four-change page
   at 1280x720 and UI scale 1.3 with a "where from" open: the send line must stay on the vellum.
10. **The smooth page has only been seen simulated.** By day, the white sheet must show over the front of Comma's stack
    and under her tail when it slips (it is drawn at her still drawing's order, just in front of it); it goes with her
    stack at night. The traced page must sit on the wall beside Orrin's notice, above his shoulder. The tracing page
    needs the same checks as the Desk (1280x720, UI scale 1.3), plus the mouse on « and », and the Spire's news slip
    after the Desk closes.
11. **The quarter's night has only been seen simulated, and the figure only in Python.** At night with the hour chosen by
    hand, watch for ten minutes from the bakery: the first lamp out after about half a minute, one at a time, someone at
    the lamp as each goes down, the bakers' window lit again near the end. Check the figures read as people at the
    street's real zoom and are not too frequent; their sizes are `PersonL4` and `PersonL3`, their pace `TownNight.Slot`
    and `PassShare`. With `-ochre-story ch4.built` the three better lamps must read warmer and steadier, and each
    whisper come once. With "As outside" on, the street must match the clock. Reduced Motion: lamps change, nobody walks.

## Local steps (only when the owner asks)

Close any open editor on the project first. Then, from the repository on the laptop:

```bash
git fetch origin
```

```bash
git switch main
```

```bash
git pull --ff-only
```

```bash
tools/unity.sh test edit
```

```bash
tools/unity.sh test play
```

The PlayMode run includes `ChapterOneTests` (9) and `LiveStreetTests` (43). Any failure prints its name and message.

Play it once by hand in the editor from the title: STORY, Begin. Then a desktop build with a jump, to see a later beat
without walking to it:

```bash
tools/unity.sh build
```

```bash
unity/Ochrebound/Builds/Windows/Ochrebound.exe -ochre-story ch1.done
```

The WebGL release build (`OchreboundBuild.WebGLLiving`, output `unity/Ochrebound/Builds/WebGLLiving`), packaged
and previewed on localhost, where `?ochre-story=` works:

```bash
python3 -I tools/web/webgl_site.py --build unity/Ochrebound/Builds/WebGLLiving --out ../ochrebound-web/dist --template webgl_living.html --film web_cinematic/opening_cinematic.mp4 --title ArtDirection/hero_frame/plate_clean.png --menu-music audio/ost/ochrebound_menu_theme.ogg --streaming-dirs giants,home,ambience,soundtrack
```

```bash
python3 -m http.server 8080 --directory ../ochrebound-web/dist
```

Then `http://localhost:8080/?ochre-story=ch1.hatch` and the title's Story leaf, Chapter 1.

The deploy, after the owner has seen it on localhost (the post-deploy list is on the Field Guide's
[Build and deploy](contribute/build-deploy.mdx) page):

```bash
CLOUDFLARE_ACCOUNT_ID=<your-account-id> npx --yes wrangler@4 deploy --config wrangler.jsonc
```

## The Sound Folio and the night theme (10 Dec 2026)

On `main`. The whole design, the measurements and the tools are in [Sound and Score](AUDIO.md).

In the editor: open `HeroFrame_OldQuarter`, press Play, choose **Soundtrack** on the title. F brings a jacket up to full size; Esc goes back. The jackets hold still while **Options > Reduced Motion** is on. For the night theme, choose Wander and press H until the hour is Night.

To film the street again and reprint the jackets: **Ochrebound > Soundtrack > Capture Real Scene Frames & Rebuild Covers**.

## What comes next in the story

A lesson is now data in `DeskLessons.cs`: a `Proposal` (a page and its changes, each with a kind, a why and a
where-from) or a `Provenance` (a page to trace, its sources and the words tying each line to one), its beats and its
lines. Chapters 1 to 5 are built, and the First Pillar's path is whole. Chapters 6 to 9 open the Second Pillar's channel
(the Octagonal Spire, now tuned in the ledger) and then the Third's: the same Desk, another maker's tool, and the
lesson that different tools solve the same task differently and every one of them needs checking. The Last Hour's remaining pages are meant for later chapters' places; the four in the
quarter end on Kai's "Then the rest of the hour isn't down here."
