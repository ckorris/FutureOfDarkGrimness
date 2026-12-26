# 501 — AI game setup: side choice, deployment and terrain placement

**Status**: todo - filed 2026-12-25, not started
**Related**: #191 (A4b, A4b-2, A5-9), #466, #467, #493, #500, `Ai/Resolvers/AiChooseDeploymentZoneResolver.cs`,
`Ai/Tactician/Resolvers/TacticianPlaceObjectsResolver.cs`, `Ai/Tactician/Resolvers/TacticianPlaceObjectiveResolver.cs`,
`Ai/Resolvers/AiPlaceOneTerrainResolver.cs`, `Ai/Tactician/DeploymentMatchup.cs`

## Goal
The bot makes its setup decisions (which side to take, where each unit deploys, where its terrain and
objectives go) by looking at the table and at both armies, instead of by a fixed or army-blind rule. Done =
each facet below is either built with a test and a bench check, or explicitly closed as not worth it with the
reason recorded here. One facet per slice.

## Facets (ordered by expected value for effort)
1. **Side choice has no logic.** `AiChooseDeploymentZoneResolver` returns `AvailableZones[0]`. The roll winner
   chooses in `ChooseMapSideStage`, after terrain and objectives are on the table, so everything needed to
   judge a side is known: path distance from each zone to each objective (the same route measure deployment
   and movement already use, #264), Dangerous or blocking terrain inside or just in front of the zone (#466),
   cover within reach of the zone for a shooting army, open lanes for a fast or melee army. Score both zones
   for our army and, where it matters, for the enemy's, and take the better one.
2. **Deployment ignores cover.** Recorded as deferred in #191 ("cover-aware centre choice deferred to a later
   A4b sub-slice") and in the class comment of `TacticianPlaceObjectsResolver`; never built. Shooters and
   fragile units should prefer a block centre in or behind cover and out of the enemy's opening lines of fire
   when one is available near their lane.
3. **Deployment does not check its own firing lanes or opening threat.** Shooters sit a fixed 3-6" back from
   the zone edge by range band. Nothing asks whether the spot can see the objective it is covering, or
   whether an enemy unit already on the table can shoot or charge it in round 1. Likely related to #493
   (gun units that then rush forward).
4. **Deployment matchup scoring is deliberately rough** (#191 A5-9: one nominal engagement range, best weapon
   set only). Revisit only if facets 1-3 leave a measurable gap.
5. **Terrain placement does not suit the bot's own army.** Deferred in #467 as an open design fork and never
   put to Chris: zones are unknown at terrain time, so it can only be "terrain my army likes somewhere
   mid-table" (line-of-sight blockers for a melee army, open fire lanes for a gunline), and it needs a scoring
   pass over the army list. #467 also left the template draw random on purpose (it interacts with the terrain
   points budget, #301). **Design fork - get Chris's sign-off before building.**
6. **Objective placement uses one lever.** `TacticianPlaceObjectiveResolver` only chooses bunched versus
   spread along X by army profile; it ignores terrain already placed (a marker behind a blocker or inside
   Dangerous terrain) and the enemy's army. Sides are unknown at this point too.
7. **Slow armies.** A slowed army that deploys at the wrong end of a blocked lane loses a turn it cannot make
   up. Check that lane choice in deployment weighs route length by the unit's own speed, not just whether the
   lane is walled off.

## Notes
- 2026-12-25: Filed from the faction win-rate investigation (`fdg-lab-scratch/faction-spread`). Evidence that
  setup matters: with `iters:128` the same list swings widely by seed. Dwarf Guilds "Walker Guild" scored
  14-93% across four seeds against the same seven opponents (64% overall), and 32% on two other seeds in a
  full-pool bench. Terrain is drawn from the seeded stream; the rest of setup is deterministic. Not yet
  confirmed by comparing two replays of one seed that the whole opening repeats - do that first.
- 2026-12-25: Measuring this needs many seeds per pairing, not many games per seed. Changing setup shifts every
  list's win rate, so bench a facet as old-versus-new on the same seeds (the #500 A/B pattern), not against
  earlier pool results.

## Decisions
- Facet 5 (and any change to which terrain pieces the bot picks) is a design fork for Chris; the others are
  bot-quality fixes within the existing design.

## Outcome
