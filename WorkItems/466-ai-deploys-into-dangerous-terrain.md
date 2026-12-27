# 466 — AI deployment ignores Dangerous terrain

**Status**: done
**Related**: #420 / #446 (3.6 dangerous terrain: a unit that activates in it tests first), #442 (AI parity 3.6)

## Goal

The AI deployment placer (every profile, including the Strategist) does not deploy a unit with bases in
Dangerous terrain unless there is no legal alternative. Done means the replay's deployment shape picks
mire-free spots, and an AI unit that does start in Dangerous terrain leaves it on its first move.

## Evidence (Chris's 2026-11-04 game, v0.4.1)

Replay `replay-20261105-003847-High-Elf-Fleets-vs-Lightning-Ladies.fdgreplay`. Table 72x48. The Strategist
(P2, Blessed Sisters) deployed in zone y 0-9.

- The only Dangerous piece was the AI's own **Sunken mire** (terrain step #009, Difficult+Dangerous), placed
  inside its own zone: three circles around (18.46,4.53), at (18.64,6.83) r3.5, (16.16,3.64) r3.0 and
  (20.05,2.58) r2.5, covering roughly x 13-24, y 0-10.
- At the end of deployment (`--at 44` cut):
  - Biker Sisters had all 3 bases in the mire.
  - Fanatic Sisters had 10 of 11 in it.
  - One Warrior Sisters squad had 2 of 11 in it.
- R1 cost (3.6 rule: test at the start of activation):
  - #065 Warrior Sisters: 13 dice, 2 models dead.
  - #086 Biker Sisters: 2 wounds.
  - #089 Fanatic Sisters: 2 models dead.
- Then Biker Sisters moved 3.7" sideways *inside* the mire at #088, from (17.2,2.6) to (20.1,3.2), and tested
  again at #175 in R2 (1 model dead plus a wound). They only got out at #177.

## Notes

- 2026-11-10: both facets landed (engine `6ba824bb`). Engine suite 4648/0, full build, headless smoke green.
  - **(a) Deployment.** `AiPlaceObjectsResolver` snapshots Dangerous terrain per Resolve and the block
    search (`FindBlockCenter` / `FindEdgeBlockCenter`) takes the first centre that is legal AND has no base
    in it. No such centre: the legal centre with the fewest bases in it; no legal centre at all: the old
    least-bad one. `BlockPenalty` is untouched - Dangerous is a preference among legal spots, never a
    legality term. Covers every placement that goes through the block search (deploy, Scout, Ambush,
    disembark, edge redeploy). The deploy-time reposition (`AdvanceAfterDeploying`) may not carry more bases
    into a piece than standing still leaves there. Flying / Aircraft are exempt on the Tactician-family
    resolver (`IgnoresDangerousTerrain` override, the same AllTerrain waiver the activation test uses).
  - **(b) Moves.** Three changes:
    - New candidate family M15 `LeaveDangerousTerrain` in `MacroActionGenerator`: when a living base
      stands in a Dangerous piece (not Flying, not the last round), the nearest clear ground in up to two
      directions >= 60 degrees apart, at Advance and Rush budgets. The exit search shifts the formation as
      it stands (per-base circumscribing discs), not a bounding disc - a unit flush against its table edge
      fits no bounding disc there.
    - When some M15 candidate ends fully clear, every other MOVING candidate that ends with a base in the
      piece is dropped (Hold stays; a charge that lands stays).
    - `DangerousEndCost` is graded (`ModelsEndingInDangerousTerrain`): the full test as the floor, times
      `1 + MoveDangerousDepth x share of models still in`. Priced at its own weight
      `MoveDangerousTerrain = 1` instead of `MoveRetaliation` (0.45). Zero in the last round.
  - Tests: `AiPlaceObjectsResolverTests` (3 new), `TacticianDeploymentTests` (2 new),
    `TacticianDangerousTerrainTests` (new file, 7).
  - Replay check. `--at 86` cut (Biker Sisters about to activate, R1), resumed headless with
    `--ai-profile strategist --log-decisions`:
    - Fanatic Sisters now pick `LeaveDangerousTerrain to=(23,12)`.
    - Biker Sisters still test again in R2. Not improvable from where they were deployed: the mire is
      about 9in across where they stood and also Difficult (6in cap), so no single move clears it, and the
      R2 test is owed whatever they do. Facet (a) is the cure for that unit.
    - Deployment itself could not be re-run from the replay: a save cut before step 44 (the main phase)
      is not resumable. Facet (a) is verified by the unit tests only - **not yet seen in a live game**.
  - One of the three Strategist re-runs died with a segfault (exit 139) mid-search in R2, at
    "Entered Choose Unit to Activate stage". The identical command re-run finished the game (exit 0). Not
    reproduced, cause unknown, not shown to be related to this change; recorded here in case it recurs.
- 2026-11-04: filed from the replay. Code context:
  - The Strategist deploys through `TacticianPlaceObjectsResolver` (`Ai/Tactician/Resolvers/TacticianPlaceObjectsResolver.cs`).
    It only re-aims `PreferredBlockCenter`.
  - Legality and scoring live in the base class `AiPlaceObjectsResolver.BlockPenalty` (~:458-485). It
    penalises out-of-zone placement, overlap, enemy spacing and Impassible terrain (`_impassibleTerrain`).
    **Nothing checks Dangerous terrain.**
  - The in-game move scorer does price it: `TacticianPlanner.DangerousEndCost` (~:1919), via
    `TacticalAnalysis.EndsInDangerousTerrain`. That was not enough to pull the Bikers out at #088.
    Likely reasons:
    - The mire is also Difficult, so the move was short.
    - Hold and every short candidate all end in the mire, so the cost cancels out between them.
    - The term is "any base overlaps", so getting most models out earns nothing.

## Decisions

- Two facets, which can land separately:
  - (a) A Dangerous penalty in `BlockPenalty` for deployment, applied to Scout/Ambush/reserve placements too.
  - (b) A graded per-model "bases left in Dangerous" term in the move scorer, so partial escape counts.
- The cost alone was not enough for the Strategist, hence the candidate-list rule. Its search scores a
  candidate by a leaf evaluator (material / objective shares, or the trained net) that knows nothing of
  terrain, and the test lands at the unit's next activation, beyond the tree's horizon. With only the
  graded cost in, the replay re-run had the Fanatic Sisters take `AdvanceOnObjective` through the mire; with
  the rule they take the exit. Teaching the leaf evaluator would touch
  the feature schema the net is trained on (#191), so the rule sits in the generator, where every profile
  reads it.
- Par pricing was needed as well as grading: at `MoveRetaliation` (0.45), a 6in step toward an objective
  outbid a sixth of the unit, and the one-ply planner rushed deeper into the mire rather than take the exit.
- Hold is deliberately left to the planner's cost, not the rule: a marker or a firing position inside a
  Dangerous piece can be worth the test.

## Outcome

Closed 2026-11-10. The AI no longer deploys into Dangerous terrain while a legal clear spot exists, and a
unit that starts in it walks out when one move can clear it. Deferred / not done:

- The solo-rules bot has no rule evaluator, so its Flying units also steer round Dangerous terrain when
  deploying (harmless, slightly conservative).
- Whether the planner prices the test for moving ACROSS a Dangerous piece it does not end in was not
  examined; this item only covers ending / standing in one.
- A unit that cannot clear the piece in one move gets M15 candidates aimed at the nearest edge and the
  graded cost, but nothing forces it toward the edge when the Strategist's search prefers another move.
- Deployment not yet observed in a live game (see Notes).
