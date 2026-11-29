# 485 — After a Counter / Unwieldy role swap the post-melee disengage moved the wrong unit

**Status**: done (engine `087dbfed`; the superproject commit `485: ...` bumps the pointer with this file). Not a GUI
item, but one glance is listed below. Owner review asked on D3 (a related reading, flagged, not changed).
**Related**: #417 (3.6 melee: pile-in / consolidation), #422 (Counter / Brace), #431 (Unwieldy as a weapon rule),
#339 (wipeout survivor consolidates from either seat), #020 (`ChargingUnit` capture), #477 (found during its review;
its Immobile consolidation check now sees the right unit)
**Branch**: `feature/opr-3.6.1` in both repos (filed there from `origin/master` max 484, see `Reconciliations.md`).

## Goal

Core Rules v3.6.0 (unchanged in 3.6.1): "If either unit is destroyed, the other may move by up to 3", else chargers
must move back and separate by 1" (if possible)." `DetermineStrikeOrderStage` calls `context.SwapCombatRoles()` when
a Counter defender strikes first or an Unwieldy charger strikes last, which swaps `AttackingUnit` / `DefendingUnit` on
the combat context for the rest of the melee. `ConsolidateStage` chose `attackerAlive ? AttackingUnit : DefendingUnit`,
so when both units survived a swapped melee the CHARGED unit got the 1" "chargers must move back" request and the
charger never separated. Done = the charger disengages after a swap, proven through the real stage graph, with every
other post-swap role reader checked.

## Notes

- 2026-11-28: **Reproduced, fixed, filed.** New `RoleSwapConsolidationRuleIntegrationTests`
  (`WhenBothSurvive_TheChargerFallsBack_WhoeverStruckFirst`, cases Counter / Unwieldy / None) drives the real
  `MeleeStage` graph - charge, strike order, swings, strike-back, result, fatigue, consolidation - with every die a 4 and
  both units Defense 2 (every hit saved, both survive). Before the fix Counter and Unwieldy FAILED (the disengage request
  named the defender and went to the defender's player); the no-swap control passed. Fix in `ConsolidateStage`: the
  wipeout survivor stays seat-neutral (#339), the disengaging unit is the `ChargingUnit` capture (falling back to the
  attacker seat when a melee has no charge capture) - the same capture `PileInStage`, `ApplyFatigueStage` and
  `PostMeleeStage` already read. All three cases pass after it.
  - Verify: engine 4730 -> 4733 passed (1 skipped), app 4236, `dotnet build` 0 errors, `--validate-rules` (both) OK 401,
    shipped coverage Total 30864 / Dead 0, headless smoke exit 0 with `Game result:` and `Replay saved to:`.

## Post-swap readers of AttackingUnit / DefendingUnit (verdict each)

Stages that run after `DetermineStrikeOrderStage` in `MeleeStage` (and its `StrikeBackStage` child):

| Reader | Uses the seats for | Verdict |
|---|---|---|
| `ResolveRavageWoundsStage` | the unit about to swing rolls its Ravage | correct by design - the swap is what puts the first striker in the Actor seat |
| `PileInStage` | the charged unit piles in | already reads `ChargingUnit` (#417 fix) |
| `DetermineInRangeAttackersStage` / `DetermineInRangeDefendersStage` | who may swing / strike back | correct - role-based |
| `ResolveMeleeExtraAttackStage`, `ChooseMeleeWeaponStage`, `SwingMeleeWeaponStage`, `DetermineCanKeepSwingingStage`, `ResolveBonusMeleeAttacksStage`, `ParryHitsStage` | the current swinger and its target | correct - role-based |
| `OfferStrikeBackStage` | asks the second striker's player | correct - after a swap that is the charger |
| `StrikeBackStage` | builds the second striker's context (roles reversed again) | seats correct; see D3 for the charge flag |
| `DetermineMeleeWinnerStage` | sums wounds taken per side; the start-of-melee snapshots swap with the roles | correct - role-neutral |
| `DetermineMoraleSaveNeededStage` / `RollForMoraleStage` / `AssignMeleeMoralePenaltyStage` | the loser, from the winner result computed on the same seats | correct |
| `ApplyFatigueStage` | the swinger, the `ChargingUnit` capture, the striker-back | correct (#020) |
| `ConsolidateStage` | wipeout survivor / disengaging unit | **was wrong for the disengage; fixed** (wipeout half correct, #339) |
| `ResolveMeleeReflectStage` | both combatants, symmetric | correct |
| `PostMeleeStage` | orders the post-melee moves charger-first via `ChargingUnit` | correct |
| `RetreatingStrikePostCombatStage` | reads the post-combat mover, not the seats | correct |

Resolvers: every consolidation resolver takes the unit from the request (`ConsolidationMoveRequest.UnitDataBinding`)
and the player from `TargetPlayerID`, so with the fix all of them see the charger - `GuiConsolidationMoveResolver`
(`UnitDataBinding`, `TargetPlayerID` for previews and footprints), the CLI `ConsolidationMoveResolver` (same), and the AI
`AiConsolidationMoveResolver` (moves the request's unit away from the nearest enemy of its own player; the request now
reaches the charger's resolver). No resolver re-derived the unit from the table.

## Decisions

- **D1 Read the charge capture, not the seat**, exactly as `PileInStage` does; the fallback to the attacker seat keeps
  a melee with no charge capture (none in the current graph) behaving as before.
- **D2 The wipeout branch is untouched** - "the other may move by up to 3"" is the survivor, whichever seat (#339).
- **D3 (flag, not changed) A Countered / Unwieldy charger's swings are no longer "charging".** `SwapCombatRoles`
  clears `_isCharging` and `StrikeBackStage` builds the charger's context without it, so charge-only rules (Furious,
  Thrust, "when charging" army rules) do not fire for a charger that strikes second. The text reads "When charging,
  ..." and the unit did charge, so this may be wrong - but it is deliberate, older behaviour, pinned by
  `CombatMathPinTests` (":522 Counter's swap strips the charge", ":880 a Countered charge loses its charge, and with it
  the launch distance"). It is a rules reading, not the seat mistake #485 is about, so it is left for Chris to rule on.

## GUI glance (owner)

- [ ] Charge a unit with Counter (or charge with an Unwieldy weapon) so both survive: the charger, not the target, is
  asked to move back 1".

## Outcome

Fixed in `ConsolidateStage` with a three-case integration test through the real melee graph; every other post-swap
reader checked (table above); one related rules reading (D3) flagged for the owner, not changed.
