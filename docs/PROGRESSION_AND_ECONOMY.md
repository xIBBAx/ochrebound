# Progression and economy

Code: `Ochrebound.Core.Progress` (Economy.cs, SaveStore.cs). Tests: `Tests/EditMode/ProgressionTests.cs`.

## Two currencies that never mix

- **Inkmarks**: stamped ink tokens, spendable. Earned from one-time sources (in Milestone 1, eight practice
  tokens on the Stage 0 route, 5 each). Only cosmetics cost Inkmarks.
- **Proof-Seals**: earned once per mandatory chapter, never spent, never bought. They are the only thing a
  Pillar requires. The First Pillar's path is five chapters and holds five seals (`seal_claude_1` to `_5`,
  `Catalog.FirstPillarSeals`); the story's five chapters press them (docs/STORY.md). The Second and Third
  Pillars' paths are planned at three seals each. The Second Pillar asks for the whole First Pillar path; the
  Third asks for that and the Second's three.
- **Pillar unlocks** are recorded by the story, never bought: pressing the First Pillar path's last seal (Chapter
  5, "The smooth page") records the Second Pillar's unlock in the same ledger, straight after the seal
  (`StoryService.Record`, from the lesson's `Tunes`). The ledger refuses it if any of the five seals is missing, so
  a save can only hold it with the whole path. `LessonTests.TheWholeFirstPillarPathTunesTheSecondPillar` walks the
  chapters' seals in order and finds it refused before each one and accepted after the last.

No real money, no randomness, no loot.

## The Atelier (spending Inkmarks)

The dyer's stall in the Paper Market and the Atelier slip in character select show the same rows
(`AtelierModel`, engine-free and unit-tested): each of the character's garments with an honest status (worn,
yours, a price you can pay, a price you cannot yet pay, or "needs a Proof-Seal (not in this build)"). Moving the
selection tries the dye on the live character; Confirm records `ItemPurchased` (if needed) and `ItemEquipped`
through the ledger, so the same rules apply as everywhere else: a seal item stays locked however many Inkmarks
are held, and a refused event shows the rule's own reason. Purchases and outfits persist with the save
(`AtelierTests.BuyingAndWearingSurvivesASaveAndReload`). Milestone 1 wardrobe: Ishia (scarf: vermilion, saffron
15, indigo 25; tunic: teal, madder 20, ochre 30 + seal), Kai (coat: indigo, forest 20, oxblood 30 + seal; scarf:
rust, ash 15). Stage 0 holds 40 Inkmarks, so every Inkmark-only item can be had, but not all at once.

## The ledger

Progress is an append-only list of events: character chosen, Inkmark claimed, seal earned, item purchased,
item equipped, Pillar unlocked, world event applied. Nothing else is stored. Balances, ownership, unlocks
and world stages are recomputed by replaying the list through one rule set (`Rules.Check` / `Rules.Apply`),
and a ledger containing any event that was illegal at its position is refused as a whole.

## Theorem: no reachable sequence of purchases can block a mandatory Pillar

Let a state be *S = (C, O, Σ)*: claimed sources *C*, owned items *O*, earned seals *Σ*. Events change it:

1. **claim(k)**: legal iff *k ∉ C*. Effect: *C ∪ {k}*. Balance *+v(k)*.
2. **earn(σ)**: legal iff *σ ∉ Σ* (a chapter is completed). Effect: *Σ ∪ {σ}*. No effect on *C, O* or the balance.
3. **buy(i)**: legal iff *i ∉ O*, *req(i) ⊆ Σ* and *price(i) ≤ balance*. Effect: *O ∪ {i}*, balance *−price(i)*.
   It does not touch *Σ*.
4. **unlock(p)**: legal iff *req(p) ⊆ Σ*, where *req(p)* is a set of seals.

*Proof.* The legality of **unlock(p)** depends on *Σ* alone. The only event that changes *Σ* is **earn**, and
its legality depends only on *Σ* (never on the balance, *C* or *O*). So from any reachable state, the
sequence "earn every missing seal in *req(p)*, then unlock(p)" is legal, whatever was bought before.
Purchases can lower the balance, but nothing a Pillar requires depends on the balance. ∎

Corollaries enforced by the rules: the balance is never negative (buy requires *price ≤ balance*); a
one-time source cannot be claimed twice; a seal cannot be earned twice; a Pillar never opens without its seals.

