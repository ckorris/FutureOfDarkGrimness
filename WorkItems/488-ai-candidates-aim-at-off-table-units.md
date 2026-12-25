# 488 — AI move candidates aim at units that are not on the table

**Status**: done
**Related**: #191 (found in a Phase D replay review, ledger note 2026-12-19), #474 (`fdglab ask`), #489

## Goal
The Tactician/Strategist never generates a move candidate whose target is a unit it cannot reach or attack that way:
an enemy still in reserve (Ambush, off-table Aircraft, embarked), and - if the rules say so - a charge approach on an
Aircraft. Done = the filter is in the generator (and anywhere else that lists enemies for targeting), a test pins it,
and the repro below no longer offers those candidates.

## Notes
- 2026-12-25: Fixed. `MacroActionGenerator.LivingEnemies` and `LivingFriends` keep only units for which
  `GetIsOnBattlefield()` holds (not in reserve, not embarked, not flown off, a living model placed), and the charge
  family skips an Aircraft (the engine does not allow charging one: `ClosestValidTarget`, `ChooseMeleeDefenderStage`).
  An Aircraft is still a shooting target. Test: `Enumerate_NeverTargetsUnitsOffTheTable_OrChargesAnAircraft`
  (fails without the fix). The repro save no longer offers a candidate against Knight Destroyers or a charge on
  the Knight Light Gunship.
  Other lists checked: `ClosestTargetEstimate` (both loops) and `MovementPlanner`'s enemy and friendly footprints
  already skip off-table units. Not checked: the token / position encoders used by the nets, and
  `TacticalAnalysis.PlayersNearObjective` (no on-table test, only matters for a marker within 3" of the corner).
- 2026-12-19: Filed. Evidence: `Scenarios/488-ai-candidates-round1.fdgsave` (cut at step 71 of a 3k game, round 1;
  Knight Destroyers are held in Ambush, positions (0,0)). Run
  `FdgLab ask Scenarios/488-ai-candidates-round1.fdgsave --iters 128 --top 3 --branches`: the root lists
  `ChargeToContact target=Knight Destroyers approach` for Saurian Warriors @(33,45) (tied first, prior 0.116),
  Saurian Guardians @(61,41) and others, and `ChargeToContact target=Knight Light Gunship approach` (an Aircraft)
  for the Triceratops. These take root slots the search then spends visits on.
- Where: `FutureOfDarkGrimness/Ai/Tactician/MacroActionGenerator.cs`, `LivingEnemies` (about line 1041) filters only
  on "not allied and has a living model". `ReserveRules.IsInReserve(unit)` already exists and is used by
  `MarkerTerms` and `RoundEndProjection`. `LivingFriends` has the same shape: check Escort / Concentrate / Block
  candidates against embarked or reserved friends (Vulturedactyls embarked at (0,0) in the same save).
- Not verified: whether OPR 3.6.1 forbids charging Aircraft and whether the engine enforces it. Check the rulebook
  and `AircraftRules` before filtering; if a charge is legal, leave that candidate alone and say so here.
- Also check the other enemy lists the planner scores against (`TacticianPlanner`, `TacticalAnalysis`, the token
  and position encoders) for the same gap; record what was checked.

## Decisions

## Outcome
Done 2026-12-25: off-table units are no longer enemies or friends to the move generator, and Aircraft are not
charge targets. Engine suite green, repro confirmed.
