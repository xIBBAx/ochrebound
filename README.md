<div align="center">

<img src="docs/media/hero_street.jpg" alt="Ochrebound: Ishia and Kai standing on the sunlit bridge of the Old Quarter between the presshouse and the glowing Door, beneath the aqueducts, the King, and the sleeping mountain Titan Orom-Bael." width="100%" />

<br />

<img src="docs/media/wordmark_hero.jpg" alt="Ibrahim Sultan presents OCHREBOUND: To the world, for the world." width="68%" />

<p>
A hand-animated 2D platform adventure set in the sunlit Old Quarter of the Ochre Basin.<br />
Two orphans, Ishia and Kai, live beneath towering aqueducts and mountain-scale colossi in a craft town built on open street ledgers, learning tools properly and teaching their neighbors to build with what they understand.
</p>

<h3><a href="https://ochrebound.ibrahimsultan.com/">Enter the Basin: Play Live at ochrebound.ibrahimsultan.com</a></h3>

<p><strong><a href="https://docs.ochrebound.ibrahimsultan.com">Read the Field Guide at docs.ochrebound.ibrahimsultan.com</a></strong>: how to play, how the street was painted, and how it runs in a browser.</p>

<p>
<a href="https://github.com/xIBBAx/ochrebound/actions/workflows/checks.yml"><img src="https://github.com/xIBBAx/ochrebound/actions/workflows/checks.yml/badge.svg" alt="CI Checks" /></a>
<a href="LICENSE"><img src="https://img.shields.io/badge/code-MIT-9A3B22.svg" alt="Code License: MIT" /></a>
<a href="LICENSE"><img src="https://img.shields.io/badge/art%20%26%20story-All%20Rights%20Reserved-5C4738.svg" alt="Original Art & Story: All Rights Reserved" /></a>
<a href="https://ochrebound.ibrahimsultan.com/"><img src="https://img.shields.io/badge/play-WebGL%202-2B5B84.svg" alt="Play Live in WebGL 2" /></a>
</p>

<p>
<sub>Playable <strong>Wander</strong> edition &middot; Windows, macOS, and Linux desktop or laptop browsers &middot; Physical keyboard or controller</sub><br />
<sub>Unity 6.6 (6000.6.10f1) URP 2D &nbsp;&middot;&nbsp; WebGL 2 &nbsp;&middot;&nbsp; HLSL &nbsp;&middot;&nbsp; Cloudflare Workers</sub>
</p>

<p>
<a href="docs/archive/world.md">The World Atlas</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/children.md">Ishia &amp; Kai</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/prototypes.md">Worlds That Came Before</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/behind-the-ink.md">Behind the Ink</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/cinematics.md">Cinematics</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/living-world.md">A Living World</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/engineering.md">Engineering</a> &nbsp;&middot;&nbsp;
<a href="docs/archive/sound.md">Sound</a> &nbsp;&middot;&nbsp;
<a href="https://docs.ochrebound.ibrahimsultan.com">Field Guide</a> &nbsp;&middot;&nbsp;
<a href="docs/README.md">Developer Docs</a>
</p>

</div>

---

## Where It Started

<p align="center">
  <img src="docs/media/prototypes/first_draft_vs_today.jpg" alt="Left: Ochrebound's very first concept draft, a sunlit stone city with towering aqueduct arches, sky-ships and a colossal figure leaning over a wall. Middle and right: the shipped hand-painted Old Quarter by day and the High Parapet at night." width="100%" />
  <sub><em>Day 0 to today. Left: the first concept draft, the seed of everything (sunlit stone, towering arches, a colossus leaning over the town). Middle and right: the live street by day and the High Parapet at night. The whole road between them is in <a href="docs/archive/prototypes.md"><strong>Worlds That Came Before</strong></a>.</em></sub>
</p>

---

## A World Between the Pages

Every visit begins on a quiet sepia ink-and-wash Title Folio, opens through a sixty-second animated teaser, and steps onto a four-panel hand-painted street where nothing is static: pressmen pull wooden levers, anvil sparks shower beside the smith, bread glows inside the brick kiln, smoke leans with the valley wind, and colossal figures lean across the aqueducts overhead.

