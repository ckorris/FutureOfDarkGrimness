# 499 — Primal / Royal Warrior family: a 6 to hit should give an extra attack, not an automatic hit

**Status**: todo
**Related**: #497 (found there), #436 D6 item 4 (first recorded, no number given), #434 (follow-up list), #433 (Enhanced family)

## Goal
OPR 3.6.1: "For each unmodified roll of 6 to hit when attacking, this model may roll +1 attack with that weapon. This
rule doesn't apply to newly generated attacks." The engine's definitions use `addExtraHit` (a hit that needs no
roll), so every bearer is stronger than the book: at Quality 4+ an extra attack hits half the time. Covers the names
that share the text - Primal, Royal Warrior, Bloodborn, Clan Warrior, Predator (+ Aura), Predator Fighter, Predator
Shooter (+ Aura) - and Enhanced Royal Warrior (5-6 instead of 6) with its Aura. Done means: the extra attacks are
rolled to hit with the same weapon and modifiers, do not generate further attacks, an integration test proves it,
the books are re-baked, and the AI's `CombatMath` and the Combat Calculator price it the same way.

## Notes
- 2026-12-25: Filed from #497. Shipped lists that carry it: every unit of `armies/AoF/1k - Saurians` (Primal) and of
  `armies/AoF/3k - Dragon Empire` (Royal Warrior; the Dragonkin Lord adds Enhanced Royal Warrior Aura and the Jade
  Claws spell grants Enhanced Royal Warrior). Dice are histograms (`IDiceResults`), so the extra attacks have to be
  a second roll of the count the first produced, not an integer read off it.

## Decisions

## Outcome
