# 498 — Swift should ignore Slow (the engine ignores Difficult terrain instead)

**Status**: todo
**Related**: #497 (found there), #436 D6 item 3 (first recorded, no number given), #434 (follow-up list), #196 F7 (where the definition came from)

## Goal
A model with Swift moves as if it did not have Slow: OPR 3.6.1 "This model may ignore the Slow rule." Swift Aura
("This model and its unit get Swift") and Swift Buff carry it to the unit. Today the supplement's `Swift` is a copy
of Strider (`ignoreTerrainEffects` / `DifficultOnly` at `Movement_OnMoveThroughTerrain`), so a Slow unit with Swift
stays at 4" / 8" and gets a terrain benefit the book does not give. Done means: the Slow penalty is not applied to a
bearer, the terrain effect is gone, an integration test beside the nearest `*RuleIntegrationTests` proves both, the
books are re-baked, and the AI and Combat Calculator read the same movement.

## Notes
- 2026-12-25: Filed from #497. Shipped lists that rely on it: `armies/AoF/2k - Dwarves - Caster-Supported Infantry`
  (Berserker Lord with Swift Aura joined to Slow Berserkers) and `armies/AoF/2k - Ossified Undead - Tough Elite
  Melee` (Great Stalker with Swift Aura joined to Slow Stalkers). The second scored 31.9% over 149 self-play games.
  Open question for the design: "may ignore" on a per-model rule in a mixed unit (the Aura case covers the whole
  unit, a lone bearer in a Slow unit does not).

## Decisions

## Outcome
