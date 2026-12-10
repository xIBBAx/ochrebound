# Handoff: Chapter 1, The Desk Wakes (10 Dec 2026)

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
| this commit | Chapter 1 playable in the street, the Last Hour in the world and the Field Ledger, STORY on the title, `ChapterOneTests`, docs |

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

## Checked in the cloud

| Check | Result |
| --- | --- |
| `tools/qa/cloud_check/check.sh`, editor variant | Core, Game, Editor, Tests.EditMode, Tests.PlayMode: 0 errors (1 earlier warning in `WorldSoundscape.cs`) |
| Same, WebGL variant | Core, Game: 0 errors, 0 warnings |
| Core tests on .NET 8 | 98 / 98 passed |
| `copy_audit.py` | 0 findings |
| `docs_media_audit.py` | All passed, 0 em dashes, meta pairing clean |

## Not yet checked (needs the editor)

1. **`ChapterOneTests` and `LiveStreetTests` have never run.** They compile against the real APIs; their timings
   (unscaled waits, 3-frame key taps) follow `LiveStreetTests`' own patterns, but a first run may need a wait or a
   tap count adjusted.
2. **The Desk and the folio reader have never been seen rendered.** The layout is computed for 1920x1080 reference
   with the player's UI scale; check 1280x720, 4:3 and 21:9, UI scale 0.9 and 1.3, and Reduced Motion (the seal's
   shake held still).
3. **Comma's fade** now goes through `NightOfTheBasin.ApplyComma` every frame: check her day and night sprites fade
   out together when the hatch opens and come back after the chapter, and that waking her is refused while she is away.
4. **The web title's Chapter 1 button** has not been seen in a browser.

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

The PlayMode run includes `ChapterOneTests` (5) and `LiveStreetTests` (43). Any failure prints its name and message.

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

The Desk is built to carry more lessons: a lesson is a `Proposal` (a page and its changes, each with a kind, a why and
a where-from) and a few lines, so Chapters 2 to 4 (a bridge-load calculation Hesper can check, a notice-board index Orrin
can maintain, a watering schedule Saba can measure) can be written in Core and tested before they are drawn. The Last Hour's remaining pages are meant for later chapters' places; the four in the
quarter end on Kai's "Then the rest of the hour isn't down here."
