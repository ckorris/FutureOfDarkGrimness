# 499 — Primal / Royal Warrior family: a 6 to hit should give an extra attack, not an automatic hit

**Status**: implemented 2026-12-25 - awaiting Chris's review (not yet seen in the GUI)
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
- 2026-12-25 (implemented): Built as the "hit-face `AddBonusAttack` sibling" #434 D7 asked for, on the #376
  Bloodthirsty Fighter mechanism (owner ruling 2026-08-22: a real child batch, no chaining).
  - Engine: `Effect.AddBonusAttackOnHit(OnRollValue, Count)` (JSON `addBonusAttackOnHit`) emits the existing
    `RuleOperation.AddBonusAttacks` from the attacker's own hit histogram (`SpecialRuleHitRolls`, so a fatigued
    swing's 6s earn nothing, #418). `RollToHitStage` folds it into `RollToHitResults.BonusAttacks` (never for a batch
    that is itself a bonus batch) and puts a chip on the hit beat ("Primal +2 attacks"). `ResolveBonusMeleeAttacksStage`
    became `ResolveBonusAttacksStage`: it sums the block-roll and hit-roll sources, handles shooting as well as melee
    (a ranged follow-up reuses the base batch's cover result), and is now also wired into `FireStage`, `StrafingStage`
    (before the strafe's morale check) and the Combat Calculator (wounds include the follow-ups, with a note).
    `CombatMath` folds the hit-roll attacks into its existing first-order follow-up pricing. `RuleFireLint` knows the
    op is consumed at hit-roll-complete. `RuleEffectVocabulary` got the new name appended (slot 84; nothing moved).
  - Data: 12 definitions switched from `addExtraHit` to `addBonusAttackOnHit` - GDF Primal, Bloodborn, Clan Warrior,
    Predator, Predator Fighter, Predator Shooter, Enhanced Bloodborn / Clan Warrior / Primal / Predator; AoF Royal
    Warrior, Enhanced Royal Warrior. Auras and Buffs grant these by name and are unchanged. The closest-valid-target
    family (Ferocious, Brutal, Devout, Lucky, Targeting Visor, Buccaneer, Brutal Gunner and their Enhanced deltas)
    says "deal 1 extra hit" and correctly stays `addExtraHit`.
  - Re-baked with `OFFLINE=1 scripts/bake-books.sh`: 88 books, Dead 0; 9 books changed (AlienHives, BloodBrothers,
    BloodPrimeBrothers, EternalDynasty, RatmenClans, SaurianStarhosts, AoF-DarkElves, AoF-DragonEmpire,
    AoF-Saurians), two lines per definition.
  - Ten tracked lists rebuilt with `--reforge` (points unchanged, every unit re-applied by id): AoF `1k - Dark Elves`,
    `1k - Saurians`, `3k - Dragon Empire`; GDF `1k - Alien Hives`, `1k - Blood Brothers`, `2k - Alien Hives - Horde
    Melee`, `2k - Ratmen Clans - Horde and Mecha-Beasts`, `3k - Eternal Dynasty`, `3k - Saurian Starhosts`, `4k - Alien
    Hives`. `1k - Blood Brothers` also picked up one stale option label from its book ("Hand Weapon" -> "Strike").
    Not touched: the `legacy-3.5` test fixture, the #488 / #489 repro saves under `Scenarios/`, untracked lists.
  - Tests: engine `BonusAttackOnHitRuleIntegrationTests` (12: the effect, the fatigue view, the melee / shooting
    gates, JSON + validator + lint, the real `FireStage` and `SwingMeleeWeaponStage` with scripted dice - rolled once,
    never chains, still has to hit, lapses on a destroyed target, the weapon's own rules apply to the follow-up dice -
    and the beat chip), one each added to `StrafingRuleIntegrationTests`, `CombatCalculatorTests` and
    `ParryRuleIntegrationTests` (a follow-up batch is parried from the rest of the pool); the Enhanced
    Bloodborn tests and the `CombatMath` pin now assert follow-up attacks (the pin runs the whole chain including the
    follow-up batch). App `BonusAttackOnHitShippedDataTests` (13: each shipped shape and text, and no rule whose text
    says "roll +1 attack" is an extra hit in either supplement or any bundled book).
  - Verified: engine 5052 passed, app 4321 passed, `dotnet build` 0 errors, headless smoke exit 0. Headless games with
    `1k - Saurians`, `3k - Dragon Empire`, `3k - Saurian Starhosts`: 5 / 21 / 16 volleys earned follow-ups, 5 / 18 / 15
    batches rolled, 0 / 3 / 1 lapsed on a destroyed target, no warnings or exceptions.
  - Not done: no GUI look (the chip and the second dice beat are untested by eye). Self-play win rates for lists
    with these rules were measured with the automatic hit and are stale; the rule is weaker now (a 6 is worth an
    attack at the unit's Quality, not a hit), so those lists will score somewhat lower.
- 2026-12-25: Filed from #497. Shipped lists that carry it: every unit of `armies/AoF/1k - Saurians` (Primal) and of
  `armies/AoF/3k - Dragon Empire` (Royal Warrior; the Dragonkin Lord adds Enhanced Royal Warrior Aura and the Jade
  Claws spell grants Enhanced Royal Warrior). Dice are histograms (`IDiceResults`), so the extra attacks have to be
  a second roll of the count the first produced, not an integer read off it.

## Decisions
- Follow-ups resolve AFTER the base batch's wounds are applied, as a separate batch (the #376 shape), not folded
  into the same hit roll. Consequences: they lapse if the base batch destroyed the target, they are a second dice
  beat, and a Blast weapon's per-hit cap reads the target's model count after the first batch's casualties.
- "This rule doesn't apply to newly generated attacks" = the follow-up dice never earn more follow-ups, from either
  source. Everything else about the weapon applies to them (Rending, Surge, Hazardous, ...), as the owner ruled for
  Bloodthirsty.
- "May roll" is always taken (an extra attack never hurts the attacker; a Hazardous weapon is the one case where a
  player might decline - not offered, same as Bloodthirsty).
- The follow-up chain now includes `ParryHitsStage`. #423 D8 said the follow-up shares the attack's Parry pool and
  handed the child that pool, but the child chain had no Parry step, so follow-up hits were never parried while
  `CombatMath` priced them as parried. Fixed here because this item makes follow-ups common in melee.
- Deferred, on purpose: a 6 rolled by a one-shot synthetic attack (Takedown Strike / Shot) or by spell hits earns
  nothing - those are not "that weapon". No shipped unit combines them with this family today.

## Outcome
