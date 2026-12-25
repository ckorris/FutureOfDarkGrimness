# 491 — AI casts "next attack" buffs on units that will not attack, and marks targets nobody can exploit

**Status**: done 2026-12-25 - on `master`; decisions below approved by Chris 2026-12-25
**Related**: #191 (ledger note 2026-12-19), `Ai/Tactician/SpellValuation.cs`, #377

## Goal
Spell valuation prices a one-shot buff or mark by whether it will be used. Done = a "next time" grant is worth
little on a unit with no attack available this round (no ranged weapon in range, no charge in reach), a mark such
as Toxin Mist is worth little on a target no friendly can hit well, and holding tokens is preferred when nothing
is worth casting; tests on `SpellValuation` pin each case.

## Notes
- 2026-12-25: **Rules finding (asked for first): these effects do not expire at round end.** A "next time" grant
  (`Effect.AddRule`, `ELifetime.NextTrigger`) is a RuleGrant token with `TokenClearTrigger.FirstTrigger` - it
  waits until the rule fires. A mark (`Effect.MarkTarget`) is a Mark token with `ManualOnly` - it waits for the
  first friendly attack into the target. So the item's title is wrong on "expire": the round-1 Guardians cast
  is early, not lost, and the item narrowed as predicted to target choice and to the mark's exploitability.
  Tokens carry over as well, though, so a cast nobody can use this round is never better than holding.
- 2026-12-25: Fixed in `SpellValuation.TargetValue` (now takes the table state from `Rank` and the planner's
  target pick). The flat placeholder (`CastEffectStaticFraction` x unit value) is multiplied by
  `UseThisRoundFactor`:
  - one-shot ATTACK buff on a friend (the granted rule has an attacker-seat entry on a Shooting_/Melee_ hook,
    looked up through the evaluator's resolver): 1 when the unit can still attack some enemy this round (not
    yet activated, or it is the caster; a gun that reaches after an Advance, or a charge that reaches, never
    onto an Aircraft) AND the granted rule raises that attack's expected wounds (CombatMath's hypothetical-rule
    estimate - so Furious on a unit that can only shoot counts for nothing); else `CastNoUseThisRoundFraction`.
  - mark on an enemy: best expected share of the target removed by any friendly attack still available this
    round, divided by `CastMarkFullValueKillFraction`, clamped to [floor, 1].
  - defensive grants, movement grants, auras and anything the evaluator cannot look up: unchanged.
  Tests: `TacticianCastingTests` (#491 block, 9 cases). Engine suite 5046 green, headless smoke exit 0,
  `ask` on the repro: same pick, same node count, same time (3.8s) before and after.
- 2026-12-25: **Repro check, honestly:** in `Scenarios/488-ai-candidates-round1.fdgsave` the bot's casts are
  the SAME after the fix (seeds 3 and 11): Celestial Roar on Warriors + Ankylosaurus + Guardians, Toxin Mist on
  the Gunship. Under the bot's own play both pay off that round - the Warriors shoot the Gunship 3-5" away
  straight after (Enhanced Primal added a hit, Bane re-rolled a save), the Ankylosaurus has it in range, and the
  Guardians ride along as a free third target of a cast already worth making. The first version of the fix (reach
  only, no "does the rule help" test) made it swap to Fateful Guidance - Furious, charge-only - on two units that
  could only shoot; that is what the hypothetical-rule test is for, pinned by
  `OneShotAttackBuff_MustMatchTheAttackTheUnitCanMake`.
- 2026-12-19: Filed. In Chris's 3k game, round 1, activation 4 (replay steps 74-81), the Strategist's Saurian
  Warriors caster spent all 4 tokens: Celestial Roar (3 tokens, Enhanced Primal "next time") on itself (no target
  in range), Saurian Guardians (melee only, no charge possible in round 1) and the Ankylosaurus; then Toxin Mist
  (Bane for the next friendly attacker) on the Knight Light Gunship, an Aircraft the only shooter in range hit on
  5+. The Ankylosaurus' grant was spent on that missed shot.
- Repro: `Scenarios/488-ai-candidates-round1.fdgsave` is the position at the start of that activation
  (`--headless --scenario ... --all-ai` plays it on).
- First establish from the rules data whether these grants last past the round; if they persist until used, the
  round-1 cast on the Guardians is less wrong than it looks, and the item narrows to the Aircraft mark and to
  target choice. Record the finding before changing weights.

## Decisions
- 2026-12-25 (Claude; approved by Chris the same day): weights `CastNoUseThisRoundFraction = 0.02` and
  `CastMarkFullValueKillFraction = 0.25` are reasoned, not benched (the item is exempt from the bench bar). The
  floor is non-zero so an unusable unit can still be a free extra target, and small enough that such targets
  alone never pay for a token.
- 2026-12-25: **Not done, on purpose:** (a) line of sight is not asked when deciding "can attack this round"
  (the unit's end position is unknown); (b) no preference for the unit that will attack SOONEST or hardest
  among usable buff targets - value still ranks them; (c) a caster already at the token cap gains nothing by
  holding, and is not special-cased; (d) the mark's own rule (Bane vs something weaker) is not priced, only
  the attack that would claim it; (e) a buff on an attack that already overkills its target counts as unused.

## Outcome
A one-shot attack buff is worth its usual value only on a unit that can make an attack this round which the buff
improves; a mark is worth as much as the best attack that can still claim it. Otherwise they are worth almost
nothing and the bot keeps its tokens. The effects themselves were found to last until used, not to expire.
