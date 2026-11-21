# Progression and economy

Code: `Ochrebound.Core.Progress` (Economy.cs, SaveStore.cs). Tests: `Tests/EditMode/ProgressionTests.cs`.

## Two currencies that never mix

- **Inkmarks**: stamped ink tokens, spendable. Earned from one-time sources (in Milestone 1, eight practice
  tokens on the Stage 0 route, 5 each). Only cosmetics cost Inkmarks.
- **Proof-Seals**: earned once per mandatory chapter, never spent, never bought. They are the only thing a
  Pillar requires. (No chapter exists in Milestone 1, so no seal is earnable in play; the catalog holds the
  planned Claude, Codex and OpenCode seals so the rules and tests are real.)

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
| `EveryReachableEconomyStateKeepsEveryPillarReachable` | Breadth-first search over every reachable (tokens, purchases, seals) state of the Milestone 1 catalog: 26,624 states. Every one has a non-negative balance and every Pillar reachable. The tokens are interchangeable (equal value), so counting them is exact. |
| `RandomPurchaseOrdersNeverSoftLockThePillars` | 2,000 random adversarial runs (5 seeds × 400) of 60 mixed events each, then finishing the chapters: every Pillar opens; balance = earned − spent at every step; replay rebuilds the identical state. |
| `ZeroCosmeticAndBuyEverythingRunsBothFinish` | Buying nothing and buying everything both end with all three Pillars open. |
| `InkmarksAloneNeverOpenAPillar`, `ClaimsAreOneTimeAndBalancesNeverGoNegative`, `SealsAreEarnedOnceAndGatedItemsWaitForThem`, `EquipRequiresOwnershipAndTheRightCharacter` | The individual rules. |

## Saves: corruption resistance, honestly scoped

`SaveStore` writes the ledger as text plus a SHA-256 of the body: temp file, flush to disk, read back and
validate, then an atomic replace that keeps the previous good file as `.bak`. On load: main file, else the
backup, else a fresh start, with the reason reported. A save that parses but describes an impossible
ledger (Codex without Claude seals, a token claimed twice, a negative balance) is refused.

This is **corruption** resistance, not anti-cheat. On a computer the player controls, anyone can write a
legal ledger with a text editor; the checksum detects torn writes and disk damage, not intent. Ochrebound
is single-player and offline, so that is the right guarantee.

Tests: round trip, torn write and flipped bit (both recover from `.bak`), hand-forged impossible states
(refused), and forward migration from the prototype schema.
