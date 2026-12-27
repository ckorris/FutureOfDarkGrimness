# 500 — AI casts one-shot buffs and debuffs instead of damage spells

**Status**: in-progress - implemented on branch `500-spell-buff-pricing` (both repos), not merged
**Related**: #491 (same file, the "will it be used" half), #191, #493, `Ai/Tactician/SpellValuation.cs`

## Goal
A one-shot ("next time") attack buff or debuff is priced by the damage it adds or prevents, in the same
currency a damage spell earns, so the bot casts a damage spell when that is worth more. Done = tests on
`SpellValuation` pin the pricing, and a caster-heavy list casts damage spells in bench games.

## Notes
- 2026-12-25: **Measured, same seeds, old pricing against new** (`fdg-lab-scratch/faction-spread/ab`, both built
  from `90176a5`; the caster-heavy High Elf list against the other seven main-2k lists, 8 games each, Strategist
  iters:128 both sides, 56 games an arm). Casts a game: Creator of Illusions 7.4 -> 0.2, Shattering Curse
  3.5 -> 7.4, Psy-Destruction 3.0 -> 3.8, Elemental Seeker 4.2 -> 3.1, Blessing of Souls 0.2 -> 0.2. Score
  39.3% +- 5.8 -> 42.9% +- 5.9: the behaviour changed as intended, the win rate did not move by more than the
  noise. Note the OLD arm is already far from the 76-cast sample above: today's assist fix (`4a786b19`) and
  #491 had freed the tokens and stopped the unused range buffs, and that list now scores about 40%, not 21-27%.
  Engine suite 5074 green (1 skipped, as before), full build clean, headless smoke exit 0.
- 2026-12-25: Found while asking why bot-vs-bot win rates differ by faction (Chris, via Purple). In 8 recorded
  games of `2k - High Elf Fleets - Caster-Heavy` (`fdg-lab-scratch/phaseD-route/stalls4`) the bot cast 76
  spells: 30 Creator of Illusions (enemy strikes last when charging, once), 25 Blessing of Souls (+4" range,
  once; 20 of 23 on the 475-point Great Elemental), 14 Hidden Spirits (+1 to hit shooting, once) and 7 damage
  spells. The list has 495 points of caster heroes. Across the wide pool the three lists with over half their
  points in casters score 21%, 32% and 33%.
- 2026-12-25: Cause: every non-damage effect priced `CastEffectStaticFraction` (0.2) x the TARGET's value. A
  buff on a 475-point unit priced 0.95; four hits into a 250-point unit price about 0.3. #491 cut that to a
  floor when the effect cannot be used this round, but a usable one kept the full 0.2.
- 2026-12-25: Fixed in `SpellValuation.TargetValue` (`TryMeasureOneShotAttackEffect`). For `Effect.AddRule`
  with `ELifetime.NextTrigger` whose rule is used by attacking (an attacker-seat entry on a Shooting_/Melee_
  hook, #491's test):
  - on a friend: the largest gain, over enemies that unit can still attack this round, of (share of the enemy
    removed with the rule - share without) x the enemy's value;
  - on a foe: the largest saving, over our units that enemy can still attack this round, of the same
    difference the other way round;
  - never below #491's unused-effect floor; #491's "cannot be used this round" test still runs first.
  Tests: `TacticianCastingTests` (#500 block, 4 cases).

## Decisions
- **Measure, do not retune the flat fraction.** Lowering `CastEffectStaticFraction` would have kept pricing a
  buff by the size of its bearer, which is the wrong quantity: +4" range is worth the same few wounds on a
  475-point unit as on a 100-point one. CombatMath already prices an attack with a hypothetical rule (#491).
- **The best single attack, not the expected one.** The bearer picks its own target, and the gain is taken
  over the enemy it gains most against. Optimistic for a debuff (the enemy picks where its attack goes), the
  same optimism the mark pricing has.
- **Deferred, still on the flat 0.2 x bearer value:** defensive grants (Stealth), morale grants (Enhanced
  Hive Bond), movement grants, lasting (not one-shot) rules, "-1 to hit once" roll-modifier debuffs (the
  importer emits those as granted roll modifiers, not `AddRule`), conditional and forced-move spells, and a
  rule whose worth is not extra wounds on the bearer's own attack (strike order: Unwieldy in melee now prices
  at the floor). These can still outbid a damage spell; pricing them needs a defence-side and a morale-side
  estimate. Not filed as an item yet.

## Outcome
