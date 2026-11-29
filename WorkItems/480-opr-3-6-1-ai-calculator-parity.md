# 480 — OPR 3.6.1 AI, Combat Calculator and GUI parity for "closest valid target" and "haven't moved"; bench

**Status**: awaiting GUI hand-verify (landed 2026-11-28; review corrections 2026-11-29; checklist at the bottom). Owner
review asked on D2, D4, D9, D12, D19, D20 and the "Design fork" (marked **(flag)**).
**Related**: #476 (umbrella), plan `docs/opr-3.6.1-upgrade-plan.md` (section 3 "#480"), #478 (closest valid target - its "Owed to
#480" list, and its review corrections, landed first in this session), #479 (haven't moved - its D19 / D21-D23 and "Notes for
#480"), #442 (3.6.0 AI / Calculator parity, its bench recipe D10/D11), #459 (assumed-token overlay, the Calculator "Defender
moved" tick, D4), #474 (shot memo / `DistanceThresholdProbe` contract, benching rules), #481 (re-bake - the shipped books get the
3.6.1 readers there).
Engine and superproject commits `480:` (and, first, the `478:` corrections pair - see the #478 file).
**Branch**: `feature/opr-3.6.1` in both repos.

## Goal

Every place that predicts or explains combat agrees with the engine about the two 3.6.1 conditions - "the closest valid target"
(#478) and "hasn't activated and moved this round" (#479) - and the AI plays sensibly under them. Predictions come from the
same rule data through the evaluator (the estimators take the FACT as an input and let the rules decide what it does), never a
per-rule-name mirror. Done = the Tactician planner and every other estimator computes the closest-target fact per candidate
and prices what a move forfeits; the memos stay exact; the Combat Calculator offers a closest-target input when an attacker
rule reads it; the defender chooser, the charge preview and the shoot overlay show the engine's mark; benched before and after.

## What was wired (per seam)

- **One definition, shared.** `Ai/Tactician/ClosestTargetEstimate` (new) answers "would this be the closest valid target?" for
  boards that have not happened (an endpoint, a spot, a unit about to act) with the chooser's own pieces: the measure and tie
  tolerance of `ClosestValidTarget`, `ShotEligibility.CanHitAny` per model (range after range rules, a sight line against the
  shoot stage's blockers), and for a charge `ClosestValidTarget.IsClosestChargeTargetAmong` - the engine's charge core, factored
  out of `IsClosestChargeTarget` so the engine and the AI run the same loop with their own distances. Approximations, named:
  one flag per volley (D2); the chooser's action gates are not modelled (split fire, spent Limited, resolve-first, Quick Shot,
  Instinctive - they only remove targets); the incoming direction uses centroid edge gaps (D4). Measured against the engine
  (`ClosestTargetEstimateParityTests`, 200 seeded random boards each; corrected 2026-11-29 - the first claim covered less
  than it read): SHOOTING through the estimate with its default blockers (`blockersFor: null`, the stage's own list
  rebuilt) - 0 of 757 targets disagree where the shooter stands, 0 of 766 with the formation shifted; SHOOTING through the
  planner's own path (`OurShotIsClosest`: `FireBlockersAgainst`, the range memo, quarter-inch buckets) - 0 of 762 / 0 of
  753 (added 2026-11-29); the CHARGE half (estimate and planner against `ClosestValidTarget.IsClosestChargeTarget` on a
  real activation snapshot, chargers of 2-5 models, half with a joined Fast hero) - 0 of 814 for both (added 2026-11-29;
  the first, unit-level reach test disagreed on 2 of them). Not covered: the chooser's action gates (named above), boards
  with Aircraft, transports or terrain-dependent charge budgets.
- **Tactician planner, our shots.** `Score`'s offense volley passes `IsClosestTarget` from `OurShotIsClosest` (per endpoint, the
  formation carried rigidly as `FireShare` does, quarter-inch buckets, the shoot stage's blockers `FireBlockersAgainst`, ranges
  memoised per profile x enemy). Computed only for a unit with a reader rule (`ClosestTargetEstimate.Reads`), so a non-reader
  scores exactly as before (D3). Next-round forecasts (firing position, projected threat) keep the default (D7).
- **Tactician planner, incoming.** The enemy's shot at our endpoint and its charge into it pass "we are its closest valid target"
  (`WeAreItsClosest` -> `IsNearestOfItsSide`, an enemy with a reader only). The incoming charge (`MeleeEnemyVs`) also carries our
  moved assumption (below).
- **Tactician planner, our charge.** `MeleeSelfVs` passes `OurChargeIsClosest`: the engine's charge core on the planner's
  activation-start origins (`_chargeOrigins`, kept across an activation-start free move as the engine's snapshot is) and -
  corrected 2026-11-29 (D5) - the engine's own per-model reach test (`ClosestValidTarget.CouldReachToCharge`) on each own
  model's activation-start distance (`_chargeModelOrigins`, kept the same way) against that model's own budget before the
  move. (First built as the unit's minimum distance against the LARGEST per-model budget, which over-counted reach: a 12"
  trooper 17" from a rival plus a joined 16" hero 20" from it read as "could charge it"; the engine says no.) The strike-backs
  are priced at our unit as MOVED (`EstimateMelee(..., chargerMoved)`, D21): the charge move stamps `MovedThisRound` before
  them. The approach term prices next round's charge without this activation's closest verdict (D20).
- **Tactician planner, haven't moved (#479 D21-D23 owed).** A moving candidate (`candidateMoves`) is priced as moved everywhere
  the forfeit shows: the enemy's charge reach (`EnemyFacts.ThreatReachIfWeMove`, `MeleeReachOf(..., assumed)` - our Melee
  Shrouding / Darkborn -2" are off; also the approach term's staging line), its swings at us (`CombatMath.EstimateMelee(...,
  defenderMoved)` - new parameter, the #459 overlay on the charger's swings: Guarded / Sturdy / Changebound / Knightborn ...;
  and since 2026-11-29 our strike-backs at that enemy price IT as moved - `chargerMoved`, D21),
  our Morale Test after losing that melee (`OwnChargedMoralePass(origin, moved)` -> `MoralePassChance(..., assumed)`, Hive Bond /
  Hold the Line / Valiant) and after our own charge (`MeleeResultValue`, moved unless launched from contact - #479 D14). The
  incoming SHOT was already priced as moved since #459/#479. A Hold reads the live token (#459 D3).
- **Free moves count as moving.** The activation-start aim (`AimActivationStartMove`) scores its candidates with `Score`, so a
  move plan now carries the full forfeit and a Hold plan stays put. The post-attack aim (`AimPostAttackMove`, Harassing / Hit & Run)
  and - new - the end-of-activation free move (Dash, once the activation is decided; tested only since 2026-11-29) are aimed by
  the planner when the #474
  switch is on, AND with the switch at its shipped 0 for a unit whose free move would forfeit something
  (`FreeMoveWouldForfeit`: unmoved and holding a `MovedThisRound` reader, the #308/#479 walk) - D9, D10. It then stays unless an
  endpoint beats standing still by the minimum gain.
- **Other estimators.** `TacticianActivationResolver` (urgency: our volley and the Hold volley at our closest targets from where
  we stand; their volley when we are their closest - one enemy set per batch), `TacticianAbilityEffectResolver` (the Versatile
  Warrior / Watchborn / Vinci Tech pick, priced with the closest fact for a shot and a charge - its value depends on it),
  `TacticianPlaceObjectsResolver` (an Ambush arrival behind its victim: the victim is the closest when no other enemy is nearer
  the spot; the arriver is an enemy's closest unless a unit of ours on the table is clearly nearer), `DeploymentMatchup` (the
  faced enemy priced as the closest, D6), and the melee defender pick (`TacticianMeleeDefenderResolver` reads the request's mark
  - exact; it prefers the pick that earns the bonus all else equal). `TacticalAnalysis.ExpectedShootingAt` has no production
  caller (tests only) and keeps the default.
- **Strategist.** Searches over real engine games and plays the Tactician policy below the activation, so it inherits every
  change above (smoke: 2 games at `iters:8`, 0 faults). Its leaf (`PositionEncoder`, `StrategistLeafV1`) reads
  `ActivatedThisRound` (meaning unchanged) and target-independent raw reaches; no input derives from `MovedThisRound` or the
  closest-target fact, so no input changed meaning - but the net cannot see either condition. Retrain question recorded for the
  owner (D19); not retrained.
- **Solo-rules and Gunline.** Unchanged (plan D1: the solo bot is the permanent baseline and is never modified). The solo bot picks
  targets by shooters-not-in-cover and defenders by fewest models (blind to the closest-target bonus - a weaker choice, not a
  wrong move) and takes free moves toward the nearest enemy (forfeiting bonuses - same). Gunline holds its line, which keeps
  every "haven't moved" bonus by construction. Nothing outright wrong found.
- **Combat Calculator.** `CombatSituation.TargetIsClosestValidTarget` (default TRUE, D12) rides `CombatMetadata.isClosestValidTarget`
  into the real stages (a shot, or a charging swing - the metadata reports it only while shooting or charging);
  `CombatReport.ClosestTargetReaders` names the attacker's readers (`ConditionReadership`, what applies now - the calculator
  makes no Versatile pick, D13; and, since 2026-11-29, for the pane's attack kind - a shooting-only Brutal Gunner is not
  offered in the melee pane); the screen's "Target is the closest valid target" tick is offered only then (or while unticked),
  in the shooting pane and in the melee pane while charging, tooltip naming the readers. The "Defender moved this round" tick
  already covers every #479 rule (they read the same token; grant-held readers since #479) - pinned for Guarded; no attacker-side
  tick is needed (D14).
- **Defender chooser.** `ChooseMeleeDefenderRequest.ClosestValidTargets` / `ClosestTargetReaders` (new, optional): the options a
  charge at would be at the closest valid target - `ICombatActionContext.WouldChargeAtClosestValidTarget`, the engine's own
  judgement, the value the swing then carries. CLI: ", closest valid target (Brutal)" (new `Cli/Resolvers/ChooseMeleeDefenderResolver`);
  GUI: ", closest" on the option and a line on the one-defender confirm card (`MeleeDefenderText`, a relabelled copy of the
  request, so the reply and TaskID are the original's).
- **Charge preview.** `DefineMovementPathRequest.ClosestChargeTargets` / `ClosestTargetReaders` (new, optional, main move only):
  decided by `MovementStage` before the move from the activation context; the movement overlay's per-enemy line reads
  "N can charge - closest".
- **Shoot overlay.** The table hover label over a target adds " - closest valid target" on the engine-marked row
  (`GuiChooseRangedAttackResolver.CanvasHoverLabel`).
- **Shooting forecast.** `ShootingForecast` runs after the gating and the marks (#478 D18) and evaluates the real conditions, so
  it prices both: the closest-target arms on the row's mark (pinned by #478's Versatile cases) and the target's live moved state
  (new pins: an unmoved Guarded + Changebound target forecasts save 3 / hit 5, the same target after it moved save 4 / hit 4).
  It shows thresholds, not expected hits, so Brutal's extra hit on a 6 has no number there (unchanged).

## Memo / cache audit

Every planner memo against the inputs the two conditions now read.

| Memo (key) | Reads | Verdict |
|---|---|---|
| `_shotEstimates` (`ShotKey`: enemy, direction, AttackerMoved, DefenderInCover, IsMelee, IsCharging, SightFactor, ChargeOriginInches, DefenderMoved, IsClosestTarget; distance interval) | the closest fact (now non-constant), the moved assumption | key already complete; no new distance comparison (the fact is a bool), so the `DistanceThresholdProbe` contract holds. Pinned: two endpoints differing only in the fact (same interval) on a shared vs fresh planner; the negative control (the flag dropped from the key) throws `MEMO MISMATCH`. Verify run: 128 Tactician-mirror games on the scratch pool with `FDG_VERIFY_SHOT_MEMO=1`, 0 mismatches, 0 faults. |
| `_meleeEnemyVsSelf` (was enemy only; origin interval) | now whether we are its closest target, our moved assumption, and (2026-11-29) the enemy's own moved state on our strike-backs | FIXED: keyed `(enemy, closest, defenderMoved, chargerMoved)` - `chargerMoved` is a step function of the origin at `MovedThisRoundStamp.MinDistanceInches` that `DistanceThresholdProbe` does not report, so it is keyed, not intervalled; the verify hook recomputes with all three. |
| `_meleeSelfVsEnemy` (enemy) | our charge's closest fact; (2026-11-29) our moved state on the strike-backs | OK: both are functions of the enemy within the activation (activation-start origins and per-model origins, the pre-move budgets, the enemy's live debuffs; `chargerMoved` from `ChargeOriginTo`). |
| `_meleeApproachEstimate` (enemy) - new 2026-11-29 | next round's charge (no closest verdict, charger moved) | per activation, a function of the enemy; reset in `BeginActivation`. |
| `_meleeResult` (was enemy; now `(enemy, approach)`, 2026-11-29) | our morale after our charge, moved by `ChargeOriginTo(enemy)`; the approach forecast's morale as moved | FIXED: the approach forecast and this activation's charge differ, so the key splits them. |
| `_ownChargedPass` (was one interval list) | our moved assumption | FIXED: one list per assumption (live / moved / unmoved). |
| `_shotMoralePass` (enemy, interval) | the ENEMY's morale (its own tokens) | OK: our candidate does not change it. |
| `_enemyFacts` (enemy) | `ThreatReach` read our live tokens | FIXED: `ThreatReachIfWeMove` beside it (the moved overlay on us); `ThreatReachFor(candidateMoves)`. |
| `MeleeReachOf` / `BudgetsOf` (`_moveBudgets`, unit) | the target's charge debuffs | `MeleeReachOf` is not memoised; it gained the overlay parameter. `BudgetsOf` is the charger's own budget - OK. |
| `_enemyMaxRange` ((enemy, defenderMoved)) | our range debuffs | OK since #479. |
| `_ourMaxRange` (enemy) | the enemy's range debuffs (its own token) | OK. |
| `_chargeOrigins` (enemy) | activation-start distances | OK; now also the closest-charge snapshot; survives the activation-start free move (as the engine's). |
| `_chargeModelOrigins` (enemy) - new 2026-11-29 | activation-start distance per own model | the per-model twin of `_chargeOrigins` (null while embarked), survives the activation-start free move the same way. |
| `_meleeApproach` (enemy) | `MeleeApproachEstimate` (was `MeleeSelfVs`, 2026-11-29) + our reach vs the enemy | OK. |
| `_enemyAltTarget` (enemy) | enemy vs our OTHER units | OK (not candidate-dependent); its estimates keep the defaults - approximate, named under Deferred. |
| `_closestFromEndpoint` ((dx, dz) in quarter inches, moved) - new | positions, ranges, sight | per activation; a bucket shares one answer (sub-quarter-inch tie flips can differ - the estimate is what the memo keys on, so the memo stays consistent with it). |
| `_chargeClosest`, `_enemyReadsClosest`, `_activeReadsClosest`, `_profileRange` - new | per activation | reset in `BeginActivation` (so also after the activation-start move and the post-attack frame). |
| `_modelReach`, `_fireShare`, `_fireBlockers`, routes, projections, `_meleeThreatTotal` | geometry / origin-free estimates | unchanged. |
| `TacticianActivationResolver._enemyClosest` - new | each enemy's closest set | per scoring batch (the board is the same for every unit scored). |

## Bench

Method (#442 D10 / #474 rules): FdgLab `bench`, Release builds into a scratch folder - the BASE built from the tree after the #478
corrections (superproject `e553d52`, engine `fffbf5f1`) before any #480 change, the NEW one after; Tactician (profile A) vs the
solo-rules bot (profile B), every ordered pair of the pool incl. mirrors (so each matchup is played from both sides by
construction), same seeds both builds, realistic dice, DOP 12. No search budget is involved (the Tactician does not search),
so the clock rule cannot bite. There is no cheap way to pit two Tactician BUILDS against each other in one process (a profile is
code in the binary; #474 froze a copy of the Strategist for its gate), so each build is measured against the same baseline AI on
the same seeds, and compared game by game (paired).

**(a) Regression, the FdgLab 2k pool** (`FdgLab/armies`, 8 shipped-book armies, 64 ordered matchups x 100 games = 50 seeds x 2
sides, seeds 9000+): base 5555-270-575 = **91.29%** (SE 0.30), new 5555-270-575 = **91.29%**; outcome hash `F6EDD5E631AE8708`
for BOTH builds - every one of the 6400 games identical. Expected: the shipped books embed 3.6.0 copies (no closest-target
reader), and the live "haven't moved" readers (catalog Shrouding, Artillery) do not combine with a free move or a melee
exposure in this pool; the reader gate (D3) keeps every other unit's score bit-identical. 0 faults, 0 timeouts; decision mean
1.25 -> 1.27 ms.

**(b) 3.6.1, armies from the scratch import** (`scratchpad/480/armies/`: `--book-to-army` of the 3.6.1 scratch books - Orc Marauders
(Ferocious), Havoc Brothers (Havocbound + Enhanced Havocbound Aura), DAO Union (Targeting Visor, Melee Shrouding), Watch Brothers
(Watchborn), Daemons of Change (Changebound), Alien Hives (Hive Bond), AoF Dwarves (Sturdy), AoF Kingdom of Angels (Angelic Blessing,
Versatile Warrior); the books' first four units, small games), 64 ordered matchups, two runs on disjoint seeds:

| run | games | base | new | paired new - base | outcomes changed |
|---|---|---|---|---|---|
| seeds 9000+, 100 / matchup | 6400 | 4856-868-676 = 81.16% | 4855-860-685 = 81.21% | +0.05 pts (SE 0.23) | 473 (7.4%) |
| seeds 20000+, 200 / matchup | 12800 | 9908-1514-1378 = 82.79% | 9882-1524-1394 = 82.65% | -0.14 pts (SE 0.15) | 844 (6.6%) |
| **combined** | **19200** | 82.24% | 82.17% | **-0.08 pts (SE 0.13)** | 1317 (6.9%) |

Outcome hashes `D33288392E2B37CD` -> `78670626DE6FC4B2` and `C530D720C77A4805` -> `3E18CB797B58BE37` (different by design). 0
faults, 0 timeouts in every run; decision mean 0.55 -> 0.59 ms (first run), 0.56 -> 0.58 ms (second). Per army as the Tactician
(first run): Orc Marauders 70.3 -> 70.8, Havoc Brothers 75.9 -> 76.3, Daemons of Change 76.9 -> 77.2, Dwarves 73.8 -> 74.1,
Kingdom of Angels 74.1 -> 73.7, Watch Brothers 84.2 -> 83.2, DAO Union 98.1 -> 98.2, Alien Hives 96.1 -> 96.1 - all inside the
per-army noise (about +/-1.5 points at 800 games).

**Verdict.** No regression on the shipped pool (identical games) and no measurable change on 3.6.1 armies against the solo
baseline (the instrument saturates at 80%+ and the changes are pricing refinements; the behaviour moved in ~7% of games). Not
a strength claim either way. Memo exactness: 128 Tactician-mirror games on the scratch pool with `FDG_VERIFY_SHOT_MEMO=1`, 0
mismatches, 0 faults. Strategist: 2 games at `iters:8`, `--dop 1`, 0 faults. Total bench wall time about 20 minutes.

## Bench, 2026-11-29 (after the review corrections)

Same recipe as above (FdgLab `bench --pool ... --profile-a tactician --profile-b solorules --dop 12`, realistic dice, every
ordered pair incl. mirrors, no search budget - the Tactician does not search, so no clock is involved), Release builds in
`scratchpad/480fix/`: BASE = a `git archive` export of the current heads (superproject `fb2d16d`, engine `eaf1cfc6` - after
#481 / #482), NEW = this change. The shipped books and the FdgLab pool were re-baked / re-forged to 3.6.1 since the first
bench, so (a) is NOT comparable to its 91.29%; (b) uses the same scratch armies and reproduces the first bench's NEW hashes
for the base (`78670626DE6FC4B2`, `3E18CB797B58BE37`), so it is directly comparable.

| run | games | base | new | paired new - base | outcomes changed |
|---|---|---|---|---|---|
| (a) FdgLab 2k pool (3.6.1), seeds 9000+, 100 / matchup | 6400 | 5519-270-611 = 91.01% (SE 0.30) | 5537-260-603 = 91.23% (SE 0.30) | +0.22 pts (SE 0.12) | 137 (2.1%) |
| (b) 3.6.1 scratch armies, seeds 9000+, 100 / matchup | 6400 | 4855-860-685 = 81.21% | 4843-863-694 = 81.09% | -0.12 pts (SE 0.15) | 210 (3.3%) |
| (b) seeds 20000+, 200 / matchup | 12800 | 9882-1524-1394 = 82.65% | 9887-1518-1395 = 82.69% | +0.04 pts (SE 0.09) | 337 (2.6%) |
| **(b) combined** | **19200** | 82.17% (SE 0.25) | 82.16% (SE 0.25) | **-0.01 pts (SE 0.08)** | 547 (2.8%) |

Outcome hashes: (a) `88D11875F4822EC7` -> `24447EA4CF0ED542`; (b) `78670626DE6FC4B2` -> `0EFBB4B08993082C`, `3E18CB797B58BE37`
-> `23D4CFE607E45EDB`. 0 faults, 0 timeouts in every run; decision mean (a) 0.455 -> 0.460 ms, (b) 0.226 / 0.221 ms
unchanged. Memo exactness: 128 Tactician-mirror games on the scratch pool (seeds 480+) with `FDG_VERIFY_SHOT_MEMO=1`, 0
mismatches, 0 faults. **Verdict:** no regression. The shipped pool now carries the 3.6.1 readers, so the corrections move
~2% of its games, with a +0.22-point paired change (under 2 SE - not a strength claim); the scratch pool is flat.

## Notes

- 2026-11-29: **Review corrections** (an independent review of engine `a146ec65..2b2c61c5` / superproject `ab4422e..72e8d58`;
  engine `2b42f5e4` and the superproject `480:` commit that carries this note). Each finding checked in the code first; failing tests written
  for 1, 2, 3 (and 5) before the fix - each fails on the old code (negative controls run by putting the old line back).
  1. **Shooting-only rules named as charge readers** - REAL. #478 file, 2026-11-29 note and D27: readers are asked per attack
     kind (`ConditionReadership.ClosestTargetReaders(..., melee)`); a Gunner-only charger now gets no marks, no readers, no
     charge line, no preview mark, no Calculator tick in melee.
  2. **Strike-backs at a charger priced as if it had not moved** - REAL. `EstimateMelee(..., chargerMoved)` (D21), from
     `MeleeSelfVs`, `MeleeEnemyVs` (memo keyed), the approach and the Ambush arrival; the engine-parity pin
     (`TheStrikeBackEstimate_MatchesTheRealStages_ForAGuardedCharger`: 0.75 resolved = 0.75 planned; 0.5 before) and two
     planner pins (a Guarded charger's charge offense = its plain twin's; a Guarded ENEMY charger is struck back as moved).
  3. **The approach term inherited this activation's closest verdict** - REAL (an out-of-reach Brutal approach was priced
     with the extra hits toward every enemy). `MeleeApproachEstimate` (D20, D7 corrected): pinned for an enemy 18" and one
     28" away (Brutal = plain twin; before, 0.081 vs 0.061 and 0.031 vs 0.023).
  4. **Doc vs code** (`includeUnpickedOptions`) - REAL, documentation only: comment, #478 D25 and the test message corrected
     (#478 D28 - kept rather than deleted).
  5. **D5 overstated parity** - REAL. The estimate now runs the engine's own per-model reach test
     (`ClosestValidTarget.CouldReachToCharge`, factored out of `CouldHaveCharged`) on per-model distances (the planner's
     `_chargeModelOrigins` snapshot; the other estimators measure now) and per-model budgets
     (`ClosestTargetEstimate.ChargeBudgetOf`, the engine's `ChargeBudget` shape); `MaxChargeBudget` removed (no other caller).
     D5 and "What was wired" corrected; the parity test now covers the charge half (0 of 814 for estimate and planner; the old
     test disagreed on 2 of 814 plus the review's exact case, pinned as `TheChargeEstimate_AsksEachModelOnItsOwnBudget`).
  6. **GUI confirm-card overlap** - REAL by reading (cannot see the GUI): the Charge! button sat at a fixed
     `noteY + lineH * 4.6`, so a note wrapping past ~3 lines ran under it. Now `max(noteY + 2.4 lines,
     ImGui.GetCursorPosY() + 0.8 line)` after the text. Not launched; on the hand-verify list.
  7. **`Annotated` dropped the display name** - REAL, and wider: the request's JSON constructor itself dropped it, so every
     wire / replay copy read "Select UnitData". Both fixed (D22); pinned in the round-trip test and the app wiring test.
  - **Test gaps closed.** Relabelled as PINS / controls (they pass without the #480 code, by design): `TheForecast_Prices
    TheTargetsMovedState` (#479's forecast already read the live token), `TheDefenderMovedTick_CoversThe361HaventMovedFamily`
    (the tick exists since #459), the "a farther target" / unticked-charge / "swing" / plain-attacker asserts of
    `TheClosestTargetInput_ReachesTheRealStages...`, and the negative TestCases (`TheMoveRequest_MarksNothing_WithoutAReader`,
    `TheDefenderChooser_SaysNothing_ForAChargerWithoutAReader`, `TacticianDefenderPick_NoReader_TheOptionsTie`) - comments in
    the tests say so; the earlier "Tests" note below listed them as #480 evidence. New: D10's end-of-activation free move
    (decided without an attack: claimed and declined for a Guarded unit, no claim before the plan, the fallback's for a plain
    unit); the parity test's planner path (`OurShotIsClosest` with `FireBlockersAgainst`) and charge half; the defender
    chooser after a REAL `MovementStage` charge move with a one-shot Fast grant (the recorded budget decides the marks: a
    rival 16" away beats both contacted units, at 20" it does not); app `ClosestTargetResolverWiringTests` (the CLI registry
    from `ResolverRegistryFactory.Build` prints the mark and replies with the original binding; the GUI registry from
    `BuildGui` holds the relabelled request - its canvas hover label reads "Click to select Near, closest";
    `GuiChooseMeleeDefenderResolver` keeps TaskID and display name; `DefineMovementPathRequest` round-trips its two fields and
    old JSON loads).
  - **Counts.** Engine 4953 -> 4974 passed (1 skipped); app 4277 -> 4283. `--validate-rules` OK 401; shipped
    `--rule-coverage` Total 30900 / Dead 0; headless smoke exit 0 (`Game result:`, `Replay saved to:`), its replay
    `--verify` PASS; traced DAO Union vs Orc Marauders seeds 1-6 exit 0, replays PASS (#478 note).
  - **Bench** - see "Bench, 2026-11-29" above: no regression ((a) +0.22 pts SE 0.12, (b) -0.01 pts SE 0.08), 0 faults /
    timeouts, memo verify 0 mismatches.
- 2026-11-28: **Landed** (engine and superproject `480:` commits; the `478:` corrections pair came first).
  - **Tests.** Engine: `Ai361PlannerSeamTests` (new, 9: our volley at a lone enemy priced with Brutal and at a best-but-not-closest
    target as for a plain twin; our charge at the closest vs a farther enemy; Guarded / Hive Bond retaliation kept on a Hold and
    forfeit on a move; Melee Shrouding reach forfeit on a sideways step; the free move that forfeits more than it gains declined
    while a plain unit takes it; the stale-memo pin), `ClosestTargetEstimateParityTests` (new, the 200-board measurement),
    `ClosestTarget361CorrectionTests` +9 for #480 (the defender chooser's marks through the real stage, with and without a
    reader; the Tactician defender pick preferring the marked option and tying without a reader; the request round trip with and
    without the new fields - old JSON loads; the main move request's charge-preview mark through the real `MovementStage`, with
    and without a reader; the forecast's moved-state pins), `CombatCalculatorTests` +2 (the closest input through the real
    stages for a shot, a charge and a non-charging swing, and the readers; the Defender-moved tick on a 3.6.1 Guarded target);
    `ClosestTarget361AiSeamTests`' reflection-only memo test replaced by the stale-memo pin. App: `CombatCalculatorScreenTests`
    +1 (offered / not offered; ASCII), `MeleeDefenderTextTests` (new, 2: CLI / GUI marks, confirm note, the charge-preview line),
    `GuiChooseRangedAttackResolverTests` (+4 asserts: the canvas hover label).
  - **Negative controls run by hand** (each reverted): `OurShotIsClosest` forced false, `ThreatReachFor` ignoring the move,
    `MeleeEnemyVs` without the moved assumption, `FreeMoveWouldForfeit` false, `MeleeSelfVs` without the closest fact - each fails
    its pin (6 of 9 seam tests failed together); the shot-memo key without `IsClosestTarget` throws `MEMO MISMATCH`; the defender
    resolver ignoring the mark fails the pick-preference test.
  - **Verify.** See "Final test counts" and the final report; `--validate-rules` (both supplements) OK 401; shipped
    `--rule-coverage` Dead 0; headless smoke exit 0 with `Game result:` and `Replay saved to:`, its replay `--verify` PASS.
  - **Traced games** (scratch 3.6.1 books via `--book-to-army`, `scratchpad/480/armies/`; CLI EOF defaults vs the Tactician,
    `--headless --trace-rules --verbose --seed 480`, 4 games, exit 0 each, the AI won all four; their replays `--verify` PASS and
    carry the new request fields - 16 move requests with `ClosestChargeTargets`, 1 defender request with `ClosestValidTargets`).
    Daemons of Change vs Orc Marauders (AI): "Burst Carbine at Ascended Harbinger of Change: the closest valid target (read by Ferocious)."
    and "trace: Ultra Veteran Leader's Ferocious at Shooting_OnHitRollComplete/Actor: fired -> InsertExtraHits" / "Ultra Veteran
    Leader's Ferocious added 1 extra hit." - all 7 AI shots at readers' targets went at the closest valid target. Tactician mirror
    games (FdgLab `smoke`, `--log-decisions --dump-logs`, seed 480): Dwarves vs Orc Marauders - the Dwarves' decision log ranks
    "Pass Hold" for unit after unit while the Orcs close ("[ai 0] 1.0428 Pass Hold Reachable end=(40.4,23.9)" ...), and when shot
    "Dwarf Champion's Sturdy added +1 to Save rolls." (the unmoved bonus kept); the Orcs' charges "Veteran Leader charges the
    closest valid target, Steam-Suit Champion (read by Ferocious)." and one deliberate farther shot "Burst Carbine at Berserker
    Lord: not the closest valid target - Steam-Suit Champion is nearer (read by Ferocious)." (the planner weighs the bonus, it does
    not force it). No scratch-army unit combines a free-move rule with a "haven't moved" reader, so no game showed a DECLINED free
    move; that behaviour is evidenced by the seam test (Guarded, switch off: claimed and declined at 0.017 gain vs 0.025 forfeit;
    a plain unit with the switch on takes it), not by a game.
- 2026-11-28: Baselines before #480 (after the #478 corrections): engine 4915 passed / 1 skipped; app 4247.

## Decisions

Reviewed by exception; the ones I am least sure of are **(flag)**.

- **D1 One definition of the fact, shared.** The estimators re-use the chooser's measure, tie tolerance and per-model sight/range
  test, and the engine's charge loop itself (`IsClosestChargeTargetAmong`, factored out of the engine's judgement). A second,
  drifting definition was the brief's warning; the remaining approximations are named and measured (0% on gate-free boards).
- **D2 (flag) One flag per volley.** `AttackContext` carries one `IsClosestTarget` for a whole unit's volley at one target; the
  engine decides it per weapon. The estimate says "closest" only when EVERY weapon able to fire at the target judges it closest -
  conservative (a mixed-range unit's bonus is never over-assumed; one weapon's bonus may be missed). Alternative: a per-weapon
  flag through `EstimateShooting` (a `Func<Weapon,bool>` on the context) - more plumbing in the hottest path.
- **D3 Readers gate the work.** The fact is computed only for an attacker whose rules read it (`ConditionReadership`, what applies
  now); otherwise it stays false, so non-reader units score exactly as before and the shot memo does not split entries on an
  input nothing reads. On the shipped books (3.6.0 copies until #481) no unit reads it.
- **D4 (flag) "Would that enemy pick us?" is a pessimistic forecast.** For incoming fire and charges at a candidate endpoint, we
  are the enemy's closest valid target unless another unit of ours on the table is CLEARLY nearer it (centroid edge gaps, 0.5"
  margin, within its reach). The enemy's own action gates and sight are not modelled. Doubt goes to "we are the closest" (the
  bonus is priced against us) - the cautious side for the unit being priced. Alternative: run the full estimate for the enemy
  (expensive per candidate) or keep the old optimistic default.
- **D5 Our charge's fact = the engine's, from the activation-start snapshot.** `_chargeOrigins` and, per own model,
  `_chargeModelOrigins` (both kept across the activation-start free move, as the engine's snapshot is) and each model's own
  charge budget before the move, through the engine's own charge core AND its per-model reach test
  (`ClosestValidTarget.CouldReachToCharge`, shared since 2026-11-29). So the #478 ruling consequence (i) applies to the AI too
  (it judges from where the activation began). (Corrected 2026-11-29: this first said "the engine's", but the reach test was
  the unit's minimum distance against the largest per-model budget - not the engine's, which asks each model on its own
  budget; the parity test now covers the charge half.)
- **D6 Deployment matchups assume the faced enemy is the closest.** `DeploymentMatchup` ranks "deploy opposite that enemy", so the
  enemy faced is priced as the closest valid target (no positions exist yet). Alternative: the conservative default (false), which
  would rank every reader unit below what it does against the enemy it faces.
- **D7 Next-round forecasts keep the defaults.** The firing-position term and the projected (two moves out) threat price no
  closest-target bonus and read live tokens (#459 D3: the token clears at round end; the enemy will have moved). (Corrected
  2026-11-29: the melee APPROACH term was not under this - it priced next round's charge with this activation's closest
  verdict, which from out of reach judged every enemy "closest". Now it is, D20.)
- **D8 A moving candidate is priced as moved everywhere the forfeit shows** - incoming shots (already), the enemy's charge reach,
  its swings, our Morale (charged and after our own charge) - and a Hold as live. A charge from base contact is not a move (#479
  D14), so our post-charge morale stays live then.
- **D9 (flag) With the post-attack switch off, a free move that would forfeit something is still the planner's.** #474 shipped
  `PostAttackMove = 0` (no measured gain), which hands Harassing / Hit & Run / Dash to the solo fallback - which moves toward the
  nearest enemy and so forfeits every "haven't moved" bonus (Artillery and Entrenched too, live now). The planner now claims the
  move exactly when `FreeMoveWouldForfeit` (unmoved and holding a `MovedThisRound` reader) and stays unless an endpoint beats
  standing still; every other free move still goes to the fallback, so armies without readers play as before. Alternative: turn
  the switch on for everyone (a weight change the #474 bench did not support) or leave the fallback as is.
- **D10 The end-of-activation free move is aimed too** (Dash and friends, once the activation is decided - a plan exists - and no
  attack was chosen; untested until 2026-11-29, now `TheEndOfActivationFreeMove_ADecidedActivationWithoutAnAttack_IsAimed`). Before, only a post-ATTACK move could be the planner's; a decided activation that did not attack fell to
  the fallback. Inert for non-readers while the switch is off (D9).
- **D11 Our own Morale terms are wired but inert at the shipped weights.** `ChargedResult` and `MeleeResult` are 0 (#474 3a/3b,
  shipped off), so Hive Bond-style +1 changes no shipped score; the seam is pinned with the weight switched on in the test.
- **D12 (flag) The Calculator's "Target is the closest valid target" defaults to TICKED.** The target a player shoots or charges is
  most often the nearest one (a charge almost always), so an untouched calculator shows the bonus the rule is bought for, and
  Enhanced + base prices the same either way. Alternative: unticked (the estimators' conservative default). Offered only when an
  attacker rule reads the fact, or while unticked (so it can be put back after a swap to a plain attacker).
- **D13 The Calculator asks what applies now.** It makes no activation pick, so a Versatile Warrior attacker whose pick is
  unmade is not offered the tick (nothing reads the fact until a pick is granted); `includeUnpickedOptions` exists for a future
  pick input (no production caller passes it - #478 D25 / D28 corrected to say so). Since 2026-11-29 also for the pane's attack
  kind (#478 D27).
- **D14 No attacker-side moved tick.** No rule reads the ATTACKER's `MovedThisRound`: attacker-side Hold rules (Indirect,
  Artillery's +1, Cumbersome, Slayer) read the move action, which is "Attacker advanced (untick = Hold)". The "Defender moved this
  round" tick covers the whole #479 family (same token; grant-held readers since #479).
- **D15 The defender chooser's mark is the engine's judgement per option**, computed by the same call the swing then caches
  (`WouldChargeAtClosestValidTarget` / `DecideChargeAtClosestValidTarget`), only for a charger with a reader; Instinctive's
  narrowing runs first, so the marks are on what may be picked.
- **D16 The charge-preview mark is decided before the move**, with the budget as it then stands (nothing spent: the same budget the
  move records for the swing's judgement - #478 0a), main move only, reader only.
- **D17 GUI kept to labels in existing affordances** (option suffix, confirm-card line, hover label, the overlay's "N can charge"
  line); anything more is the Design fork below.
- **D18 The solo-rules bot and Gunline are not changed** (plan D1); recorded what they do.
- **D19 (flag) Strategist leaf: retrain question for the owner.** The encoder has no input for either condition (it cannot tell an
  unmoved Changebound unit from a moved one, or a Brutal unit facing its nearest enemy from one that is not), and no existing
  input changed meaning. The search's real games see both. Not retrained (plan rule); worth asking after #481, when the readers
  are on every shipped army, whether a "moved this round" bit per unit row pays for a retrain.

- **D20 (flag) (2026-11-29, review finding 3) The approach term forecasts next round's charge with the defaults for the
  closest fact and as MOVED.** `MeleeApproachEstimate`: no closest-target bonus (D7 - this activation's verdict says nothing
  about next round's board), and the charger's strike-back exposure priced as moved (a charge launched from beyond reach is
  certainly a move, so this is not a forecast of an unknowable; D21). Same launch distance as before (`ChargeOriginTo`, the
  planner's existing approximation). The approach margin also gates `wantThatFight` (the cover habit's exemption), the
  projected-melee exemption and the disembark-to-charge test, so those now use the defaults too - consistent (they are
  habits about next round). Alternative: judge closeness from the projected position after the move (a second estimate per
  candidate; the projection is already a rough guess two moves out) - rejected for cost against D7.
- **D21 (2026-11-29, review finding 2) The strike-backs price the charger as moved.** `EstimateMelee(..., chargerMoved)` - the
  #459 overlay on the CHARGER in the return strikes. `CombatMath.ChargerMovedFrom(origin)`: true when the charge is a real
  move (origin over `MovedThisRoundStamp.MinDistanceInches`, the planner's existing test), null at 0 (base contact - not a
  move, #479 D14 - or an unknown origin: the live token). Passed by `MeleeSelfVs`, `MeleeEnemyVs` (keyed), the approach
  estimate (true) and the Ambush arrival's charge (`TacticianPlaceObjectsResolver`); not needed where only the charger's
  damage is read (transport evacuation, screen, alternative target, the ability pick, the enemy-charges-the-arriver term,
  deployment) or where the charge has already happened (the melee-defender pick reads the live, stamped token). Impact and
  Ravage-style auto-wounds at the charger take no overlay (unsaveable; a Knightborn-style ward on them is not modelled).
  Engine parity pinned: a Guarded charger's strike-back estimate made before the charge equals what the real
  `MovementStage` + `StrikeBackStage` resolve (0.75; the old default said 0.5).
- **D22 (2026-11-29) The defender request keeps its display name.** The JSON constructor dropped `displayName` (a
  round-tripped or relabelled copy read "Select UnitData"); it now takes it, defaulting to the request's own wording for
  older JSON, and `MeleeDefenderText.Annotated` forwards it.

## Design fork (owner)

Built: the modest labels (D17). Not built, options for the owner:

1. **Closest-target marker on the canvas** (shoot overlay and charge preview). (a) Labels only - as built: the hover label and the
   "N can charge - closest" line. (b) A small glyph or ring colour on the closest valid target's models while a reader unit
   aims / moves (`GuiChooseRangedAttackResolver`'s target rings, the movement overlay's enemy text block). (c) A Details-style
   explanation panel naming the nearer enemy that beat a farther target. Recommendation: (b) only if the labels prove hard to
   notice in hand-verify - one ring colour, no new panel.
2. **"Moving forfeits a bonus" on the acting unit.** The "Moved" chip (#479, `VisibleOnlyWhenRead`) appears only AFTER the unit
   moves; nothing warns before. (a) Nothing more (the chip + the forecast already show it after the fact). (b) A one-line note in
   the movement panel's summary, "Moving ends: Guarded (+1 Defense while unmoved)", from `TokenReadership` naming the readers -
   needs a request field like `AdvanceOnlyRule`. (c) A pre-move ghost chip on the unit. Recommendation: (b), as its own small item
   - it fits an existing affordance (the panel summary line) but needs a new request fact, which is more than a label.

## Deferred / not done (named)

- Per-weapon closest flags in one volley estimate (D2); the chooser's action gates in the estimate (split fire, Limited spent,
  resolve-first, Quick Shot marks, Instinctive); other enemy units' bases are not sight blockers in the incoming forecast (D4).
- `BestAlternativeTargetValue` / `ScreenLane` / `WantsDisembark` / `MeleeThreatTotal`'s estimates keep the defaults (they compare
  enemies against our OTHER units or are endpoint-free habits).
- The post-attack switch stays at 0 for units without a reader (D9); the free-move aim for readers is not separately benched.
- Strategist leaf retrain (D19); the richer GUI of the Design fork.
- No game evidenced a declined free move (no scratch army pairs a free move with a "haven't moved" reader); the seam test does.

## Notes for #481 / #482 / #484

- #481: once the books carry the 3.6.1 shapes, every reader army exercises all of this; re-run bench (b)'s recipe on the
  re-baked pool and on the #482 FdgLab pool (2k). The Calculator's tick (default ticked) then appears for every reader army.
- #482: the FdgLab pool armies are re-forged - the regression bench (a) must be re-run on them (its hash will change by design).
- #484 hand-verify: the checklist below; the network check for the two new request fields (client sees the marks).

## Final test counts

Engine 4897 (start) -> 4915 (#478 corrections) -> 4935 passed (1 skipped throughout); app 4244 -> 4247 -> 4250 passed.
2026-11-29 review corrections: engine 4953 (baseline after #481 / #482) -> 4974 passed (1 skipped); app 4277 -> 4283.

## GUI hand-verify (owner)

With 3.6.1 scratch-import armies (e.g. `scratchpad/480/armies/OrcMarauders.fdgarmy`, `HavocBrothers.fdgarmy`, `AoF-Dwarves.fdgarmy`;
shipped books get the readers with #481):

- [ ] Charge with an Orc Marauders unit (Ferocious) into two enemy units at once: the defender picker shows ", closest" on the one
  that was nearer when the activation began; picking it scores Ferocious' extra hits, the other does not; the log line comes before
  the Impact hits.
- [ ] A one-defender charge shows "Charging the closest valid target (Ferocious)." (or the "Not the closest ..." line) on the card.
- [ ] Movement overlay while moving a Ferocious unit: the enemy that a charge would be at the closest valid target reads
  "N can charge - closest"; a plain unit's overlay reads "N can charge".
- [ ] Shoot panel: hovering a target on the table reads "... - closest valid target" for the marked row; a Deadly-locked or
  out-of-range row's Details line no longer says "Not the closest valid target".
- [ ] Combat Calculator: an attacker with Ferocious (scratch army) offers "Target is the closest valid target", ticked; unticking
  drops the extra hits; in melee it shows only while "Attacker is charging"; a plain attacker shows nothing.
- [ ] Combat Calculator: a Dwarves (Sturdy) defender offers "Defender moved this round"; ticking it loses the +1 Defense.
- [ ] (Networked) the defender picker's ", closest" mark and the movement overlay's "- closest" show on the client too.
- [ ] (2026-11-29) One-defender confirm card with the LONG note ("Not the closest valid target - a nearer enemy could have
  been charged (...)", several readers, a narrow window / large UI scale): the note wraps above the Charge! button, which no
  longer overlaps it (the button now sits below the text's real height, `ImGui.GetCursorPosY()`, never higher than before).
- [ ] (2026-11-29) A charger whose only closest-target rule is shooting-only (DAO Union Targeting Visor, Sky-City Dwarves
  Buccaneer): no ", closest" on the defender picker, no closest line on the confirm card, no "- closest" in the movement
  overlay; the Combat Calculator's melee pane offers no closest-target tick for it (its shooting pane does).
