# 489 — A boxed-in unit is offered no move toward the objectives in front of it

**Status**: todo
**Related**: #191 (ledger note 2026-12-19), #359 (lane clearing), #361 (terrain clearance radius), #363, #488

## Goal
Find why the Strategist's corner unit was offered only four candidates, none toward either nearby marker, and fix
it. Done = the cause is traced to a line (pruning, feasibility grading or pathing), a test reproduces it from a
small scenario, and in the two repro saves the unit is offered - and can execute - a move that makes progress
toward (70,24) or (61,24).

## Notes
- 2026-12-25: Three more causes on the same unit, all fixed, each with a test that fails without it
  (`*_MixedBaseSizes_*` in MovementPlannerTests):
  (1) `PackLine` spaced the whole line by the largest base, leaving troopers 1.2in apart (`TooFarFromAnyUnitModel`
  at every step) - ranks are now re-spaced by the bases standing next to each other.
  (2) The snake / sliver did the same along the file - each rank is now spaced off the one ahead by the bases in
  the two ranks.
  (3) A multi-file snake beside the table edge fanned its extra files off the board and never tried the other
  side (`EndedOffTable` at every step) - off-table now counts like a wall when choosing the side.
  Repro 2 now: Rush Contest on (70,24) walks 9.9in (lead 18.6 -> 10.0), every ladder for the unit reaches a valid
  move. Left as is: its 6in Advance Contest candidates stay put - forming a single file out of the blob costs more
  than 6in, and the Advance-on-objective candidates cover that move. Repro 1: several candidates still stop short
  with `EndedOnFriendlyUnit` (its own Guardians and Snipers, and an enemy gunship, crowd the only lane north);
  there is no step between 6.7in and 12in that clears the Snipers. Not changed.
- 2026-12-24 (later): **Traced and fixed, from the #191 session.** Not terrain, not pruning, not units in the way:
  the unit stands in open ground. Every move it built failed `EndedOnOwnUnitModel` at every step of the ladder.
  `MovementPlanner.ImprovePairing` swaps models between pack slots to shorten the worst move, on the assumption
  that slots are interchangeable; `PackGrid` sizes each cell for the model placed in it, so swapping the joined
  hero's 1.18in base into a 0.63in trooper cell overlapped two neighbours. Any unit mixing base sizes could not
  make a grid-pack move. Fix: only swap between models with the same footprint. Test:
  `BuildCandidate_MixedBaseSizes_DoesNotStackTheUnitOnItself` (the save's positions; fails without the fix).
  Both repro saves now offer Advance and Rush on (70,24) and (61,24); in repro 2 the Rush on (70,24) walks its
  full 12in and is the unit's top candidate.
  Still open: its Contest candidates on those markers grade `Blocked` (walk 3.2, end unchanged) - the sliver
  path, not looked at; and in repro 1 the Rush stops at 6.7 of 12in (the friendly Guardians at (61,41) / Snipers
  at (70,36) stood ahead in round 1 - the friendly-in-the-way case, untraced).
- 2026-12-24: A fourth suspect, from the #191 last-round audit (ledger note of that date): **the planner never
  routes around units.** `MovementPlanner.RouteToward` builds its route from terrain only; when a body is in the lane,
  `ValidateWithBackoff` halves the step until the move validates (16 -> 8 -> 4 -> 2 -> 1in, then stay in place). Its
  lateral re-aim only fires for a friendly parked on the ARRIVAL spot, and nothing handles an enemy in the lane. A
  move halved to nothing would then grade `Blocked` and be pruned, which matches "four candidates" here and the
  zero-length "Move" in the game. Traced instance (enemy in lane): `fdg-lab-scratch/phaseD-speed/saves/de-283.fdgsave`.
  Not yet checked against the two repro saves in this item - check which fault kinds the ladder sees there first.
- 2026-12-19: Filed. From Chris's 3k game (Strategist as Saurian Starhosts): the caster Saurian Warriors (11 models,
  deployed at about (66,45), x 64-68, z 43-46, top-right corner of a 72x48 table) stood still in round 1, passed
  in round 2, and the marker the bot itself placed at (70,24) stayed neutral all game.
- Repro 1: `FdgLab ask Scenarios/488-ai-candidates-round1.fdgsave --iters 128 --branches`. Saurian Warriors @(66,45)
  has FOUR candidates: `ChargeToContact target=Knight Veteran Combat Walker approach`, `Cast`, `Pass / intent=Hold`,
  `EngageAtRange band=MaxRange target=Knight Battle Brothers d=17.5`. Every other unit has 10-16, including
  Rush/Advance on each marker. In the game the chosen "Move" resolved to a zero-length path ("stay put").
- Repro 2: `FdgLab ask Scenarios/489-ai-boxed-in-round2.fdgsave --iters 128 --branches` (round 2, step 266). Same
  unit: `Hold`, `Cast`, `AdvanceOnObjective obj=(12,24)`, `RushObjective obj=(12,24)` - a marker 54in away on the
  far flank. Nothing toward (70,24) at 21in or (61,24).
- Terrain around it (placed by the bot): Shipping container near (65,31), Sandbag corner (cover) near (68,33),
  Shipping container near (63,18), Sunken mire (difficult, dangerous) near (56,26). Friendly Gecko Snipers scouted
  to (70,36) and Saurian Guardians stood at (61,41) in round 1; both had moved on by round 2.
- Suspects, none traced: (a) the objective plans grade `EFeasibility.Blocked` (MacroActionGenerator about lines
  742-818) and are pruned, because the route through the gap between the container and the table edge fails the
  formation-wide clearance radius (#361) although models could file through; (b) family pruning keeps the wrong
  survivor; (c) a caster-specific cut. The generator does add Advance and Rush for every marker (about line 145),
  so something removes them later.
- Related but out of scope: the bot built this pocket itself (terrain placement, then deployment behind it). If the
  trace shows the pocket is truly impassable for the unit, say so and file the placement/deployment side separately.

## Decisions

## Outcome
