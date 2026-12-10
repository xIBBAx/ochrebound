# Handoff: Chapters 1 to 3, The Desk Wakes and Things That Hold Weight (10 Dec 2026)

> **Status:** on the cloud agent's branch ending `/ochrebound-overhaul-m2-plus`, compiled for the editor and for WebGL in the cloud
> check, Core tests green. **Not yet run in the Unity editor, not built, not deployed.** The live site still serves
> `main`. Everything below the "Local steps" heading is for the owner's machine and is to be run only when the owner
> asks for local Unity tests and a deploy.

## What is on the branch

| Commit | What it is |
| --- | --- |
| `b3c5ccb6` | The M2 night pass rebuilt (moonlit walls, giants' ink edge only at the outline) |
| `627278de` | Chapter 1's story engine in Core, engine-free: the story's beats, the Desk lesson as a proposal with its review and verdicts, every line of the chapter, the Last Hour's folios, 14 EditMode tests |
| `717db6e0` | `tools/qa/cloud_check/`: compiles every assembly against the Unity 6.6 editor's managed assemblies, no licence |
| `f3c65c54` | Chapter 1 playable in the street, the Last Hour in the world and the Field Ledger, STORY on the title, `ChapterOneTests`, docs |
| `c480490b` | Chapters 2 and 3 playable after it: Hesper's sum and Orrin's index at the Desk, the town building what they got right, seals II and III, `LessonTests` (8), two more `ChapterOneTests`, docs |
| this commit | The High Parapet's lit windows re-picked on the painting (87, none in the sky), brighter, lit from dusk, with warm air over the lit clusters; `VistaWindowTests` |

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

### Chapters 2 and 3 (this commit)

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

### The High Parapet's lit windows (this commit)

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

## Checked in the cloud

| Check | Result |
| --- | --- |
| `tools/qa/cloud_check/check.sh`, editor variant | Core, Game, Editor, Tests.EditMode (29 files, with `VistaWindowTests`), Tests.PlayMode: 0 errors (1 earlier warning in `WorldSoundscape.cs`) |
| Same, WebGL variant | Core, Game: 0 errors, 0 warnings |
| Core tests on .NET 8 | 106 / 106 passed (98 before, plus `LessonTests`' 8) |
| `copy_audit.py` | 0 findings |
| `docs_media_audit.py` | All passed, 0 em dashes, meta pairing clean |
| Vista windows against the painting (Python, the same test as `VistaWindowTests`) | 87 / 87 on paint; the old list: 5 of 55 in the sky |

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

## Local steps (only when the owner asks)

Close any open editor on the project first. Then, from the repository on the laptop:

```bash
git fetch origin
```

```bash
git switch "$(git branch -r --list 'origin/*/ochrebound-overhaul-m2-plus' | sed 's#^ *origin/##')"
```

```bash
tools/unity.sh test edit
```

```bash
tools/unity.sh test play
```

The PlayMode run includes `ChapterOneTests` (7) and `LiveStreetTests` (43). Any failure prints its name and message.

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
python3 -I tools/web/webgl_site.py --build unity/Ochrebound/Builds/WebGLLiving --out ../ochrebound-web/dist --template webgl_living.html --film web_cinematic/opening_cinematic.mp4 --title ArtDirection/hero_frame/plate_clean.png --menu-music audio/ost/ochrebound_menu_theme.ogg --streaming-dirs giants,home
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

## What comes next in the story

A lesson is now data in `DeskLessons.cs`: a `Proposal` (a page and its changes, each with a kind, a why and a
where-from), its beats and its lines. Chapters 2 and 3 are built that way. Chapter 4 (a watering schedule Saba can
measure) is the next one to write: a `DeskLesson` with its `ch4.*` beats appended to the story line, a place in the
street where Saba asks, and what the town builds. The Last Hour's remaining pages are meant for later chapters' places; the four in the
quarter end on Kai's "Then the rest of the hour isn't down here."
