# World design: the Sunlit Margin, Stage 0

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
| **Lokta sails** | *lokta* (Nepali) | Himalayan bark paper | windmills on the far terraces |

## The route (Stage 0)

| Metres | Place | What is there | Gameplay |
|---|---|---|---|
| 0–24 | Sūq al-Waraq | stalls under vellum awnings; the notice board with a smooth page stamped `UNCHECKED · NO PRINT`; the Presshouse window | flat start, inspect the board |
| 24–30 | Köprü steps | two stone steps up | low and high step |
| 30–46 | Hesper's Qanṭara | timber-and-vellum bridge over the gorge; thumbprints on the posts; Hesper's chalk ticks; the Sāqiya turning below | 16 m deck that flexes underfoot; falling respawns at the bridge head |
| 46–64 | Kārgāh Row | workshops, half-built scaffolds, chalk outlines of future foundations, empty wall brackets | open run; optional climb of the Drafting Tower ledges to Comma |
| 64–68 | Darb al-Aʿmida | three stairs under an arch; *To the world, for the world.* cut in the lintel | stairs up to the Pillar terrace |
| 68–106 | the Pillar terrace | Claude Code Pillar (warm door), Codex and OpenCode Pillars (shuttered) | inspect; the Claude door shows the printed notice; the others stay shut |

Far behind everything, on its own cliff, the Copyhouse is the only unlit building. Now and then a single
smooth page leaves its high window and rides the wind across the sky.

## Depth layers

| Layer | Parallax | Content | Rule |
|---|---|---|---|
| Sky | 0.96 | painted morning sky, slow clouds | never busier than the cliffs |
| Far | 0.80 | ochre cliffs in strata, the Copyhouse, lokta sails | hazed toward the sky colour |
| Mid | 0.55 | the upper town, hanji glasshouses, aqueduct | lighter, cooler than near |
| Near | 0.25 | Presshouse, workshops, Drafting Tower, trees | full colour, behind play |
| Play | 0 | terraces, bridge, stairs, Pillars, board, scaffolds, lamps | everything you can stand on |
| Fore | −0.15 | low plants, rope posts | below the walking line only: never hides a jump or a landing |

Every layer is rendered from 3D blockouts through the same gouache-and-ink compositor as the characters,
so the town and its people share one line, one palette and one paper.

## Stage 0 to Stage 4 (data only in Milestone 1)

Each district has upgrade slots (scaffold to workshop, rope lift to brass lift, oil lamp to lantern line).
In Milestone 1 the player-facing world is always Stage 0; the dev-only simulator proves a Stage 0 to
Stage 1 transition without reconstructing the level.