<p align="center">
  <img src="docs/media/title_folio.jpg" alt="Ochrebound sepia ink-and-wash Title Folio offering Story, Wander, and Options over an iron-gall illustration of the Basin and Orom-Bael." width="100%" /><br />
  <sub><em>The Title Folio: iron-gall and walnut wash on cotton-rag parchment, kept quiet so the painted street arrives with full colour.</em></sub>
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_street_walk.gif" alt="Live gameplay capture of Ishia and Kai walking past the blacksmith forge and carpenter's bench in the sunlit Old Quarter." width="100%" /><br />
      <sub><strong>The Sunlit Street:</strong> Ground-locked walk cycles past the forge and carpenter's bench, directional stone relief (<code>FacadeRelief.hlsl</code>), swaying awnings, and live cloth physics.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_stitch_ink.gif" alt="Live gameplay capture of Ishia chaining StitchInk teleports across the bridge, leaving charcoal ink husks and an indigo-black lightning seam." width="100%" /><br />
      <sub><strong>Noor's Thimbles (<code>StitchInk</code>):</strong> Frame-0 charcoal ink husks, a tapered indigo-black seam across the page's grain, and zero-pop scarf carry through rapid chained presses.</sub>
    </td>
  </tr>
</table>

> **What is playable today vs. the wider story:** The live web edition is the playable **Wander** experience of the Old Quarter (`HeroFrame_OldQuarter`): explore all four panels, step through the laundry arch into Ishia and Kai's home (by day or by candlelight at night), climb the dye-makers' stair to the High Parapet vista, cycle all five Hours of the Quarter including **Night of the Basin**, inspect landmarks, wake Comma at the presshouse or by the warm kiln door, frame postcards in the Viewfinder, and record places in the Field Ledger. From this build, [Chapter 1: The Desk Wakes](#chapter-1-the-desk-wakes) is playable in the same street, from the hatch beside the press to the first Proof-Seal and the Last Hour's folded pages, and after it [Chapters 2 to 4](#chapters-2-to-4-things-that-hold-weight): Hesper's sum for the dye cart, Orrin's notice-board index and Saba's watering for the dye beds, each read at the Desk, sealed, and then built by the town itself; then [Chapter 5: The Smooth Page](#chapter-5-the-smooth-page), a page in Noor's hand traced line by line, which ends the First Pillar's path. The second and third channels and the Copyhouse finale remain documented in the story canon and are not yet playable.

---

## Ishia and Kai

Both children share identical movement responsiveness. Gameplay parity is absolute; personality lives in silhouette, cadence, and cloth.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/children/ishia_canonical_sheet.jpg" alt="Ishia Sahar canonical character reference sheet showing front, side, back, and close-up facial studies in teal embroidered tunic, brass goggles, and vermilion scarf." width="100%" /><br />
      <sub><strong>Ishia Sahar, 14:</strong> Leads with head and hands, notices every altered sign and blank page, and wears her mother's knitted vermilion scarf. <a href="docs/archive/children.md">Read the full character exhibit &rarr;</a></sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/children/kai_canonical_sheet.jpg" alt="Kai Sahar canonical character reference sheet showing front, side, back, and close-up facial studies in deep-indigo cut-down drafting coat and rust scarf." width="100%" /><br />
      <sub><strong>Kai Sahar, 16:</strong> Watchful, dryly protective, measures every plank before stepping, and wears his father's cut-down indigo drafting coat. <a href="docs/archive/children.md">Read the full character exhibit &rarr;</a></sub>
    </td>
  </tr>
</table>

---

## The Living Basin

Beyond walking the street, the Old Quarter opens vertically, inwardly, and across the clock: behind the laundry arch sits the siblings' room; up thirteen stone treads beside the dye vats rises the High Parapet overlooking the entire valley; and a single key (`H`) shifts the world across five authored Hours of the Quarter, culminating in **Night of the Basin**.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/day_parapet_giants.jpg" alt="Ishia and Kai standing on the sunlit High Parapet as the laughing King and fruit-bearing Queen stand at full monumental two-tier height behind the 4K stone aqueduct." width="100%" /><br />
      <sub><strong>The High Parapet by Day:</strong> Climb the dye-makers' stair (<code>W</code>) to watch the full-height King and Queen move behind both real 4K stone aqueduct tiers with zero silhouette bleed.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/world/home_interior_room.jpg" alt="Inside Ishia and Kai's home behind the laundry arch: Kai lounging on the bed while Ishia sketches the aqueducts on a woven rug." width="100%" /><br />
      <sub><strong>Behind the Laundry Arch:</strong> Step over the threshold (<code>W</code>) into silent living-room films while the street's score plays on, switching to warm candlelight at night.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/living/hours_4up_grid.jpg" alt="Four daytime lighting states at The Shared Bridge: Golden Afternoon, Early Morning with Orom-Bael sheltering the valley, Amber Dusk, and Silver Overcast." width="100%" /><br />
      <sub><strong>Hour of the Quarter (<code>H</code>):</strong> Cycle live through Golden Afternoon, Early Morning, Amber Dusk, Silver Overcast, and Night of the Basin.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/living/feature_field_ledger.jpg" alt="Live Field Ledger overlay showing 7 of 8 walked places stamped with individual marginal sigils and ochre thumbprints." width="100%" /><br />
      <sub><strong>The Field Ledger (<code>L</code>):</strong> Places introduce themselves only on arrival and press an ochre thumbprint into your street book.</sub>
    </td>
  </tr>
</table>

---

## Night of the Basin

Press `H` (or choose **Night** in Options) to watch the Old Quarter settle into luminous midnight chiaroscuro: the sky deepens into starry Prussian-cobalt around tonight's real NASA LRO lunar phase, drifting periwinkle valley mist rises below the aqueduct, fifty-five layered candlelit village windows glow across the valley, shopkeepers retire behind empty night stalls while Comma sleeps by the warm kiln door, and all four chroma-matted colossi keep slow nocturnal vigil behind the real 4K stone arches.

<p align="center">
  <img src="docs/media/night_parapet_r7.jpg" alt="Night of the Basin from the High Parapet: Ishia and Kai beneath a starry midnight sky and centered crescent moon as the monumental King, Queen, Orom-Bael, and Ashkar-Dun keep vigil above fifty-five candlelit valley windows." width="100%" /><br />
  <sub><em>The High Parapet at midnight: luminous moonlit chiaroscuro, real-phase crescent moon, 55 candlelit village windows, and full-height chroma-matted giants occluded natively behind both 4K stone aqueduct tiers.</em></sub>
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_night_parapet.gif" alt="Live GPU capture of Night of the Basin on the High Parapet with the King's damask robe billowing and Queen's sleeves stirring cleanly behind the stone aqueduct piers." width="100%" /><br />
      <sub><strong>Nocturnal Vigil in Motion:</strong> Isolated chroma-screen loops despilled and packed into stacked RGB+Alpha video behind Unity's 4K stone arches, keeping moving silhouettes razor-clean under moonlight.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_night_street.gif" alt="Live GPU capture of Ishia and Kai walking the moonlit Old Quarter street past the glowing Door of the Kiln, Smithy forge, Bakery oven, fireflies, and Walled-Up Arch lantern." width="100%" /><br />
      <sub><strong>The Curfew Street:</strong> Purkinje-cooled moonlight (<code>NightVision.hlsl</code>) broken by warm golden pools at the Door, smithy hearth, bakery oven, hanging lanterns, fireflies, and cat eyeshine.</sub>
    </td>
  </tr>
  <tr>
    <td width="33%" align="center" valign="top">
      <img src="docs/media/night_door_kiln.jpg" alt="The Door of the Kiln glowing warm amber on the moonlit cobblestone bridge while Ishia and Kai pause on its stone steps." width="100%" /><br />
      <sub><strong>The Door of the Kiln:</strong> Warm golden hearth spill cutting through cool midnight stonework.</sub>
    </td>
    <td width="33%" align="center" valign="top">
      <img src="docs/media/night_street_arch.jpg" alt="The Walled-Up Arch at midnight illuminated by a wrought-iron lantern with the King, Orom-Bael, Queen, and Ashkar-Dun visible overhead." width="100%" /><br />
      <sub><strong>The Walled-Up Arch:</strong> Lantern chiaroscuro beneath all four colossi on watch.</sub>
    </td>
    <td width="33%" align="center" valign="top">
      <img src="docs/media/night_home_room.jpg" alt="Ishia sketching on the woven rug and Kai resting on the bed inside their candlelit home while the moonlit starry aqueduct glows outside the shuttered window." width="100%" /><br />
      <sub><strong>Home at Night:</strong> Dedicated candlelit home films with the starry aqueduct outside.</sub>
    </td>
  </tr>
</table>

---

## Smooth Pages, Night Fog and the Sound of Places

New on 9 December 2026:

- **Smooth Pages.** Three sheets of Copyhouse paper lie in the street, colder and cleaner than anything else in it. Each is a perfect copy of a line the quarter already holds, with one phrase wrong. Read the true line at its own place, then press `E` on the copy: the wrong words are struck, the true ones written beside them, and Ishia's thumbprint stays on the sheet. Check them all and something else comes down from the sky.
- **Layered night fog.** Low mist on the paving, haze among the far roofs, valley mist at the aqueduct's piers and warm halos on the hanging lanterns, drawn as lit layers so every lamp in the street warms the mist around it. Thinner on lower tiers, still under Reduced Motion.
- **A brighter, clearer night.** A moonlit tone curve with silver on the tops of roofs, leaves and copings, so the night stays mysterious and easy on the eyes.
- **Places you can hear.** Real recorded water at the well, fire at the forge and the ovens (banked at night) and an open breeze on the High Parapet, each heard only near its place and mixed far under the score.
- **A new opening shot.** Scene 7 of the Wander film was remade: the siblings hide in a doorway as the Giants' listening-bell swings past behind them.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/night_fog_street.jpg" alt="The moonlit Old Quarter street at night with low silver mist drifting over the paving and warm lantern light bleeding into it." width="100%" /><br />
      <sub><strong>The curfew street:</strong> low mist on the paving, warmed by the lanterns.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/night_fog_parapet.jpg" alt="The High Parapet at night: valley mist gathered at the feet of the aqueduct's piers and the giants' robes beneath a starry sky." width="100%" /><br />
      <sub><strong>The High Parapet:</strong> valley mist at the piers' feet, clear sky above.</sub>
    </td>
  </tr>
</table>

---

## Chapter 1: The Desk Wakes

New on 10 December 2026, the first chapter of the story is playable in the live street:

- **The hatch.** Check every smooth page and read the one in Noor's hand by the Walled-Up Arch, and far back along the street there is one indignant yowl from the press. Comma has gone. Beside the press a hatch stands propped open, lamplight coming up out of it, brighter after dark.
- **The Listening Desk.** Eleven steps down is the desk Noor and Idris built over the Seam, a roll of warm vellum with Comma asleep on it and a line cut into the frame in their father's hand: *If it answers, ask it why. Then check.* The siblings write, and something on the other page answers. It reads what they write, proposes changes, says where each one comes from when asked, and changes nothing until a person presses it.
- **The first lesson.** Kai feeds in his tally of the Shared Bridge after Hesper's chalk. The Desk proposes three changes: one his own page proves, one harmless habit and one confident guess with nothing under it. Ask where each comes from, press what you can check, strike what you can't, and send the page back. Press the guess and it comes back with a cracked plank written down as sound; the lesson waits until you read it again.
- **The first Proof-Seal.** When the page comes back true, hold `E` until the ring fills and the seal goes down on the page hard enough to shake the Desk. It is kept in the progress ledger for good.
- **The page with no original.** Then they ask the Desk about the page in their mother's hand, and it tells them honestly what it cannot know.
- **The Last Hour.** After the chapter, four folded pages lie somewhere in the quarter, one only by day and one only at night. Each says what their parents wrote in the last hour before the fire. Whichever you find first, they always read backwards from two minutes to midnight. Each one goes into a new Field Ledger page, *The Last Hour*, next to the Proof-Seal.
- **STORY on the title page** now begins Chapter 1 straight away: the street opens at the hatch and the Desk opens a breath later. WANDER still gets there the slow way, by reading the street.

Leave the Desk with `Esc` at any moment: nothing is lost, and the next visit picks up where the story stands. The story keeps its own save, apart from the progress ledger. The design is in the [story bible](docs/STORY.md#chapter-1-the-desk-wakes-playable) and on the Field Guide's [Listening Desk](docs/world/desk.mdx) page.

## Chapters 2 to 4: Things That Hold Weight

After Chapter 1 the town starts asking, and the Desk has real work. Nobody tells the player where to go: the street changes and says so.

- **Hesper's sum.** Chalked on the Shared Bridge's parapet in square capitals: *KAI. CHECK MY SUM. H.* Her page lies under a stone beside it, the weights for tomorrow's dye cart on the heaviest span. Take it down the hatch. The Desk finds her multiplication slip (four vats at 65 kg are 260, not 240), and with it the true total: 620 kg against a sand-sack test that held 600. It also offers a span rating of 900 kg that comes from bridges it has read about, not from hers. Strike that, press the rest, and the page comes back saying what Hesper's own sacks prove: cross in two loads.
- **The town builds it.** Back up in the street, Hesper reads the answer out loud to her porters and sends for timber. Her crew saws braces on the deck while the children are elsewhere; a minute or two later the sawing stops, and the bridge has fresh braces with a chalk tick on every one. That is also the progress ledger's own world event, *handrails braced*.
- **Orrin's index.** Then Orrin, who has never liked the idea, wants his notice-board index checked: by day he says so at the press without looking up, by night it is a note pinned to the cold platen. The index stays at the press, so Ishia copies it out. Two notices are both numbered 3, and the Desk's guess this time is the commonest mistake a reading tool makes with people: it "corrects" Hesper Quill's name to a spelling it has seen more often. Strike it. Orrin sets the true index in type himself, a letter at a time, and pegs it beside the press.
- **Saba's week.** A while after Orrin's index goes up, Saba's voice carries down the street ("Orrin! If it can file, it can measure.") and a page goes up on the drying frame by the dye vats: her week of rain for the dye beds and the cans it comes to. Nobody read her gauge on Thursday, so Friday's reading holds two days, and she wrote that down. The Desk proposes four changes for the first time: her litres, which reused last week's shortfall, the trips that follow from them, a harmless rewording, and its guess, Thursday filled in with the other days' average. Pressed, the guess writes a reading nobody took and counts Thursday's rain twice. Strike it, and the cans go up the stair while the children are elsewhere; then her slate hangs on the post with Thursday still not read.
- **Four seals.** Each true page presses its own Proof-Seal (*The First Pillar, I* to *IV*), all kept in the progress ledger. The First Pillar's path is five chapters, and the Atelier's second Pillar waits for all five. The Field Ledger's *Last Hour* page shows a print for each.
- **The street notices.** Once the children have done a bridge sum themselves, the Unfinished Atlas reads differently: their mother's sand-sack tests in the careful hand, their father adding them up wrong once and crossing it out. After the third seal the Walled-Up Arch hums its three beats twice, as if something answered. After Saba's week, the Atlas shows the parents' rain notes: a dash for every missed day, never a number.

Every step is saved in the story's own save, so the town is as the story left it on the next visit, and work the town started while nobody was playing is finished by then.

## Chapter 5: The Smooth Page

Once Saba's slate is up, Orrin calls the children into the Presshouse, which he has never done. Comma is asleep on a sheet whiter than any paper in the quarter: smooth, no print, dated the spring after the fire, every line in their mother's hand. Ishia wants it to be hers. Kai says every g is the same g, and Noor never wrote the same g twice. It is the first time they really disagree.

- **A second way of reading.** This time the Desk proposes nothing. The page's five lines are traced, one by one, to the page each came from: Hesper's sum, Orrin's board, Saba's week, the page by the arch, the Desk's own guesses that the children struck, or nowhere they have read. The player turns through those pages beside each line, compares the words, and writes the source in the margin in red ink. A note that doesn't hold comes back struck through, and one of the siblings says why; every other note stays as written. Each line has exactly one page that holds it, checked by the tests, so the answer is always found by reading.
- **What the page is made of.** Two of its lines are guesses only the Desk ever made, which the town never kept. Whatever wrote this page read what the Desk proposed, not what the people checked. And one line is crossed out and comes from nowhere at all: *Finish the Gloss. It was always yours.* Copies never keep a crossing-out.
- **The fifth seal** completes the First Pillar's path and tunes the second Pillar in the progress ledger. Back up in the street, one shutter of the Octagonal Spire, shut since the fire, bangs open in the wind and stays open. Orrin pins the traced page beside his press and writes two words under the crossed line: *Not ours.*

## The Quarter's Night

Every lit window in the street now has someone behind it. Stay out late and the lamps go out one by one, the bakers' first, each at its household's own hour; the scribe copies on into the small hours, a lamp is always left burning behind the round house door, and long before the light the bakers' window is lit again. With the hour following your own clock the street keeps the real time; choose the Night yourself and the town's night plays from nine in about ten minutes, then holds. Now and then someone crosses a lit room or stops at the glass to look out, and going to bed is seen: someone comes to the lamp and stands at it as it goes down. The three townspeople the siblings helped, Hesper, Orrin and Saba, sit up later than anyone by a better lamp with a glass chimney, brighter, whiter and steadier, and the street mentions each one once, the first night it is seen. Reduced Motion keeps the hours and shows no one walking.

---

## The Illustrated Archive

This repository preserves the creative and technical record of Ochrebound across eight curated exhibits, from forgotten early prototypes and rejected giant passes to normal maps, storyboards, and original score waveforms.

<table>
  <tr>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/world.md"><img src="docs/media/world/panel4_eastern_scar.jpg" alt="The World Atlas exhibit preview showing Mirek's bookstall, Walled-Up Arch, and distant colossi." width="100%" /></a><br />
      <strong><a href="docs/archive/world.md">I. The World Atlas</a></strong><br />
      <sub>Four-panel panorama, landmarks, Home, High Parapet, and the four Colossi.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/children.md"><img src="docs/media/children/ishia_turnaround_ortho.jpg" alt="Ishia and Kai exhibit preview showing full orthographic turnaround." width="100%" /></a><br />
      <strong><a href="docs/archive/children.md">II. Ishia &amp; Kai</a></strong><br />
      <sub>Orthographic turnarounds, 3D maquettes, rig repairs, and sprite atlases.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/prototypes.md"><img src="docs/media/prototypes/era3_meadow_vs_painterly.jpg" alt="Worlds That Came Before exhibit preview comparing Meadow Light and Procedural Painterly tiles." width="100%" /></a><br />
      <strong><a href="docs/archive/prototypes.md">III. Prototype History</a></strong><br />
      <sub>Gate 1, Sunlit Margin, Meadow Light, cutout giants, and rejected passes.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/behind-the-ink.md"><img src="docs/media/pipeline/facade_relief_pockets.jpg" alt="Behind the Ink exhibit preview showing FacadeRelief masks and depth ramps." width="100%" /></a><br />
      <strong><a href="docs/archive/behind-the-ink.md">IV. Behind the Ink</a></strong><br />
      <sub>Six-plane parallax, normal maps, facade relief, occluders, and typography.</sub>
    </td>
  </tr>
  <tr>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/cinematics.md"><img src="docs/media/cinematics/opening_shipped_sheet.jpg" alt="The Cinematic Archive exhibit preview showing the 8-beat opening teaser storyboard." width="100%" /></a><br />
      <strong><a href="docs/archive/cinematics.md">V. Cinematic Archive</a></strong><br />
      <sub>Shipped teaser, deleted v1 cuts, Door film, dialogue-free studies, Home films.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/living-world.md"><img src="docs/media/living/inspect_presshouse_comma.jpg" alt="A Living World exhibit preview showing Presshouse inspection slip and King pouring water." width="100%" /></a><br />
      <strong><a href="docs/archive/living-world.md">VI. A Living World</a></strong><br />
      <sub>Motion gallery of every live feature captured directly from production.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/engineering.md"><img src="docs/media/engineering/boot_timeline_diagram.png" alt="Engineering exhibit preview showing measured boot, WASM, and VRAM optimization bars." width="100%" /></a><br />
      <strong><a href="docs/archive/engineering.md">VII. Engineering</a></strong><br />
      <sub>Engine-free C# core, HLSL passes, WebGL LTO, BC7 budgets, and verification.</sub>
    </td>
    <td width="25%" align="center" valign="top">
      <a href="docs/archive/sound.md"><img src="docs/media/audio/ost_waveform_lufs.png" alt="Sound and Musical Identity exhibit preview showing mastered waveform profiles." width="100%" /></a><br />
      <strong><a href="docs/archive/sound.md">VIII. Sound &amp; Score</a></strong><br />
      <sub>Original themes, LUFS mastering, sample-locked WebAudio handover, and CC0 foley.</sub>
    </td>
  </tr>
</table>

Browse the full archive index in [docs/archive/README.md](docs/archive/README.md).

---

## Worlds That Came Before

Ochrebound did not arrive in its final look on the first pass. It was rebuilt across four distinct visual eras before settling on the illustrated Old Quarter. Every frame below is a real capture from the repository's milestone history.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_01_gate1.jpg" alt="Stage 1 Gate 1 blockout showing ochre stone rectangles on blank parchment." width="100%" /><br />
      <sub><strong>Stage 1 &middot; Gate 1 Blockout (20 Nov):</strong> Ochre stone rectangles over raw parchment to prove ground-locked strides and jump arcs before environment art existed.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_02_sunlit_margin.jpg" alt="Stage 2 Sunlit Margin prototype with flat procedural facades and dialogue reading No print anywhere. It's too clean to be real." width="100%" /><br />
      <sub><strong>Stage 2 &middot; Sunlit Margin (21 Nov):</strong> Flat procedural facades and noticeboards. Even the in-game dialogue diagnosed the look: <em>"No print anywhere. It's too clean to be real."</em></sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_03_early_plates.jpg" alt="Stage 3 early painted Hero Frame street with an opaque dark cloud masking the Titan and unfinished sky under the right bridge arch." width="100%" /><br />
      <sub><strong>Stage 3 &middot; First Painted Plates (25 Nov):</strong> Breakthrough in atmosphere, though rough seams remained: an opaque cloud obscured Orom-Bael and untrimmed sky bled through the right bridge arch.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/evo_04_final_street.jpg" alt="Stage 4 final shipped Old Quarter at Amber Dusk showing the dye-makers' stair, brick kiln oven, bookbinder, Queen, and Titan." width="100%" /><br />
      <sub><strong>Stage 4 &middot; Shipped Old Quarter:</strong> Complete four-panel street with <code>FacadeRelief.hlsl</code> stone depth, mountain-integrated colossi, multi-hour lighting, and full under-arch parallax.</sub>
    </td>
  </tr>
</table>

<p align="center"><sub>See the complete chronological history (including the forgotten Meadow Light rebuild, procedural 2D cutout colossus, discarded mosaic transition, and rejected giant passes) in <a href="docs/archive/prototypes.md"><strong>Worlds That Came Before &rarr;</strong></a></sub></p>

---

## Behind the Ink

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/pipeline/parallax_6plane_exploded.jpg" alt="Six-plane parallax decomposition splitting Hero Frame Panel I from L0 Sky through L4 Play Street to the assembled composite." width="100%" /><br />
      <sub><strong>Six-Plane Parallax:</strong> Every illustrated panel separates into depth-sorted layers (<code>L0</code> to <code>L5</code>) with matched tangent-space normal maps and foreground occluders.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="docs/media/live_acrobat_loader.gif" alt="Shipped Shadow Ishia 7-trick parkour loader performing a speed vault, front flip, and twist flip beneath the breathing Titan." width="100%" /><br />
      <sub><strong>Composited Parkour Loader:</strong> 431 SDF-inked silhouette drawings across 7 vaults and flips running on a single CSS GPU compositor timeline, staying fluid even while WebAssembly compiles.</sub>
    </td>
  </tr>
</table>

<p align="center"><sub>Explore SAM-masked facade depth, parallax gap-fill audits, and three-channel character atlases in <a href="docs/archive/behind-the-ink.md"><strong>Behind the Ink &rarr;</strong></a></sub></p>

---

## Measured Engineering and Delivery

Every figure below was profiled against the live deployment at [`ochrebound.ibrahimsultan.com`](https://ochrebound.ibrahimsultan.com/):

| Area | Before | Shipped | How |
| :--- | :--- | :--- | :--- |
| Post-film startup wait | `30.8 s` | `2.8 s` | Raw `.wasm` streaming-compiled behind the opening teaser; 13 gzip-9 `.data` parts cached per build hash |
| WebAssembly binary size | `44.6 MB` | `22.4 MB` | `Il2CppCodeGeneration.OptimizeSize` + `DiskSizeLTO` with zero runtime frame regression |
| Giant silhouette fidelity | Baked-sky drift halos | `0` edge fringe | Isolated chroma-screen shoots (`#00FF00` / `#FF00FF`) + offline despill/dilation (`giant_matte.py`) behind real 4K stone arches (`border_px=0`) |
| Street sprite VRAM | `96.5 MB` | `19.7 MB` | `−76.8 MB` saved via NPOT-m4 BC7 compression across 10 street plates; 5 hero sheets kept mip-exempt |
| Vista painting VRAM | `83 MB` raw RGBA | about `56 MB` less | The parapet and Ashkar ridge padded to powers of two without moving a painted pixel, then BC7 with mipmaps |
| Frame pacing | Up to `35 %` late frames | under `1.1 %` late | Web frame caps actually applied (the engine reset its main-loop timing; the governor now re-sends it): Painterly High holds 72 fps on a GTX 1660 Ti |
| Page sent to visitors | `233 KB`, commented source | `154 KB`, sealed | Minified with no comments or tool names, test switches and console behind a private key, nothing selectable or draggable (`34 %` fewer bytes) |
| Automated verification | Manual spot-checks | `226` Unity tests | `179` EditMode + `47` live-street PlayMode tests (StitchFrame and LiveStreet, run in the GUI editor), plus `26/26` tier parity, `12/12` device gate, `17/17` loader checks and a visitor-eyes seal check |
| Loader animation stability | Froze on option change | `0` stalls | `SettingsDomain` bitmask isolation (`Graphics` / `Audio` / `Accessibility` / `Controls`) + sandboxed `Spinner` |
| Hardware adaptation | Single fixed quality | 4 adaptive tiers | `Eco` / `Laptop Cool` / `Balanced` / `Painterly High` classifier in JS/C# lockstep (`26/26` cases) + runtime governor |
| Desktop-first mobile gate | Full WebGL download | `0 MB` downloaded | Frame-0 parchment Desktop Edition card in portrait and landscape with copy/share actions |

<p align="center"><sub>Full shader breakdowns, local test vs. CI boundaries, and browser hardening notes live in <a href="docs/archive/engineering.md"><strong>Engineering &rarr;</strong></a></sub></p>

---

## To the World, for the World: the Craft as a Skill

The town's oath is *whatever you learn, you lend*. Everything this project learned about shipping a painted 2D game to the browser (booting behind a film, BC7 budgets, allocation-free frames, night grading and fog that keep paint looking like paint, a sealed page and real-GPU proof) is packaged as an open, MIT-licensed skill any developer or coding agent can install: [`skills/ochrebound-2d-webgl-craft/SKILL.md`](skills/ochrebound-2d-webgl-craft/SKILL.md).

```bash
npx skills add xIBBAx/ochrebound
```

```text
/plugin marketplace add xIBBAx/ochrebound
/plugin install ochrebound-2d-webgl-craft@ochrebound
```

Or copy `skills/ochrebound-2d-webgl-craft/` into your agent's skills folder, such as `.github/skills/` or `.cursor/skills/`. The skill carries the craft only: Ochrebound's art, story, characters and music are not in it.

---

## Codebase and Developer Guides

| Guide / Folder | Contents |
| :--- | :--- |
| [Field Guide](https://docs.ochrebound.ibrahimsultan.com) | The public guide, built from `docs/`: playing, the world, the craft, the web build, and contributing |
| [Documentation Index](docs/README.md) | Master map of guides, architecture docs, story canon, licenses, and archive exhibits |
| [System Architecture](docs/architecture/ARCHITECTURE.md) | Unity assembly split, URP 2D shaders, `StitchInk`, `SettingsDomain`, `GameControls`, and web delivery pipeline |
| [Development Setup](docs/guides/DEVELOPMENT.md) | Prerequisites (`Unity 6000.6.10f1`, Python 3.12, Node 22), LFS setup, and local run instructions |
| [Build and Deploy](docs/guides/BUILD_AND_DEPLOY.md) | `OchreboundBuild.WebGLLiving`, `webgl_site.py`, BC7 texture rules, CSP hashing, and Cloudflare Workers |
| [Testing and QA](docs/guides/TESTING_AND_QA.md) | EditMode/PlayMode suites, CI checks, `verify_all.sh`, tier parity, and live browser checks |
| [Contributing](CONTRIBUTING.md) | Non-negotiable invariants, shader/C# style, `.meta` rules, and pre-PR checks |
| [Unity Assets Map](unity/Ochrebound/Assets/Ochrebound/README.md) | Layout of `Runtime/Core`, `Runtime/Game`, `Editor`, `Shaders`, `Resources`, `Art`, and `Tests` |
| [Tools Index](tools/README.md) | CLI commands for `tools/web/`, `tools/art/`, `tools/qa/`, `tools/anim/`, `tools/blender/`, and `tools/unity.sh` |

---

## Controls and Local Quickstart

All 13 play actions can be rebound in either the Web Title Options ledger or the in-game Pause Options ledger, synced bidirectionally via `localStorage` (`ochre.options`) and Unity's `SettingsService`, with atomic conflict swapping and OS/browser reserved-key protection.

<details>
<summary><strong>Default Controls Reference (13 Rebindable Actions + Pause)</strong></summary>

<br />

| Action | Default Keyboard | Alternate | Controller |
| :--- | :--- | :--- | :--- |
| Walk left / right | `A` / `D` | `←` / `→` | Left stick / D-pad |
| Jump | `Space` | - | `A` / `Cross` |
| Climb / Enter | `W` | `↑` | D-pad Up |
| Come down / Leave | `S` | `↓` | D-pad Down |
| Look, read | `E` | - | `X` / `Square` |
| Stitch ahead | `Q` | Left click | `RB` / `R1` |
| Rest, gaze | `R` | - | - |
| Beckon | `C` | - | - |
| Hour of Day | `H` | - | - |
| Viewfinder | `V` | - | - |
| Field Ledger | `L` | `Tab` | - |
| Keep a Postcard | `P` | - | `Y` / `Triangle` |
| Pause *(fixed)* | `Esc` | - | `Start` / `Options` |

</details>

<details>
<summary><strong>Repository Map &amp; Verification Commands</strong></summary>

<br />

```text
unity/Ochrebound/        Unity 6.6 project (Core, Game, Editor, Tests, Resources, Art)
tools/                   WebGL shell & packager, art/anim pipelines, QA audits, Unity CLI
art/                     Character turnarounds, Blender rigs, and JSON specifications
ArtDirection/            Painted street plates, relief sources, acrobatics, and ledgers
captures/                QA reports and scripted telemetry outputs
docs/                    Developer guides, architecture, story canon, licenses, and Archive
wrangler.jsonc           Cloudflare Workers Static Assets deployment configuration
```

```bash
# Fast checks (no Unity license needed; run in GitHub Actions)
python3 -I tools/qa/docs_media_audit.py
python3 -I tools/qa/copy_audit.py
python3 -I tools/art/arabic_plates.py --check
node tools/web/tier_check.mjs

# Unity EditMode tests (local, requires Unity 6000.6.10f1)
tools/unity.sh test edit
```

</details>

---

## License, Governance, and Attribution

Ochrebound is an independent open-source project by **Ibrahim Sultan**, structured with a clear split between engine code and original game assets (similar to `ppy/osu` and `OpenRA`):

- **Source code, shaders, scripts, and build/QA tools:** [MIT License](LICENSE).
- **Original Ochrebound artwork, story canon, characters, films, score, and wordmark:** All Rights Reserved by Ibrahim Sultan (see [LICENSE](LICENSE)).
- **Third-party fonts, libraries, and CC0 assets:** Unmodified SIL Open Font License 1.1 fonts (`Cormorant Garamond`, `Newsreader`, `IBM Plex Sans`, `Amiri`), MIT web libraries, NASA LRO public-domain lunar imagery, and CC0 foley/textures documented in [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md).
- **Community & security:** Read [CONTRIBUTING.md](CONTRIBUTING.md), [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md), and [SECURITY.md](SECURITY.md) before opening pull requests or reporting issues.