## How the tests check it

| Test | What it proves |
|---|---|
| `EveryReachableEconomyStateKeepsEveryPillarReachable` | Breadth-first search over every reachable (tokens, purchases, seals) state of the Milestone 1 catalog: 106,496 states (eleven seals). Every one has a non-negative balance and every Pillar reachable. The tokens are interchangeable (equal value), so counting them is exact. |
| `RandomPurchaseOrdersNeverSoftLockThePillars` | 2,000 random adversarial runs (5 seeds × 400) of 60 mixed events each, then finishing the chapters: every Pillar opens; balance = earned − spent at every step; replay rebuilds the identical state. |
| `ZeroCosmeticAndBuyEverythingRunsBothFinish` | Buying nothing and buying everything both end with all three Pillars open. |
| `InkmarksAloneNeverOpenAPillar`, `ClaimsAreOneTimeAndBalancesNeverGoNegative`, `SealsAreEarnedOnceAndGatedItemsWaitForThem`, `EquipRequiresOwnershipAndTheRightCharacter` | The individual rules. |
| `EveryReachableStateKeepsTheRules` (WS7) | The Milestone 1 economy explored **to closure**, every event kind (character choice, claims, purchases, equips for both characters, Pillar attempts, world events, unknown ids) tried in every state; no Proof-Seal events, since M1 has no chapter. Result: **928 reachable states, 9,040 legal transitions, 30,528 refused events**, 0.5 s. At every state: Inkmarks >= 0 and exactly earned minus spent; Codex and OpenCode never open; no seal item owned; every equipped item owned, in its slot and on its character; the path that reached it replays to the identical state. Then, from every reachable state, earning the seals opens Codex and then OpenCode: no sequence of purchases can block a mandatory Pillar. One reduction, sound by symmetry: the eight claims are interchangeable, so they are taken in a fixed order. |

## Saves: corruption resistance, honestly scoped

`SaveStore` (hardened in WS7) writes `OCHREBOUND-SAVE <schema>`, one `Kind|Id|Arg` line per event and a SHA-256 of
everything above. Writing: the whole file goes to `.tmp`, is flushed to the disk (`FileStream.Flush(true)`), read back
and fully validated (checksum, schema, every event legal under `Rules`), and only then atomically replaces the save.
The previous save becomes `.bak` only if it was itself good, so a damaged file can never push a good backup out; a
damaged save is moved aside as `.corrupt-<utc>` (the three newest are kept), never deleted. Loading, in order: a fully
written `.tmp` that extends the save (a crash between writing and replacing: the newest progress is finished, not
lost), the save, the backup, a fresh start, always with the reason. Whatever loads is exactly a ledger the game wrote
and the rules accept. A save that parses but describes an impossible ledger (Second Pillar without First Pillar seals, a token
claimed twice, a negative balance) is refused, and the game refuses to write one.

| Damage (`SaveHardeningTests`, real files) | Outcome |
|---|---|
| none / no files | Loaded exactly / Fresh |
| truncated save, good backup | RecoveredFromBackup, the backup's ledger |
| one flipped byte, no backup | CorruptStartedFresh, "checksum mismatch", nothing invented |
| garbage, empty file | CorruptStartedFresh, "not an Ochrebound save" / "empty" |
| save missing, backup present | RecoveredFromBackup |
| save and backup both bad | CorruptStartedFresh, both reasons reported |
| future schema (valid checksum) | refused as "unknown schema", never guessed |
| impossible ledger (valid checksum) | refused as "impossible state"; writing one throws |
| crash after the temp write, before the replace | RecoveredInterruptedSave, the newer ledger |
| torn temp, or a complete temp that does not continue the save | ignored; the save loads |
| writing over a damaged save | the good backup survives; the damaged file is quarantined |
| repeated damage | only the newest three quarantined files are kept |
| prototype schema 0 | migrated forward and loaded |

The one window .NET cannot close: directory entries cannot be fsynced, so a power cut in the instant of the rename
can lose that rename; the temp and backup recovery above cover it.

This is **corruption** resistance, not anti-cheat. On a computer the player controls, anyone can write a
legal ledger with a text editor; the checksum detects torn writes and disk damage, not intent. Ochrebound
is single-player and offline, so that is the right guarantee.

Older tests (round trip, torn write, flipped bit, forged states, migration) remain in `ProgressionTests`.
