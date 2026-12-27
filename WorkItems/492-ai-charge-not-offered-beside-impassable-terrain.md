# 492 — AI is not offered a charge on an enemy 2.2" away beside impassable terrain

**Status**: todo
**Related**: #191 (found in the 2026-12-25 lopsided-game review), #489 (same family: move building)

## Goal
In the repro save the Berserkers are offered a real Charge on the Hive Lord (graded Reachable) and can execute it.
A test reproduces the geometry from a small scenario: a multi-model unit, a large enemy base, an impassable block
beside the lane.

## Notes (newest first)
- 2026-12-25: Filed. Ork Berserkers (10 models) stand 2.2" from a Hive Lord that is contesting their marker
  (29,27); the only candidate built is a 1.5" "ChargeToContact approach" Rush, they shuffle and pass, the marker
  goes neutral.
  - Save: `Scenarios/492-charge-beside-impassable.fdgsave` (cut at step 148; the Berserkers are not the acting
    unit, use `FdgLab ask <save> --moves` or `--map Berserkers`). Full game:
    `Scenarios/492-orks-vs-alien-hives.fdgreplay` (the pass is at step 163, round 2).
  - Trace: `MacroActionGenerator.BuildCharge` takes the routed branch (the straight line from the unit's centre
    clips the block at x 27-31, z 21-25). `ValidateWithBackoff` halves 12 -> 6 -> 3 -> 1.5" (first faults
    MovingThroughImpassibleTerrain + MovingThroughEnemyUnit); the unit ends 0.96" short;
    `MovementPlanner.NudgeToContact` then fails MovingThroughImpassibleTerrain because it translates the whole
    grid and the left models clip the block's corner.
  - Tried and reverted: nudging only the models with room (one flank model is free and it does not close the
    gap); shorter closing steps (0.9 .. 0.5 of the step all still clip).
  - Likely fix: a non-rigid closing move - file the unit in through the gap (the snake formation exists but is
    not used for the closing step), or aim the charge from the model nearest the target, not the unit's centre.
  - Seen once in six reviewed games.

## Decisions

## Outcome
