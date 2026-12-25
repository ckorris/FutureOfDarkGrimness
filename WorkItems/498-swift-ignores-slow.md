# 498 — Swift should ignore Slow (the engine ignores Difficult terrain instead)

**Status**: implemented 2026-12-25 - awaiting Chris's review (not yet seen in the GUI)
**Related**: #497 (found there), #436 D6 item 3 (first recorded, no number given), #434 (follow-up list), #196 F7 (where the definition came from)

## Goal
A model with Swift moves as if it did not have Slow: OPR 3.6.1 "This model may ignore the Slow rule." Swift Aura
("This model and its unit get Swift") and Swift Buff carry it to the unit. Today the supplement's `Swift` is a copy
of Strider (`ignoreTerrainEffects` / `DifficultOnly` at `Movement_OnMoveThroughTerrain`), so a Slow unit with Swift
stays at 4" / 8" and gets a terrain benefit the book does not give. Done means: the Slow penalty is not applied to a
bearer, the terrain effect is gone, an integration test beside the nearest `*RuleIntegrationTests` proves both, the
books are re-baked, and the AI and Combat Calculator read the same movement.

## Notes
- 2026-12-25 (implemented): Pure data, no engine code. The supplement's `Swift` is now one entry at
  `Movement_OnMoveActionDeclared`: `ignoreRule` "Slow" (the mechanism Bane / Rending use on Regeneration). The
  evaluator's suppression pass drops every operation whose origin rule is Slow from the same evaluation, and every
  move-budget reader goes through that evaluation: `MovementActionContext` (unit scalars and per-model budgets),
  `MovementRuleQueries.EffectiveMoveShootDistance` (the shoot-after-advance gate) and the Tactician's
  `TacticalAnalysis.ChargeBudget`. The Combat Calculator has no movement of its own. The Strider-copy terrain entry
  is gone. `Swift Aura` and `Swift Buff` were already right (they grant Swift) and are unchanged.
  - Tests: engine `Tests/SwiftRuleIntegrationTests.cs` (9: base budgets restored, Slow-only control, the gate and the
    Tactician agree, no terrain effect, only Slow is cancelled - Fast and a non-Slow penalty stand, a Swift model in
    a Slow unit, a unit-wide grant, the Buff spent by one move, and a Slow hero with Swift Aura joined to a Slow unit
    through the real `HeroJoinResolver.Apply` + `UnitCreationRules.Apply`); app `SwiftShippedDataTests.cs` (4: the
    supplement shape, Aura and Buff confer Swift, the eight books embed the same definition, a Slow unit with the
    shipped Swift advances 6").
  - Re-baked with `OFFLINE=1 scripts/bake-books.sh`: 88 books, Dead 0; only the eight books that reference Swift
    changed (AoF Dwarves, Halflings, Havoc Dwarves, Ossified Undead, Sky-City Dwarves, Volcanic Dwarves; GDF Dwarf
    Guilds, Robot Legions), three lines each. Step 2b (live per-model section shapes) was skipped; the diff shows
    nothing else moved.
  - Seven tracked army lists embedded the old definition and were rebuilt with `--reforge` (points unchanged, every
    unit re-applied by id): AoF `1k - Ossified Undead`, `2k - Dwarves - Caster-Supported Infantry`, `2k - Ossified
    Undead - Tough Elite Melee`; GDF `2k - Dwarf Guilds - Ambush and Scout-Heavy`, `2k - Robot Legions - Mixed`,
    `3k - Robot Legions`, `4k - Robot Legions`. Untracked lists were not touched; an army saved before this change
    keeps the old Swift until it is reforged.
  - Verified: engine 5037 passed, app 4308 passed, `dotnet build` 0 errors, headless smoke exit 0.
  - Not done: no GUI look. `--trace-rules` does not narrate the move-budget evaluation (it is the read-only
    path), so a traced headless game shows nothing for Swift either way; the joined-hero test is the evidence.
  - The self-play win rates of the two lists that rely on Swift (Ossified Undead 31.9%) were measured with the
    broken rule and are stale.
- 2026-12-25: Filed from #497. Shipped lists that rely on it: `armies/AoF/2k - Dwarves - Caster-Supported Infantry`
  (Berserker Lord with Swift Aura joined to Slow Berserkers) and `armies/AoF/2k - Ossified Undead - Tough Elite
  Melee` (Great Stalker with Swift Aura joined to Slow Stalkers). The second scored 31.9% over 149 self-play games.
  Open question for the design: "may ignore" on a per-model rule in a mixed unit (the Aura case covers the whole
  unit, a lone bearer in a Slow unit does not).

## Decisions
- "May ignore" is always taken: ignoring Slow never costs the bearer anything, so there is no prompt.
- A Swift MODEL in a Slow unit ignores Slow for its own budget only (the rule says "this model"); its unitmates stay
  Slow and coherency holds it back. The Aura and the Buff grant Swift to the unit, so every model ignores Slow. This
  is how the engine already treats a model-held movement rule (#093), so nothing was built for it.
- Swift cancels the rule named Slow and nothing else: other movement penalties (spell effects, Ethereal-style
  rules) and bonuses are untouched.

## Outcome
