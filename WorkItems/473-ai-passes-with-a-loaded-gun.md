# 473 — Strategist passes a unit that could have shot (Hold's Pass twin)

**Status**: done
**Related**: #191 (the search and its action space), #200 (shoot gate and stage must agree)

## Goal

A Strategist unit whose best plan is to stand and shoot actually shoots. The search never prescribes Pass
to a unit that has a target, and a stand-still plan takes one of a unit's search edges, not two.

## Evidence (Chris's 2026-11-10 game, v0.4.1-dev)

Replay `replay-20261111-031443-3k-High-Elf-Fleets-vs-Eternal-Dynasty.fdgreplay`, step #107 (R1 A11): the
Eternal Dynasty Warriors in the top right corner, 11 models at (60.9,44.9), chose Pass and did nothing with
their first activation. Chris: "stayed in the top right corner for several rounds and basically skipped
their first activation".

Reproduced from `--replay ... --at 106 --make-save`, resumed headless with `--ai-profile strategist
--log-decisions`. The search's root table for that decision:

| Edge | Visits | Value |
|---|---|---|
| Warriors: Shoot / intent=Hold | 21 | 0.482 |
| Warriors: Pass / intent=Hold | 27 | 0.496 |

- The live Choose Action gate offered Shoot (one Long Rifle model had range and a line to the 2-model
  Retributors remnant 24in away). The search prescribed the Pass twin because it had 6 more visits.
- `TacticianActionSpace` built a Hold as two edges, Shoot and a Pass twin with the same score and prior,
  "in case the stage does not offer Shoot". Both were always open, so which one won was noise.
- At about 36 iterations per worker the tree opened two edges per unit. Hold ranked first for this unit, so
  both slots went to standing still and no move was simulated for it at all.
- The unit was picked over the other two candidates on a three-way tie of 48 visits each, by a mean-value
  difference of about 0.01.

## Notes

- 2026-11-10: fixed in the engine. Engine suite 4655/0, full build, headless smoke green.
  - `TacticianPlanner.ActiveHasFireableTarget()` (new): does any living model have a ranged weapon with range
    and a sight line to any enemy from where the unit stands. It runs `ShotEligibility.CanHitAny`, the shoot
    stage's own per-model test, over the stage's own blocker set (terrain + every other unit's bases).
  - `TacticianActionSpace`: a Hold is one edge. Shoot when that check says yes, Pass when it says no. The
    twin is gone.
  - Tests: `TacticianActionSpaceTests.HoldIsOneEdge_Shoot_WhenATargetIsInRange` /
    `HoldIsOneEdge_Pass_WhenNothingIsInRange`; the edge-count bound in the candidate-count test drops its
    "+1 for the twin".
  - Replayed from the cut save: the same Warriors now take `Shoot / intent=Hold` and fire at the
    Retributors. The decision is time-budgeted, so the order the three units activate in varies by run.
  - `fdglab probes`: 3/5 before and after. `charge-vs-shoot-melee-favored` and
    `charge-vs-shoot-shoot-favored` fail on the unmodified engine too (both answer Move); not touched here.

## Decisions

- **My first diagnosis was wrong.** I read `canShoot=False` lines from the search's simulated activations
  as the live gate's answer and concluded the planner had credited a volley the engine refused. The live
  gate said `canShoot=True`. A per-model check added to `Score` on that theory changed nothing on this
  position and was removed.
- **Not gated on the stage's full pipeline.** `ChooseRangedAttackStage.HasAnyFireableTarget` needs an
  `IGameContext`, which the planner does not have (the gap `SpellValuation` records). The planner's check is
  the same per-model primitive without the target-restriction rules (resolve-first, closest target, Quick
  Shot marks). Those only ever remove targets, so the one possible disagreement is a Shoot edge the stage
  refuses; it closes at play and the unit's other edges stand.
- **Deferred, not fixed: the stand-still volley is overvalued.** `Score` prices a Hold's volley as the whole
  unit firing at centroid distance with one centroid sight line. Here one or two of seven rifles had a
  line, and the volley was still credited 0.316 against 0.15 for the best move toward an objective. So the
  unit now shoots instead of passing, but it still stays in the corner. Scaling the credit by the share of
  weapons that can fire changes AI behaviour broadly and belongs with the objective-pull tuning Chris raised
  the same day (objective-approach weight 0.40, round-1 urgency 0.66); it needs a bench run, not a hand edit.
- **Not investigated**: the other four AI Passes in that game (one per round, two in round 4).

## Outcome

The search no longer carries a Pass twin for a stand-and-shoot plan, so a unit with a target cannot be
prescribed Pass in its place, and standing still costs one search edge. Deferred: the overvalued partial
volley and the weak early-round pull toward objectives (no item filed yet; see Decisions).
