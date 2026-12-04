# World design: the Sunlit Margin, Stage 0

> **Historical Milestone 1 spec:** Documents the Stage 0 Sunlit Margin prototype. The shipped live edition is the illustrated Old Quarter (`HeroFrame_OldQuarter`; see [docs/architecture/ARCHITECTURE.md](architecture/ARCHITECTURE.md) and [docs/archive/world.md](archive/world.md)).

The playable world of Milestone 1, read left to right. Canon is docs/STORY.md; this file is the
level's geography, its names, and the rules the art and collision follow. Layout numbers live in
`art/spec/world/margin_stage0.json`; Blender models from that file and Unity builds colliders from it.

## Names

The Margin is a paper town, and its people came from every paper-making tradition. Districts carry
Arabic craft names (the town's working language for print and ink); a few corners keep the words of
other paper cultures. Meanings below are the plain dictionary sense; transliterations are simplified.

| In the game | Original | Meaning | Where |
|---|---|---|---|
| **al-Hāmish**, the Margin | هامش *hāmish* (Arabic) | the margin of a page | the whole town |
| **Sūq al-Waraq**, the Paper Market | سوق الورق *sūq al-waraq* | market of paper (*waraq*: paper, leaves) | lower terrace, start |
| **Dār aṭ-Ṭibāʿa**, the Presshouse | دار الطباعة *dār aṭ-ṭibāʿa* | house of printing | Orrin's press, market |
| **Hesper's Qanṭara** | قنطرة *qanṭara* | an arched bridge (the root of Spanish *alcántara*) | the main bridge over the gorge |
| **Kārgāh Row** | کارگاه *kārgāh* (Persian) | workshop | workshop terrace |
| **Burj ar-Rasm**, the Drafting Tower | برج الرسم *burj ar-rasm* | tower of drawing | Comma's ledge |
| **Darb al-Aʿmida**, the Pillar Stair | درب الأعمدة *darb al-aʿmida* | the lane of the pillars | stair to the upper terrace |
| **Dār an-Naskh**, the Copyhouse | دار النسخ *dār an-naskh* | house of copying (*naskh*: copying; also a script) | far cliff, unlit |
| **the Sāqiya** | ساقية *sāqiya* | a water wheel | gorge, below the bridge |
| **Köprü steps** | *köprü* (Turkish) | bridge | steps up to the Qanṭara |
| **Hanji glasshouses** | 한지 *hanji* (Korean) | traditional mulberry paper | mid distance, vellum-roofed |
| **the Āsbād** | آسباد *āsbād* (Persian) | windmill (*ās*, mill + *bād*, wind); the vertical-axis wind walls of eastern Iran, as at Nashtifan | a row on the upper ridge, their rotors sailed with reed and lokta paper |
| **Lokta** | *lokta* (Nepali) | Himalayan bark paper | the paper of the Āsbād rotors |

### Place cards (the town teaches its own names)

Walking into a place for the first time shows a quiet paper card in the upper left: the name as the town says it
(Cormorant), the word in its own script (Arabic or Persian, typeset with HarfBuzz and Amiri), and what it means
(Newsreader italic); the first card also carries the town, AL-HĀMISH · THE MARGIN. One card at a time, once per
visit; Reduced Motion keeps the fade and drops the rise. Seven places in Stage 0, from `art/spec/world/places.json`
(the one source for the plates and the scene): Sūq al-Waraq, Dār aṭ-Ṭibāʿa, Dār an-Naskh, Hesper's Qanṭara,
Kārgāh Row ("the workshops, still in chalk": the chalk outlines are the town's next buildings), Burj ar-Rasm and
Darb al-Aʿmida. Words from scripts Amiri does not cover (Korean *hanji*) stay in the tables above, not on cards.

## How the town is built (architecture kit, 21 Nov)

The first blockout repeated one European half-timbered gable house and Dutch windmills; both were wrong for this
town and were replaced (`tools/blender/margin_kit.py`). The Margin builds the way dry terraced towns of the
Arabic, Persian and Mediterranean worlds do, in its own materials:

| Element | Word | Meaning | In the town |
|---|---|---|---|
| Flat roofs with parapets, roof beams poking through the wall | - | earth roofs laid on timber | every house; parapets plain, rounded or stepped |
| Wind-catcher | بادگیر *bādgīr* (Persian) | "wind-catcher" (*bād*, wind + *gīr*, catching) | the taller houses: a tower with slots that pulls cool air down |
| Timber lattice oriel | مشربية *mashrabiya* (Arabic) | commonly derived from *sh-r-b*, to drink (a cool place for water jars); the derivation is debated | latticed windows and corbelled oriels on the lower town |
| Pointed and horseshoe arches | - | two-centred arches | doors, windows, cellar niches in the terrace walls |
| Paper hung to dry on rooftop lines | - | - | a paper town works on its roofs |
| Hanji glasshouses | 한지 *hanji* (Korean) | mulberry paper | barrel vaults of paper and glass panes, Saba's dye plants inside |

Variety is structural, not decorative: every house draws its width, storeys, setback, parapet, openings, oriel,
wind-catcher, dome and roof line from its own seed, so no two are alike, and colour stays in a narrow, mineral
range (limewash, ochre plaster, raw stone, a little rose plaster, indigo shutters).

The Copyhouse (*Dār an-Naskh*) is the one building that breaks the town's language on purpose: symmetrical,
buttressed like a scriptorium, its blind arcades all identical, pale and cold under a steep slate roof with two
brass flues. Nothing grows on it, no lamp is lit, its gate is chained, and one high shutter stands open and dark.

## The route (Stage 0)

| Metres | Place | What is there | Gameplay |
|---|---|---|---|
| 0–24 | Sūq al-Waraq | stalls under vellum awnings; the notice board with a smooth page stamped `UNCHECKED · NO PRINT`; the Presshouse window | flat start, inspect the board |
| 24–30 | Köprü steps | two stone steps up | low and high step |
| 30–46 | Hesper's Qanṭara | timber-and-vellum bridge over the gorge; thumbprints on the posts; Hesper's chalk ticks; the Sāqiya turning below | 16 m deck that flexes underfoot; falling respawns at the bridge head |
| 46–64 | Kārgāh Row | workshops, half-built scaffolds, chalk outlines of future foundations, empty wall brackets | open run; optional climb of the Drafting Tower ledges to Comma |
| 64–68 | Darb al-Aʿmida | three stairs under an arch; *To the world, for the world.* cut in the lintel | stairs up to the Pillar terrace |
| 68–106 | the Pillar terrace | First Pillar (warm door), Second and Third Pillars (shuttered) | inspect; the First Pillar door shows the printed notice; the others stay shut |

Far behind everything, on its own cliff, the Copyhouse is the only unlit building. Now and then a single
smooth page leaves its high window and rides the wind across the sky.

## Depth layers

| Layer | Parallax | Content | Rule |
|---|---|---|---|
| Sky | 0.96 | painted morning sky, slow clouds | never busier than the cliffs |
| Far | 0.80 | ochre cliffs in strata, far terraces, the Copyhouse on its own cliff | hazed toward the sky colour |
| Mid | 0.55 | the upper town on its cliff, hanji glasshouses, the aqueduct, the Āsbād | lighter, cooler than near |
| Near | 0.25 | Presshouse, workshops, Drafting Tower, trees | full colour, behind play |
| Play | 0 | terraces, bridge, stairs, Pillars, board, scaffolds, lamps | everything you can stand on |
| Fore | −0.15 | low plants, rope posts | below the walking line only: never hides a jump or a landing |

Every layer is rendered from 3D blockouts through the same gouache-and-ink compositor as the characters,
so the town and its people share one line, one palette and one paper.

## Life and sound

One WindField moves everything: lanterns and banners swing on it (`WindSway`), the scarf and coat feel it, the
wind bed rises with its gusts, and lanterns creak and notices flutter only when a gust actually reaches them.
People at work are staged in shadow, never as lit figures beside the protagonists: Orrin pulling his press lever
behind the Presshouse window, Hesper on the trestle under her bridge tapping planks with a mallet. Comma sleeps on
the plans in the Drafting Tower; when the drifting sunbeam crosses her she flicks her tail. Each of those motions
plays its own recording on the frame it happens (`RhythmicProp`); footsteps fall on the drawing where a foot
touches down, on stone or on the bridge's timber. All recordings are real (Freesound CC0, chosen and verified with
earshot); provenance in `audio/MANIFEST.json` and `docs/ASSET_LICENSES.md`.

## The three Pillars (Stage 0)

Three buildings by three different hands, each in the town's materials and none a recolour of another:

| Pillar | Form | Door | Stage 0 rule |
|---|---|---|---|
| First Pillar (Rotunda) | a round reading-room rotunda, limewash and stone ribs under a copper dome and lantern | warm, open-signalled: lamp breathing, two ochre thumbprints on the frame (a large one and a small one) | the camera blends to an authored framing shot (`CM_Pillar_Claude`); the town's printed notice says the path inside is not written in this build; nobody enters |
| Second Pillar (Spire) | a tall octagonal spire in three stone tiers banded with teal tile | a lancet doorway shut by two slatted iron leaves | locked; the leaves shudder and creak (metal) when someone comes near, the lamp dims; no entry, no opening path |
| Third Pillar (Timber Frame) | an open frame: a square timber-framed tower on a stepped plinth, paper panels and lattice screens, an open belvedere under a pyramid roof | barred behind a sliding timber grille | locked; the grille shudders and creaks (timber) on approach; no entry, no opening path |

Plaque independence conditions are recorded in `docs/ASSET_LICENSES.md`.

## Clues in the world (docs/STORY.md, Prologue)

| Clue | Where | Inspect |
|---|---|---|
| `UNCHECKED · NO PRINT` smooth page | Paper Market notice board | yes |
| Thumbprints: a pair on the first bridge post (one tiny), single prints on the others | Hesper's Qanṭara | yes (first post) |
| Hesper's chalk ticks, one per tested plank | bridge deck | yes |
| Comma asleep on the plans | Drafting Tower table | yes |
| Smooth pages leaving the Copyhouse's open shutter | far sky | - |
| Half-built scaffold, chalked foundation, empty lamp brackets | Kārgāh Row | - |
| Chalk outlines of buildings still to come | Kārgāh Row terrace wall; the east end of the Pillar terrace | yes |

Ishia and Kai each have their own line for every inspectable clue (`InspectPoint.LineFor`).

## Stage 0 to Stage 4 (data only in Milestone 1)

Each district has upgrade slots (scaffold to workshop, rope lift to brass lift, oil lamp to lantern line).
In Milestone 1 the player-facing world is always Stage 0; the dev-only simulator proves a Stage 0 to
Stage 1 transition without reconstructing the level.

**Dev harness (WS7, editor and development builds only).** `WorldStageHarness.Raise` records a stage's world events
through the ledger (the same door as every other change) and reports which slots change in the dev view (cap 4) and in
the player view (the M1 cap, Stage 0: nothing changes). Stage 1 changes all four slots (`market.lamps`, `market.board`,
`bridge.rails`, `bridge.lift`); a second raise changes nothing; the stage comes back from the save. In the game,
`-ochre-dev-stage 1` (or Ochrebound > Dev > World Stage 1 in the editor) applies it to a copy of the ledger, never the
save, and every `WorldSlot` in the scene swaps in place; the Stage 1 variants have no art in Milestone 1, and the hook
says so instead of drawing a placeholder. `tools/qa/release_check.py` proves the harness, the simulator and the hook are
compiled out of the release build (and present in the editor's assemblies, so the check is real).
