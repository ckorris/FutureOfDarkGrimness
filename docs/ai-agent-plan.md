# Tactician — game-playing AI agent: master plan

Authored 2026-07-09 (superproject `334b58c`, engine `38c5aa5`), signed off by Chris the same day.
Umbrella work item: **#191** (`WorkItems/191-tactician-agent.md` is the running ledger; this file is
the design authority). Prerequisites: **#192 / #193 / #194**.
**Execution plan for Phases B+C (2026-09-03 onward): `docs/tactician-bc-campaign.md`** - branch
`tactician-bc`, step order, gates with generalization panels, model/effort policy. See the
2026-09-03 amendment (section 14) for the design deltas it introduced.

**Goal:** an AI opponent that gives a real challenge to human players, with any army against any
army, running on Chris's desktop (Threadripper 1950X 16C/32T, RTX 4070 Ti SUPER 16GB, 32GB RAM).
Built as a ladder — every phase is a shippable, benchmarkable bot, and every phase's output is the
next phase's infrastructure.

---

## 0. How to use this document (instructions to the implementing agent)

1. Read `CLAUDE.md`, then this file through section 6, then only the section for the current
   phase. Before touching resolvers/movement/deployment code, read `docs/ResolverGuide.md`;
   `docs/EngineNotes.md` is the engine map.
2. Work **one slice at a time** (house rule): implement -> test -> verify gate -> commit ->
   dated ledger entry in `WorkItems/191-tactician-agent.md`. Never batch slices.
3. Precision decays by design: Phases P and A are implementable specs; B is implementable with
   one mandatory spike (B0); C is design-level; D is a sketch. **Mandatory replan checkpoints**
   are listed in section 13 — do not treat the C/D sections as finished specs.
4. File/line claims below were verified 2026-07-09. Re-verify before relying on them; when the
   plan and reality disagree, reality wins — record the divergence in the ledger and patch the
   affected section of this doc in the same commit (G10).
5. Anything matching a **stop-and-ask trigger** (section 5) requires Chris's sign-off first.

---

## 1. Grounding facts (from the 2026-07-09 exploration)

**The seam.** The engine requests every player decision as an `IStageTaskRequest` resolved by an
`IStageResolver<TRequest, TResult>` in a `StageResolverRegistry`. There are exactly **16 request
types** (`FutureOfDarkGrimness/StageResolution/Requests/`; inventory table in
`docs/ResolverGuide.md`). The existing bot ("solo rules") is a third resolver set —
`FutureOfDarkGrimness/Ai/AiResolverRegistryFactory.cs` + `Players/ComputerPlayerController.cs` —
registered exactly like the CLI/GUI sets. A new agent is the same shape: registry in, decisions out.

**Existing bot character** (baseline to beat): legality-first heuristics. Fixed action priority
(Charge > Move > Shoot > Pass), move-toward-nearest-enemy, shoot-most-shooters-not-in-cover,
melee-the-weakest, **first-option-in-list for unit activation**, always declines casting/abilities,
`AutoFill()` wound assignment, **zero objective awareness** (although objectives alone decide the
winner). Its genuinely good part: validate-and-backoff ladders that never submit an illegal result
(`Ai/Resolvers/AiDefineMovementResolver.cs` etc.) — reuse these (G11).

**Observability.** `ITableState` exposes everything: positions, wounds, weapons, rule tokens,
`Progress.Scores` (per-player objective counts), `UnactivatedUnits`, objective `OwnerID`s. No
hidden information (reserve units sit at (0,0,0) by convention until placed).

**Speed.** A full 4-round headless game runs in ~1.4s wall *including* .NET startup; the
in-process template is `CliApp.RunAsync` (`FdgRaylib/Cli/CliApp.cs:51-106`): `LocalMessageBus` +
`GameDataStore`, one `FDGGame_AsLocal` per player with `AssignInterfaces(...)`, `PlayerSlot[]` +
`FDGServer`, await `OnGameEnded`. No built-in delays. Estimated parallel throughput on this
machine: order of 100k games/day.

**Dice.** `IDiceRoller.Roll` returns `IDiceResults` — a per-face **float histogram**.
`ERandomnessType.Probabilistic` resolves combat as exact expected values (fractional wounds flow
end-to-end — never int-lock a roll-derived value). `RealisticDiceRoller` is seedable via
`GameSettings.DiceSeed` (#167). Gaps (fixed in Phase P): `ProbabilisticDiceRoller.RollDecisive`
uses a **static unseeded** `Random` (morale tests, D3+2 objective count); no CLI `--seed`; several
AI resolvers own private unseeded `Random`s.

**Cloning.** `GameSaveSerializer.Save(GameDataStore) -> string` / `Load(string)` is an in-memory
deep clone of the whole game world (no file I/O; `StoreReplay.Rebuild` rewires everything).
`ScenarioCompiler` authors arbitrary mid-game states. Resume re-enters the state machine via the
`FDGServer` resume ctor (`GameModel/FDGServer.cs:74-100`) at **activation-boundary granularity**
(`GameProgressData`, written at `DeterminePlayerTurnStage`); `ScenarioLauncher.BuildResume`
(`FdgRaylib/Cli/ScenarioLauncher.cs:34-72`) is the ~40-line assembly template.

**Rules.** The decision-type surface is closed and small: rules almost always change *resolution*
(automatic sink math) or add entries to existing menus, not new decision kinds. 112 catalog
definitions + supplements; ~78% of book rule instances implemented; the rest are **silently
dropped at army load** (#168). The engine is the only ground truth — plan against what it does,
not what books say.

**Termination.** Fixed 4 rounds (`GameWideConstants.NUMBER_OF_ROUNDS`). `ReconcileObjectivesStage`
seizes/contests objectives each round end (3" radius); `VictoryCalculationStage` tallies owners.
The end signal is currently a **string only** (`OnGameEnded : Action<string>`) — fixed by #192.

---

## 2. Standing decisions (signed off by Chris, 2026-07-09)

D1. **Tactician is a new AI option, not a replacement.** The solo-rules bot is never modified
    behaviorally — it stays selectable, and it is the permanent benchmark baseline. (Refactors
    that share its machinery are allowed only with pin tests proving identical behavior.)
D2. **The bot ships in the engine submodule** (`FutureOfDarkGrimness/Ai/Tactician/`, peer of the
    existing `Ai/`). Engine modification is authorized for this effort **within** `Ai/Tactician/`
    plus the specific seams named in Phase P and B; anything else is a stop-and-ask.
    Submodule-first commit cadence applies throughout.
D3. **Training/benchmark infrastructure is a new console project `FdgLab/` in this superproject
    repo** — not a separate repo, not a new submodule. Rationale: the lab, the app, and the engine
    share one submodule pointer (no version skew); testing with the app is trivial because the bot
    lives in the engine; nothing lab-side ships with the engine because the engine repo is
    separate. Extract to its own repo later only if a real need appears.
D4. **ML stack: Python + PyTorch for training, ONNX for deployment.** Self-play data is exported
    from C# to files; training runs in Python (`FdgLab/python/`); trained nets export to ONNX and
    run in C# via ONNX Runtime. The engine takes **no ML dependency**: it defines
    `IPositionEvaluator`; the heuristic implementation is engine-side; `OnnxPositionEvaluator`
    lives app-side and is injected via `TacticianOptions`.
D5. **Search over macro-actions; geometry, never sampling.** Continuous decisions (movement,
    deployment) are converted to a small set of goal-directed candidates produced by pathfinding
    plus the engine's own legality machinery. Random position sampling is forbidden (it fails the
    narrow-hallway case by construction).
D6. **ML enters as evaluation, not as a raw action policy.** The learned component is a position
    value function (later plus a policy *prior* that ranks search candidates). Decisions are
    always made by search over the real engine. This is what makes "any army vs any army" work:
    the value function generalizes a scalar judgment; the engine handles the rules exactly.

---

## 3. Architecture

| Component | Where | Role |
|---|---|---|
| `TacticianResolverRegistryFactory` + `TacticianOptions` | engine `Ai/Tactician/` | Builds the Tactician's resolver registry; options carry evaluator, time budget, feature flags |
| `EAiProfile { SoloRules, Tactician }` | engine | AI selection, threaded through CLI/scenario flags (lobby UI in A6) |
| `CombatMath` | engine `Ai/Tactician/` | Closed-form expected-outcome estimates, pin-tested against engine resolution |
| `TacticalAnalysis` | engine `Ai/Tactician/` | Threat ranges, objective-control math, unit value model — shared queries |
| `MovementPlanner` + `MacroActionGenerator` | engine `Ai/Tactician/` | Pathfinding + goal enumeration -> validated candidate decisions (Appendix A vocabulary) |
| `IPositionEvaluator` (+ `HeuristicEvaluator`) | engine `Ai/Tactician/` | Position -> score seam; hand-crafted impl engine-side |
| `SimulationService` | engine `Ai/Tactician/Simulation/` | Snapshot / advance-one-activation / rollout, built on `GameSaveSerializer` + resume ctor |
| MCTS searcher | engine `Ai/Tactician/Search/` | UCT over composite activation decisions (Phase B) |
| `FdgLab` console app | superproject `FdgLab/` | `GameRunner` (in-process parallel games), benchmark matrix, strategy probes, self-play data exporter, `OnnxPositionEvaluator` |
| Training scripts | `FdgLab/python/` | PyTorch/LightGBM training, ONNX export |

Data flow (C onward): FdgLab self-play -> feature/outcome files -> Python training -> ONNX model
-> injected evaluator -> stronger self-play -> repeat.

---

## 4. Invariants and working guidelines

G1. **The engine is ground truth.** Any closed-form math (CombatMath) must have a pin test
    comparing it to actual engine probabilistic resolution; on mismatch, the engine wins.
    Never reimplement a rule's effect from the rulebook — mirror what the engine does.
G2. **Never trust a benchmark number without reading games.** Every gate run includes skimming
    at least 3 full game logs per direction and checking fault/timeout counts. A win caused by
    the opponent crashing is not a win; log-visible degenerate behavior (units oscillating,
    never casting, suicide charges) invalidates the number even if it is high.
G3. **Never fault a stage.** The Tactician must always submit a legal result. Every emitted
    result passes the engine validators first (reuse the validate-and-backoff ladders). If no
    macro-action candidate is feasible, fall back to delegating that single request to the
    solo-rules resolver and log the fallback with reason. Fallback rate is a tracked metric;
    an invalid submission is a P0 bug.
G4. **Benchmark discipline.** Fixed, seeded matchup matrix; side-swapped; N >= 200 games per
    comparison; score = wins + 0.5 * ties. Every gate records in the #191 ledger: superproject +
    engine commit hashes, seeds, per-matchup and aggregate rates, fault counts, decision-time
    stats. Comparisons always against *all* previous rungs (solo-rules, A, B, ...), which stay
    selectable behind flags forever.
G5. **Determinism.** Same seed + same build => identical game. All new randomness draws from the
    game's seeded source (`IGameContext.DiceRoller` or a `GameSettings`-owned seeded RNG). No
    `Random.Shared`, no time-based seeds, no static mutable RNG, no decision derived from
    unordered collection iteration.
G6. **Measure before optimizing.** Clone cost, node-expansion cost, inference latency: measured
    and recorded before any optimization work is scheduled.
G7. **Slices stay small.** If a slice exceeds ~2 working sessions or sprouts unplanned scope,
    stop, split it, record the split in the ledger. Never silently cut scope — deferred facets
    are written down at the moment of deferral.
G8. **House invariants** (repeated because they bite here): dice-derived values stay `float`
    (probabilistic mode); objectives decide winners, never unit counts; user-facing text is
    ASCII-only; engine tests green + full build before any commit; submodule-first cadence.
G9. **Training hygiene (C/D):** held-out army pairs never appear in training data; a trained
    evaluator is promoted only by beating the incumbent on the benchmark (G4), never on loss
    curves alone; training data provenance (generating agent + commit) is recorded per file.
G10. **Plan maintenance:** when reality diverges from this plan, update the affected section in
    the same commit as the divergence, with a dated note. Future sessions must be able to trust
    this document.
G11. **Prefer existing machinery** — `MovementUtilities.ValidatePaths`, `CohesiveFormation`,
    `ScenarioCompiler`, `GameSaveSerializer`, the dice rollers — over parallel reimplementations.
G12. **Explainability aid:** every Tactician decision logs a one-line ASCII rationale on the
    Debug channel (`intent=ChargeToContact target=U7 score=3.42 alternatives=5`). This is the
    primary debugging instrument for "why did it do that" and costs little.

---

## 5. Stop-and-ask-Chris triggers

- Engine changes outside `Ai/Tactician/` and the named P/B seams (#192 result object, #193
  seeding, B0's pause/step hook if needed).
- Any behavioral change to the solo-rules bot, the GUI, save format, or wire format.
- Changes to the macro-action vocabulary (Appendix A) — additions and removals both.
- New dependencies beyond the agreed set (C#: ONNX Runtime; Python: PyTorch, numpy, pandas,
  pyarrow, lightgbm/xgboost, onnx).
- Wanting to lower a gate threshold, or a gate failed after two distinct fix attempts.
- Any training run projected over ~12 hours.
- Curating or changing the benchmark army pool.
- **Starting slice A3c (goal enumeration):** SATISFIED 2026-07-09 — Chris confirmed Appendix A
  v2 with one edit (mid-game MoveToEmbark cut from M12; see the appendix entry). Recorded here,
  in the appendix header, and in the #191 ledger.

---

## 6. Verification instruments (built once in Phase P, used at every gate)

**6.1 Benchmark matrix.** An army pool of ~8 armies curated by Chris (stop-and-ask trigger),
spanning archetypes: horde melee, elite shooting, mixed arms, caster-heavy, tough/vehicle-heavy,
ambush/scout-heavy (+ suggested: a transport list, and a second-faction repeat of one archetype).
*Point level (decided with Chris 2026-07-09): 2,000 points, uniform across the pool* — matches
real play (usually 2k+), expresses full archetypes, and big games degrade through small-force
regimes anyway (the reverse is false). Throughput cost accepted; measure real game wall-time on
the first 2k army (G6) and record it. C-gate rider: hold out one army PAIR at a different point
level (e.g. 1k) to probe generalization across game SIZE. A fixed matchup list (~12 pairs
including mirrors) x >= 100 seeds x side swap.
Output: per-matchup and aggregate score, fault/timeout counts, decision-time distribution;
markdown + CSV under `FdgLab/reports/` (gitignored; gate summaries copied into the #191 ledger).

**6.2 Strategy probes.** Hand-authored scenarios (via `ScenarioCompiler`) with one known-best
decision, scored automatically ("did the agent choose it"). Initial probe set:
- *hallway*: unit at the mouth of a narrow terrain corridor; correct move traverses it.
- *lane-block*: an anti-tank unit can occupy the only approach a vehicle has to an objective
  (Chris's canonical example).
- *last-round steal*: a rush move at round 4 flips an objective; nothing else matters.
- *focus-fire*: concentrating shooting kills one unit; spreading kills none.
- *charge-vs-shoot*: expected melee outcome clearly better/worse than shooting, alternated.
- *buff-anticipation*: casting a defensive buff this turn is correct because of next turn's threat.
Probes are informational dashboards from Phase A onward; specific probes become gating at the
phase where their capability is claimed (marked per gate below).

**6.3 Math pin tests.** CombatMath vs actual engine probabilistic resolution over a generated
matrix of attacker/defender pairs drawn from the army books (including rule-carrying units).
Tolerance: |delta expected wounds| <= max(0.05, 2%). Unsupported rules are listed, not silently
wrong (the test asserts the supported set and reports coverage).

**6.4 Determinism tests.** Same-seed transcript equality (filter timestamps); same-seed equality
when run solo vs amid 16 concurrent games (cross-talk detector).

---

## 7. Phase P — prerequisites (work items #192, #193, #194)

Estimated effort: 3-6 sessions. All three are mechanical; suitable for any model.

**P1 = #192 — Structured game result.** Engine.
- `GameResult` record: `EGameOutcome { Win, Tie, Fault }`, `PlayerID? Winner`,
  per-player final scores, rounds played. Built by `VictoryCalculationStage`; surfaced as
  `FDGServer.OnGameCompleted : Action<GameResult>` alongside the existing string event (which
  stays for compatibility). Headless CLI prints one structured summary line.
- *Verify:* integration test (mirror the nearest `*RuleIntegrationTests`) asserting winner matches
  the objective tally, including tie and zero-objective cases; headless smoke exits 0 with the
  structured line.

**P2 = #193 — Determinism and seeding pass.** Engine + app.
- (a) `ProbabilisticDiceRoller`: replace the static `Random` behind `RollDecisive` with a
  per-instance seeded RNG driven by `GameSettings.DiceSeed`, mirroring `RealisticDiceRoller`
  (#167 plumbing). (b) Audit and seed every other RNG on the game path — known: the solo-rules
  `AiPlaceObjectiveResolver` (random X) and `AiPlaceOneTerrainResolver` (random template/rotation/
  position); route through `IGameContext.DiceRoller` or a `GameSettings`-owned seeded `Random`
  (behavior under a given seed may change; solo-rules *distributional* behavior must not — pin
  with existing AI tests). (c) CLI `--seed N` for headless and scenario paths. (d) No static
  mutable RNG remains anywhere in the engine (parallel-game safety).
- *Verify:* the 6.4 determinism tests, added to the suite.

**P3 = #194 — FdgLab project: GameRunner, benchmark, probes.** New app-side project.
- `FdgLab/FdgLab.csproj` console app referencing the engine project.
- `GameRunner.RunGame(GameSpec) -> GameRecord`: fully in-process game, both sides AI, per the
  `CliApp.RunAsync` template minus stdin. `GameSpec` = armies, seed, per-slot `EAiProfile`,
  randomness type, round count. `GameRecord` = `GameResult`, wall time, decision count/timing,
  optional per-round score trace, optional state snapshots (for C's data pipeline later).
- Watchdog: a game exceeding a time limit is cancelled and recorded as `Fault` — a hung resolver
  must never wedge the fleet. (Side benefit: the benchmark doubles as an engine fuzz harness;
  fault rates get tracked from day one.)
- Parallel runner with configurable degree of parallelism; benchmark command
  (`fdglab bench --pool <dir> --games N --out report.md`) implementing 6.1; probe command
  scaffold implementing 6.2 (probes themselves authored in Phase A+).
- *Verify:* 200-game solo-rules-vs-solo-rules matrix completes with zero hangs and plausibly
  symmetric results; identical re-run reproduces identical aggregates (G5); throughput and fault
  baseline recorded in the ledger.

**P-gate:** all three verified; the solo-rules-vs-solo-rules baseline report archived in the
ledger. Replan checkpoint: confirm measured throughput supports B/C assumptions (section 13).

---

## 8. Phase A — competent evaluation-driven agent (no search)

Estimated effort: 8-14 sessions. Target character: "tactically sharp, strategically naive" — it
does the math and plays the objectives, but doesn't yet anticipate.

**A0 — Tactician scaffold.** `Ai/Tactician/` + `TacticianResolverRegistryFactory.CreateController
(tableState, playerId, TacticianOptions)`, initially delegating *every* request to solo-rules
resolver instances. `EAiProfile` enum; `--ai-profile tactician` on headless + scenario paths
(lobby UI deferred to A6). *Verify:* a seeded headless Tactician-vs-Tactician game is
transcript-identical to solo-rules-vs-solo-rules under the same seed.

**A1 — CombatMath.** Expected wounds/kills for (attacking unit, weapon set) vs (target unit,
range/cover context): hit probability from Quality + modifiers, save from Defense + AP, plus the
~15 highest-frequency combat rules by book instance count (candidates: Rending, Blast(X),
Deadly(X), Furious, Reliable, Poison, Stealth, cover, Regeneration, Tough(X) spillover, Fear's
morale contribution; finalize the list from actual counts and record it). Melee variant includes
return strikes and fatigue. Everything unsupported is *listed* (6.3 reports coverage), not
approximated silently. *Verify:* 6.3 pin tests green; coverage + discrepancy table in the ledger.
*As built (2026-07-09, G10 note):* implemented definition-driven rather than name-keyed — the
core catalog and the data-authored supplement share one Condition x Effect vocabulary, so
CombatMath mirrors only the stages' arithmetic and delegates every rule effect to the engine's
own read-only evaluation (`RuleEvaluator.EvaluateAllNamed` + the stages' sinks). All named
candidates above are covered AND their clones price themselves for free; "Poison" does not exist
in the engine (no such catalog rule). Coverage/gaps recorded per the A1 ledger entry in #191.

**A2 — TacticalAnalysis.** Per-unit threat range (mobility + weapon range) and expected-damage-
at-range queries; objective-control math (who holds/contests within 3", projected at round end);
a unit value model (point cost when present, else f(wounds, quality, weapon output) — calibrate
roughly against book points). *Verify:* unit tests on authored scenario states.

**A3 — MovementPlanner + MacroActionGenerator.** The load-bearing slice; expect 2-3 sub-slices.
- A3a: extract the solo-rules movement machinery (gap targeting, `CohesiveFormation.PackGrid`
  formation packing, validate-with-`MovementUtilities.ValidatePaths`-and-backoff ladder) into
  shared `MovementPlanner` primitives. Solo-rules resolvers call the shared code; behavior pinned
  identical by the existing AI tests plus a seeded-transcript comparison (D1).
- A3b: pathfinding — coarse grid over the table (0.5-1" cells), cells blocked/costed by
  impassible/difficult terrain inflated by base radius; A*; path -> "advance along path up to
  budget" -> formation packing at the endpoint -> validation ladder.
- A3c: goal enumeration per **Appendix A** vocabulary; emits `MacroAction { intent, unit,
  target?, resolved request payloads }`; cap ~12 candidates per activation; Hold always included.
- *Verify:* per-goal unit tests; the **hallway probe passes at the generator level** (a
  corridor-traversing candidate is emitted); feasibility metric: on positions sampled from
  benchmark games, >= 95% of activations yield at least one valid non-Hold candidate.

**A4 — Greedy decision policy.** Replaces the delegated resolvers one request type at a time:
- Activation order: score urgency (threatened units, objective flips available, kill
  opportunities) instead of first-in-list.
- Action + movement choice: enumerate (action x macro-action) pairs; score =
  w1 * expected damage dealt (CombatMath, value-weighted) - w2 * expected retaliation next
  activation + w3 * objective-control delta (now and projected round end) + small terms
  (cover, range-band discipline). Weights are named constants in one file; tuning is benchmark-
  driven and recorded.
- Shooting target choice, melee defender choice: CombatMath value-weighted.
- Wound assignment: preserve output (choose casualties to keep the best weapons/models legal
  within engine constraints) instead of `AutoFill`.
- Deployment (A4b): use the generator inside the zone — deploy toward objectives/range bands,
  cover-aware; objective placement favoring own mobility/range profile.
- *Verify:* benchmark vs solo-rules after each replaced resolver; no regression in fault rate.

**A5 — Casting, abilities, reserves.** Enumerate spell/ability candidates (spell x valid target,
plus assist decisions): `dealHits` spells scored via CombatMath; buff/`addRule` spells get crude
static values (documented placeholder — honest note: *anticipatory* buff value arrives in Phase
C); cast-assist contributes when the expected value crosses a token-value heuristic; ambush/
reserve timing gets simple round/threat heuristics instead of "always deploy normally".
*Verify:* caster-heavy matchups improve or hold; logs show the agent actually casting (G2).

**A6 — Selection UX.** Lobby `AddAiPlayer` profile choice + flag polish. Small, last.

**A-gate:** aggregate >= 70% vs solo-rules across the matrix, no matchup below 50%, fault rate <=
baseline, hallway probe green (gating), other probes recorded. Chris plays >= 2 games and his
impressions go in the ledger verbatim.

---

## 9. Phase B — search: MCTS over composite activations

Estimated effort: 8-15 sessions. Opponent anticipation arrives here.

**B0 — Spike (mandatory, timeboxed ~1 session, pure measurement).**
- Measure `GameSaveSerializer.Save/Load` round-trip time and string size on mid-game states.
- Assemble a headless resumed server from a snapshot in-process (engine-side
  `SimulationService` built on the resume ctor, following the `ScenarioLauncher.BuildResume`
  pattern), auto-play one activation, capture the next activation-boundary snapshot; measure.
- **Top engineering risk lives here:** stopping/abandoning a simulated game cleanly. Engine stage
  transitions are fire-and-forget async void; there is no server stop API. The spike must answer:
  (a) can we run exactly one activation and capture state at the next `DeterminePlayerTurnStage`
  save-point; (b) can we abandon simulation servers without cumulative leaks (run 10k simulations,
  watch memory). If either fails: design a minimal pause/step hook at `DeterminePlayerTurnStage`
  (engine seam — stop-and-ask with the measurements in hand).
- Decision table from measured node-expansion cost: < 30ms -> full MCTS (hundreds of nodes per
  decision at a 5-10s budget); 30-200ms -> MCTS with small node counts leaning on the evaluator;
  > 200ms -> optimize the snapshot path before proceeding (binary serializer, partial clone —
  measure first, G6). Record everything in the ledger.

**B1 — SimulationService.** Engine, `Ai/Tactician/Simulation/`: `Snapshot(state)`,
`Advance(snapshot, compositeDecision) -> snapshot'` (scripted-resolver harness plays the
prescribed decision for the acting unit, then stops at the next boundary), and
`Rollout(snapshot, policy, toGameEnd) -> GameResult`. Per-simulation seeded RNG; probabilistic
dice for combat, sampled decisive rolls (chance nodes) resampled across rollouts.

**B2 — Composite action space.** Tree node = state at an activation boundary; edge = (unit to
activate, action, macro-action, primary target where applicable) built from MacroActionGenerator.
Branching estimate: ~5 units x ~8 actions ~ 40; progressive widening by visit count if larger.

**B3 — Rollout evaluation.** Playouts: both sides play the Phase-A greedy policy to game end.
Reward: win 1 / tie 0.5 / loss 0, plus a *small* objective-differential shaping term (lambda ~0.1,
tunable — beware reward hacking, G2). Average multiple rollouts per leaf for morale variance.

**B4 — UCT search.** Time-budgeted (config: 1-2s in benchmarks, 5-10s vs humans); root
parallelism across cores (simplest sound option); deterministic under a fixed seed for tests; no
transposition table (states too large — revisit only with evidence).

**B5 — Integration.** Search drives the major decisions (activation choice, action, movement,
shooting target); minor requests stay Phase-A heuristic. Feature flag selects A-greedy vs
B-search so both remain benchmarkable (G4).

**B-gate:** >= 60% vs Phase A; >= 85% vs solo-rules; decision time within budget; memory stable
over a 500-game run; *last-round steal* and *charge-vs-shoot* probes green (gating). Chris plays:
"does it feel like it anticipates?" — ledger verbatim. **Then the mandatory C replan (sec. 13).**

---

## 10. Phase C — learned value function (RE-DETAILED 2026-09-06 at the B replan, campaign step 11)

*Replan record (checkpoint 13.2, Fable 5.1, 2026-09-06). Inputs: B's measured costs (typed state copy
1.0 ms per expansion, hand leaf evaluator 1.8 ms, 750-800 iterations per interactive-budget decision at
2k, tree depth 7, 4 root workers), the exporter's data (v1: 86k A-play games at schema 1; v2: 33k+ at
schema 2 and growing ~8k games/h, ~17 rows per game after 1-in-4 boundary sampling, 20 trained-on
pairings across 1k/2k/3k/4k/2v2, 80/20 win/tie labels), the B-gate record (70.1% main matrix, panels
73/72/84 at 1k/3k/4k, 2v2 70/60, 0 faults in 1,332 games), the P4 result (Contest macro + contest-aware
marker terms: Orks 26 -> 44 on paired seeds, 8-pair regression slice 72.9 vs 71.9), and the code map
(`IPositionEvaluator` seam exists engine-side and is constructor-threaded; `TacticianOptions` has no
evaluator knob yet; the encoder is 71 wide and CombatMath-free; `MarkerTerms` feeds only the evaluator).
The original section is superseded by what follows; its estimates ("~200 floats", "10-20 sessions")
were pre-measurement guesses. Execution detail lives in `docs/tactician-bc-campaign.md` steps 12-16.*

**What the net is for, stated precisely.** B's leaf value approximates "the result if both sides play
the in-sim A policy from this boundary" - that is what a rollout with `InSimProfile = Tactician` would
return, and it is exactly the quantity A-vs-A self-play outcomes sample. So the FIRST net trains on the
A-play data already on disk (no B-play needed to start); B-play data enters once, as the C4
regeneration, to correct the tree's own state distribution. This resolves the "why train on A-play"
question the campaign doc left open at step 12 (D7 pulled the exporter forward for precisely this).

**Vocabulary review (13.2), verdict: no change beyond M14.** Post-P4 A-play picks Contest for 13% of
planned activations (fourth most common after AdvanceOnObjective, ChargeToContact, RushObjective); the
Orks failure analysis (36 transcripts) found the gap was contest RESOLUTION (bodies, mass, tempo), not a
missing move type, and P4 closed the measured half of it. M1-M14 stand for C. The two known A facets
(last-round marker denial in the in-sim policy; the `charge-vs-shoot-shoot-favored` probe pin) are
carried as B/A items, not C blockers.

**C1 - schema v3 + finalize (the one stop-and-ask).** The hand evaluator now reads v2's side block PLUS
`MarkerTerms` (contest strength = our mass share among units within 6" of a non-owned marker; open
approach = nearest-friendly proximity to each non-owned marker), which no exported row carries. A net
trained on v2 rows is blind to the term that produced P4's gain. **v3 = v2 + 2 per-side features
(`obj_contest_strength`, `obj_open_approach`) = 7 + 18 x 4 = 79 floats, plus one per-row field
`hand_value` (the shipping hand evaluator's value for the acting side at that boundary).** The rule:
*the net must see everything the hand evaluator sees, and every row must record what the hand
evaluator said*, so training has an offline baseline to beat before any box-day is spent. Cost fits
the 5 ms exporter budget (encoder 1.5 + hand 1.8). Fatigue and firepower bands stay deferred (schema
sec 4). Self-play restarts into a NEW directory at a new seed base (v2 data stays valid v2 data);
generation is cheap enough (~190k games/day) that the bump costs a day, and it is only cheap NOW.

**C1 data mix.** The 20 trained-on pairings from `pool.json` at the existing five level/shape panels,
held-out pairs excluded by the exporter (unchanged). *The step-12 item "extract the lobby's random-army
generator so the mix can draw armies at any point level" is dropped: no generator exists - `BotArmyPicker`
selects among pre-built `.fdgarmy` files by points, and FdgLab cannot reference FdgRaylib by design.* A
book-based random army builder is a separate work item (useful for R6 pool refresh), not on C's path.
B-play at low volume: `selfplay` gains a profile/budget passthrough (mix.json entry `Strategist` at the
benchmark budget, 4 workers, dop 6) for ~5k games as a VALIDATION set (calibration on tree-reached
states) and later as C4's regeneration channel.

**C2 - training.** `FdgLab/python/` (uv: lightgbm, torch, pandas, pyarrow, onnx, onnxruntime; the box has
an RTX 4070 Ti Super). Loader: jsonl.gz -> parquet with the schema-v3 range checks of schema sec 7.
Targets: two heads, `result` (expected score in [0,1], BCE) and `obj_diff_norm` (MSE, auxiliary). Split:
held-out pairs at every level + the 2v2 cell (never trained), plus a by-game seed split inside trained
pairs. Baseline first: LightGBM on the 79 floats (diagnostic, reports held-out vs trained gap); then the
MLP 79 -> 128 -> 64 -> 2 (about 20k weights - CPU-trivial, and small on purpose). **Offline promotion
bar before C3:** held-out log-loss beats the `hand_value` baseline (the hand evaluator scored on the
same rows as a predictor) AND the held-out-pair gap to trained pairs is within the noise of the split.
If LightGBM beats the MLP by a wide margin that is a feature-engineering signal, not a reason to ship
trees. Loss curves are diagnostics only (G9).

**C3 - inference: plain C# forward pass, ONNX as the interchange format (design change, flagged).**
The original C3 named an `OnnxPositionEvaluator` over ONNX Runtime. At this net size (a 3-layer MLP,
~20k weights) a hand-written dense forward pass in C# runs in tens of microseconds, and it removes a
native-library dependency from four unsigned platform archives (R7 disappears instead of being
verified). So: `MlpPositionEvaluator : IPositionEvaluator` engine-side, weights loaded from a small
JSON asset (layers, activations, per-feature normalization); the python side exports BOTH the JSON and
an ONNX file, and a parity test asserts the C# forward pass matches onnxruntime to 1e-5 on 1,000 rows.
Per-side evaluation: build each side's v3 block (SELF/ALLY/ENEMY_SUM/ENEMY_MAX from that side's
perspective) and run the net once per side; in two-side games symmetrize `v = (v_self + 1 - v_other)/2`
so `SideValues.IsComplementaryTwoSide` holds by construction; n-side normalizes to sum 1 as
`ObjectiveShareEvaluator` does. `TacticianOptions` gains the evaluator knob (the seam is already
constructor-threaded through `StrategistActivationResolver`); a new `EAiProfile` value selects it.

**C4 - integration.** Three arms on a 4-pair slice at the BENCHMARK budget (cheap, 48 games each):
net-only leaf, blend 0.5 net/hand, hand (control). Pick on the slice, confirm at the interactive
budget on the same pairs. Then ONE regeneration: ~5k B-play games with the winning arm, retrain with
those rows added (weighted so they are not swamped), re-slice. Two iterations maximum before the gate;
a second miss is a 13.4 stop. Value-truncated rollouts (P2) stay deferred unless the slice says the
leaf is the bottleneck - depth 7 at 2k already reaches the last round from a round-4 root.

**C-gate (unchanged bar, costed).** >= 55% vs B on the 2k main matrix, every panel cell >= 50 vs B,
held-out pairs within ~5 of trained pairs, held-out 2v2 within ~5, lane-block and buff-anticipation
probes green (they do not exist yet - authored before the gate, in the step-10 probe harness), Chris's
>= 2 games verbatim. Both sides search, so a C-vs-B game costs ~2x a B-vs-A game: main matrix ~14 h
and panels ~16 h at dop 6, interactive budget. Screen at the benchmark budget first (4x cheaper) and
spend the interactive-budget run only on a candidate that passed the screen.

**Effort (re-estimated).** Step 12: 2 bursts (Sonnet). Step 13: 2-3 bursts (Sonnet; Opus reads the
first training result). Step 14: 1-2 bursts (Sonnet). Step 15: Opus design turn + 1-2 Sonnet bursts +
~2 box-days. Step 16: ~1.5 box-days per attempt. Calendar: lobby-playable C around 2026-09-10 to 12,
L2 within the following week if the net clears the offline bar on the first serious attempt.

---

## 11. Phase D — self-improvement loop (REPLANNED 2026-12-12, checkpoint 13.3; original sketch kept first)

AlphaZero-shaped generation loop: self-play with search + root exploration noise -> record
(state, search visit distribution over macro-actions, outcome) -> retrain value net + a **policy
prior** over macro-action candidates (the prior guides UCT selection and prunes candidate
generation) -> promotion gate: new generation plays incumbent, promoted at >= 55% -> repeat.
League play (incumbent + past generations + solo-rules + Phase-A) resists self-play collapse.
Compute envelope: ~100k games/day => a 20-50k-game generation is ~0.5-2 days; plan for tens of
generations, not thousands. **Do not pre-build D infrastructure during earlier phases** (house
design principle: grow vocabulary on demand).

### 11.1 Replan record (2026-12-12, Fable 5.2, checkpoint 13.3) - signed off except F3 (schema v4)

*Status: the two top-level decisions and forks F1, F2, F4 are signed off (11.7); schema v4 (F3) is still a
stop-and-ask. Ledger: `WorkItems/191-tactician-agent.md`, 2026-12-12 entry.*

**Decisions (Chris, 2026-12-12).**
- **D12. D is worth doing, as policy net + value net** (not a leaf-only retrain). Reason recorded: the search
  measured compute-bound, not knowledge-bound (4.3x thinking time = +13.5 vs the Tactician; the leaf swap =
  about +2; about +2 per doubling of iterations), so the lever is where iterations are spent, which is what a
  policy prior decides.
- **D13. Per-unit inputs** ("go all the way with the deep learning"), not the 77 side-aggregate floats. The
  side-aggregate encoder and `StrategistLeafV1` stay as the incumbent and the control arm.

**Base.** Branch `tactician-d` off `feature/opr-3.6.1` (app 0.4.2, OPR 3.6.1, engine `8a6646aa`), verified
2026-12-12: build 0 errors, engine suite 4993 passed / 1 skipped, headless smoke exit 0. The 3.6.1 GUI
hand-verify (#486) is still open; a rule fix that comes out of it makes earlier self-play slightly stale
(accepted). All self-play data on disk before this date is 3.5-era rules and policy: pipeline fixtures only.

**Measured inputs.**
- *Self-play throughput with search (probe, 2026-12-12, `fdg-lab-scratch/phaseD-probe-2026-12-12`):*
  Strategist mirror, `iters:64` per worker x 4 workers, shipped leaf, 8 single-game processes, the
  mix-strategist level mix: 112 games in 1500 s, 0 faults, 0 timeouts = about **6,500 games/day**. Mean game
  wall 20 s (1k) / 61 s (2k) / 97 s (3k) / 121 s (4k) / 206 s (2v2); 2v2 is a quarter of games and about half
  the compute. The sketch's "100k games/day" was the A-play rate and does not apply: a 5k-game generation is
  one overnight run, a 20-50k generation is 3-8 days. Process count was not swept (32 search threads on 16
  cores); do that before the first long run.
- *Fixed effort only.* Every D self-play run and every D bench uses `iters:N` and single-game processes
  (#474: one process does not scale searches across games, and a clock budget under load starves the search).
- *The seams already exist.* The tree is PUCT with priors at both levels: `UnitBranch.Prior` (softmax of the A
  policy's activation scores) and `SearchEdge.Prior` (softmax of `TacticianPlanner.Score` over the unit's
  macro-action candidates), both produced in `TacticianActionSpace`; progressive widening opens in prior
  order. `SearchResult` already carries the merged per-edge root visits (`RootEdgeStat`). `IPositionEvaluator`
  is the value seam. So a policy net replaces or blends two softmaxes and one ordering; no new search machinery.
- *The one earlier regeneration* (C4: retrain on 5k net-leaf B-play games) lost to v1 (46.9 vs 51.6). First
  data point that the loop is not automatically monotone; the promotion gate is not optional.

### 11.2 The net (proposal)

One network, three outputs, evaluated once per opened tree node.

- **Input: a set of tokens, from the acting player's perspective.** One token per unit on both sides (on the
  table, embarked or in reserve), one per objective, one global token (round and activation clock, first-mover
  flag - in practice the 79 v3 floats), and terrain pieces. Board coordinates stay in the table's own frame
  (corrected at D2, 2026-12-12: the table state does not record deployment sides, so there is no cheap
  "acting side plays up" frame); training mirrors rows on both axes instead. No positional encoding: position
  is a feature, the set is unordered.
- **Unit token (target about 40 floats, final list is fork F3).** Starts from the existing 16-wide entity row
  (schema sec 5) and adds what a per-unit net needs: relation one-hot (self / ally / enemy), position,
  models and wounds remaining as fractions, points share, Quality / Defense / Tough, move reach, ranged reach
  and a ranged and a melee strength summary, status bits (activated, Shaken, fatigued, **moved this round** -
  #480 D19, embarked, in reserve), and a short list of rule-family bits (caster, transport, hero, fearless,
  flying, ambush, indirect, ...). **Stats only, never identity:** no army id, no unit name, no roster index as
  a feature, so the net reads an army it never trained on (goal: any army vs any army; R6). G13 holds: every
  value a fraction or normalized.
- **Trunk:** a small transformer encoder (starting point: width 64-96, 2-3 layers, 4 heads; on the order of
  100-200k weights). Sized by measured C# inference cost, not by taste (11.4).
- **Value head:** from the global token: `result` in [0,1] and `obj_diff_norm` (auxiliary), as in C2. Two-side
  symmetrization and n-side normalization exactly as `MlpPositionEvaluator` does today.
- **Policy head, two levels, mirroring the tree.** (1) *Unit head:* one logit per own activatable unit token -
  the prior over which unit to activate. (2) *Move head:* for one unit, one logit per macro-action candidate,
  from the unit's embedding, the global embedding, the candidate's own features (intent M1-M15, action type,
  feasibility, range band, projected centroid) and the embedding of the candidate's target token (enemy unit,
  objective or ally) when it has one. **The net ranks the candidates `MacroActionGenerator` produces; it does
  not invent moves** (fork F2) - every candidate stays an engine-valid move built through the planner ladder (G3).

### 11.3 Data (schema v4 - a stop-and-ask, fork F3)

Recorded at **every** Strategist decision (not one boundary in four - a policy target exists only where a
search ran): the token table, the candidate list per opened unit branch with its features, the merged root
visit counts per unit and per edge, the root's backed-up value, the chosen edge, and at game end the same
labels as v3. Targets: unit head = visit share per unit branch; move head = visit share among a branch's
edges (branches with too few visits are masked); value = game result, with the root value as an auxiliary.
Rough size: 30-90 decisions a game at about 10-20 KB compressed = about 1 MB a game, about 5 GB per 5k-game
generation (530 GB free). v3 rows keep being written beside it so the incumbent stays measurable.

Self-play diversity: root exploration noise and visit-proportional sampling in the opening rounds, greedy after
(numbers set at build time, recorded in the data header). **Built 2026-12-13** (`RootExploration` /
`ExplorationPlan` in the engine, the `explore` block of a self-play mix entry, `FdgLab/armies/mix-d-explore.json`):
Dirichlet noise on the root's unit priors and each root unit's move priors, eps 0.25, alpha 0.5, ONE draw per search
shared by all workers; the played unit and then its move sampled in proportion to visits^2 (temperature 0.5) in
round 1 only - a game is four rounds, and root visits are flat (the played edge holds a median 32% of its branch),
so plain proportional sampling over more rounds would be close to random play. Off unless a mix asks for it:
generation 0 ran without it, lobby play and benches never set it. The numbers are recorded in each game line's
`SearchBudget` label, and a sampled decision carries `Explored` (schema 8.1). These are first guesses, not tuned. Held-out pairings stay excluded from all training
data (`pool.json`, unchanged).

### 11.4 Inference (fork F1)

Budget: one search iteration costs 20-30 ms at 2k today, so a trunk pass of up to about 2 ms per opened node is
under 10% of an iteration; the move head is a small MLP per candidate. Proposal, following C3's precedent: a
**plain C# forward pass** (`System.Numerics.Tensors`), weights from a JSON/binary asset, python exports ONNX
too, and a parity test against onnxruntime to 1e-4 on recorded rows. No native dependency in the four unsigned
archives. The alternative is ONNX Runtime in the engine (faster for bigger nets, brings R7 back). The trunk
size in 11.2 is whatever fits the 2 ms budget on this box when measured.

### 11.5 Search integration

`TacticianActionSpace` takes an optional prior source. With a net: unit priors and move priors become
`blend * net + (1 - blend) * hand softmax` and the ORDER follows the blended prior, so widening opens the
net's preferred edges first. `blend` is a lab knob (0 = today's Strategist exactly, pinned by test). The value
head goes behind `IPositionEvaluator` like any other leaf. Not in generation 1: pruning candidate generation
by the unit prior (the real cost saver - enumeration is the expensive step - but only safe once the prior is
trusted).

### 11.6 Steps, bars and gates

| Step | What | Bar |
|---|---|---|
| D1 | Process-count sweep (4 / 6 / 8 / 12 single-game processes, about 10 min each) | pick the count for all D runs |
| D2 | Per-unit encoder + schema v4 exporter (engine + lab), encoder timing, determinism check | schema sec-7 style checks green; v3 rows unchanged |
| D3 | Generation 0 data: the CURRENT Strategist plays itself, about 5k games | 0 faults; row counts and visit statistics read by hand (G2) |
| D4 | Python: loader, model, training | value: held-out log-loss beats `StrategistLeafV1` on the same rows. policy: top-1 agreement with the search's choice beats the hand prior's, on held-out pairings too |
| D5 | C# forward pass, parity test, timing | parity 1e-4; trunk pass inside the 11.4 budget |
| D6 | Integration + slice: net priors / blend / net value vs the incumbent, fixed `iters:N`, mirrored | pooled +5 over incumbent, no pair 10 under (the C4 rule) |
| D7 | Promotion gate, then generation 1 from the promoted bot | below |
| D8 | Wide-pool generation: new lists (AoF especially) + random pairings, then retrain (sec 11.8) | 0 faults on every new list; AoF held-out scores reported beside GDF; the gate gains AoF panels |

**Promotion gate (per generation):** candidate vs incumbent head to head at fixed iterations, mirrored arms:
>= 55% on the 2k main matrix, every panel cell (1k / 3k / 4k / 2v2) >= 50, held-out pairings within about 5
of trained, all search probes green, Chris's >= 2 games. League opponents in later generations' self-play:
incumbent, earlier generations, the Tactician. A generation that fails promotion twice is a 13.4 stop.
Plan for a handful of generations, each about a day of generation plus training and a gate.

**Operating rules carried over:** Release lab binary copied out of tree; lab scripts and data under
`/home/chris/Projects/fdg-lab-scratch` or `FdgLab/data`, never `/tmp`; one heavy job at a time (the box
crashes under load; memtest86+ still recommended); training runs on the GPU only while no bench is being timed.

### 11.8 Wide-pool generation: more lists, random pairings (added 2026-12-15, Chris)

*Chris, 2026-12-15: make new lists (shippable as bot army choices), "add to the current plan a point where we
would do additional training with these new lists, and also with more randomized pairings... I expect that we are
especially lacking in AoF training data since there are fewer armies, and they generally play differently (more
melee-oriented, and with a number of abilities that are very common but near-absent in GDF)."*

**Why.** Generation 0 is 5,745 games over 20 fixed pairings of 26 Grimdark Future lists and NOT ONE Age of
Fantasy game. The data-size curve (#191 ledger 2026-12-15) says more games of that kind buy about 0.01 log-loss a
doubling for value and nothing for the move head: the limit is variety. The net reads each unit's stats and rule
effects, so it can only price a rule it has seen played - and the AoF books carry rules the GDF pool barely
touches.

**Lists.** 31 new lists authored 2026-12-15 with the `--build-list` dev flag (`FdgRaylib/Cli/ArmyListSpec.cs`:
the Forge's own compiler and validators; specs kept in `fdg-lab-scratch/phaseD-lists/specs`): 20 AoF (4 at 1k
beside the 4 that existed, 12 at 2k, 4 at 3k - 16 factions that had no list) and 11 GDF (9 factions that had no
list, at 1k and 2k, and two 4k lists for the thin level). Catalog after: 39 GDF + 24 AoF. Every list is exactly at
its points limit with no validator or force-org warning.

**Random pairings (built 2026-12-15: `LevelEntry.Draw`, `Pool.Catalog`, `selfplay --sample-only`, mix `mix-d-gen0b.json`).** A mix level gains `"draw": "random"`: each game draws its lists
from the catalog by the game's seed - two different lists of the same points level AND game system for 1v1, four
of one system for 2v2 - instead of picking a fixed `pool.json` cell. The seat is drawn too (generation 0 kept one
army on side A per pairing and side A scored 57.8%; a drawn seat removes that whether it is seat or army). GDF
never meets AoF in one game unless Chris says otherwise (a stop-and-ask: the lobby's "All" source allows it).
Fixed panels stay what benches and gates read.

**Held-out.** The six held-out pairings stay excluded. Added: three WHOLE lists per system that never
appear in training at all (`pool.json` `heldOutLists`: GDF 1k Elven Jesters, 2k Machine Cults, 2k Jackals; AoF 1k
Saurians, 2k Wood Elves, 2k Orcs), because with random
pairings "an unseen pairing of seen lists" stops being a hard test.

**Share.** AoF gets an explicit weight, 45% of games in the first wide generation (it starts from
zero), levels inside each system as generation 0 (2v2 at 25%, F5).

**Order.** After the D7 gate decision, whichever way it goes. Promoted: generation 1 is the promoted bot playing
the wide mix with exploration on (`mix-d-explore.json`'s numbers). Not promoted: the same mix played by the
incumbent ("generation 0b"), and the retrain reads generation 0 + 0b together - the variety is worth having
before another gate either way. About the same box time as generation 0 (two days for about 5k games).

**Bars.** Every new list plays a smoke game to a result with 0 faults before the run (both systems; the engine
has real gaps and AoF has had far fewer bot games than GDF). The retrain reports held-out scores per system. The
promotion gate gains AoF panels beside the GDF ones (cells picked with the held-out lists), same thresholds.

### 11.7 Forks (F1, F2, F4 RULED by Chris 2026-12-12: "I agree with all your recommendations"; F3 still a stop-and-ask; F5 defaulted)

*Rulings: F1 = plain C# forward pass. F2 = the net ranks the generator's candidates. F4 = `iters:128` for
generation 0. F5 carried no recommendation when asked, so the standing decision applies (D8: 2v2 stays at 25%
of self-play) until Chris says otherwise. F3 is presented with the encoder before any long run.*


- **F1 inference runtime:** plain C# forward pass (recommended) vs ONNX Runtime in the engine.
- **F2 action space:** the net ranks the generator's candidates (recommended) vs a net that proposes moves
  directly (destination heatmaps) - much larger build, loses the G3 guarantee, not proposed for D.
- **F3 schema v4:** the unit-token feature list and the per-decision record of 11.3 (stop-and-ask; it
  invalidates data if changed after the first long run). Presented with the encoder at D2.
- **F4 self-play effort:** `iters:64` per worker (about 6.5k games/day; 256 root visits a decision, thin over
  about 7 units x 4 edges) vs `iters:128` (half the games, policy targets twice as sharp). Recommended: 128
  for generation 0 unless the D1 sweep finds headroom; revisit per generation.
- **F6 hand prior as a net input (RULED 2026-12-13, Chris: "do whatever you think is best"):** both policy
  heads read the hand prior's log-probability for their own candidate, so the net learns a correction to the hand
  policy instead of replacing it. Measured on the partial generation 0 (#191 ledger, 2026-12-13): the played move
  picked 55% of the time with it, 32% without (hand prior alone 56%). Free at inference - both hand softmaxes are
  already computed in `TacticianActionSpace`. The `blend` knob of 11.5 stays (0 = today's Strategist exactly).
- **F5 2v2 share of self-play:** 25% of games is about half the compute. Keep (D8: 2v2 is first-class) or drop
  to 10-15% for generation 0.

---

## 12. Known risks (with mitigations)

- **R1 — Simulation stop/abandon** (B0): the top engineering unknown; mitigated by the timeboxed
  spike and, if needed, a minimal engine pause hook (stop-and-ask).
- **R2 — Clone throughput**: measured at B0 before any B commitment; optimization only on
  evidence.
- **R3 — CombatMath drift** as engine rules evolve: pin tests (6.3) run in the suite forever.
- **R4 — Unimplemented book rules** (~22% of instances): the agent plays the real engine, so it
  is *consistent*; but armies leaning on unimplemented rules are mispriced relative to their book
  intent. #168 (surface load diagnostics) helps humans notice; not this effort's problem to fix.
- **R5 — Reward hacking / self-play collapse** (C/D): small shaping terms, G2 replay reading,
  league play, promotion gates.
- **R6 — Benchmark overfitting** to the army pool: held-out pairs (C-gate) + occasional pool
  refresh (stop-and-ask).
- **R7 — ONNX Runtime on Linux**: expected trivial at these net sizes (CPU inference); verify in
  C3 before depending on it.
- **R8 — Unknown shared statics** beyond RNG breaking parallel games: P3's cross-talk determinism
  test; any hit is a P0.
- **R9 — GUI/timing coupling**: the Tactician thinks for seconds in GUI games; resolver `Resolve()`
  runs on the engine thread (not the render thread) so the window stays live, but verify the
  first time search runs under the GUI, and surface a "thinking..." indication (small app-side
  task when it comes up).

---

## 13. Replan checkpoints (mandatory)

1. **End of P:** confirm measured throughput and fault baseline support the B/C assumptions
   written here; adjust estimates.
2. **End of B:** re-detail Phase C with measured node costs and real benchmark states; review the
   macro-action vocabulary against observed play (with Chris).
3. **Start of D:** full replan from C's results; explicitly decide whether D is worth it versus
   polishing C. D as written is a direction, not a commitment.
4. **Any gate failed twice:** stop; present analysis + options + recommendation to Chris.

---

## 14. Amendment 2026-09-03 (Chris, signed off) - generalization axes, B then C, execution plan

Recorded per G10 at the start of the B+C campaign (`docs/tactician-bc-campaign.md` is the
execution plan; this section is the design delta).

- **Ladder order reaffirmed: B then C.** A "skip B, train a value net on A's greedy planner"
  option was evaluated and rejected (no true afterstate without B1; one-ply search cannot value
  sacrificial/anticipatory plays; search-free self-improvement loops are collapse-prone). The
  only C work pulled forward is the C1 exporter, to use idle compute during B's build.
- **G13 (new invariant). Scale and shape generalization.** From Phase B on, bots are built,
  benchmarked and trained across point levels {1k, 2k, 3k, 4k} and player shapes {1v1, 2v2}.
  Concretely: (a) no scoring or feature term carries an absolute (inches, points, wound counts)
  where a fraction or normalized quantity exists; (b) C1 features aggregate per SIDE (own side,
  allied, enemy sum, enemy max) so every shape has one input width; (c) B2's search uses a
  per-side reward vector with max^n backup (each acting player maximizes its own side), reducing
  bit-identically to two-player in 1v1; (d) search time budgets scale with root branching under a
  hard cap. 3v3 / 3v2 / FFA are NOT gated - one 4-player FFA no-fault smoke per gate only.
- **Gates gain panels.** B-gate and C-gate keep the 2k 1v1 main matrix for statistical power and
  add non-regression panels (1k, 3k, 4k, 2v2) at ~100 games/cell against A's measured baseline;
  C's held-out set is specific army pairs at EVERY point level plus one 2v2 cell (extends the
  6.1 rider) - never a whole point level or shape, since every level and shape is a deployment
  target the net must train on (corrected 2026-09-03, Chris's catch). The
  panel definitions live in the campaign doc, section 5, to keep this doc's gate text stable.
- **A-gate status.** Automated criteria passed (2026-07-26, 83.9 matrix / no cell < 50 / 0
  faults). Left formally open and carried, not dropped: hallway probe (built at the B-gate with
  the probe harness), A6 lobby profile picker, generalization panels for A (measured at campaign
  step 2, not gated retroactively).
- **Pre-authorized stop-and-asks:** a minimal pause/step hook at `DeterminePlayerTurnStage` if
  B0 needs it (pin-tested, solo untouched); lab-side team plumbing (`SlotSpec.Team`).
- **Branching:** all B+C work on `tactician-bc` (both repos); master merges only at L1 (B-gate)
  and L2 (C-gate), optionally L0 for the harness tooling.

---

## Appendix A — Macro-action vocabulary v2 (CONFIRMED by Chris 2026-07-09, with one edit: mid-game MoveToEmbark cut from M12 — see that entry. A3c is cleared to build this vocabulary.)

v1 was authored by the planning session; v2 folds in Chris's review (escort, kite, mass, fatigue
bait, block, move-to-cast, transport delivery). Two of those became generator-wide rules rather
than intents — see "Generator rules" below.

**Generator rules (apply to every intent):**

- **Diversity-preserving pruning.** The per-activation candidate cap ranks within and across
  intent families but must keep at least one feasible candidate per family, and must NEVER prune
  purely by immediate expected value. Sacrificial plays — a cheap unit charging a strong melee
  unit to eat its fatigue (protecting a more valuable later attacker), a throwaway line that just
  buys time — look terrible to one-step math and are exactly what search exists to discover. If
  a candidate is generated, search decides its worth; the generator only decides feasibility.
  (Origin: Chris's "fatigue bait" — not a movement intent, but a hard rule that the candidate
  survives to be searched. Requires fatigue state in CombatMath (A1) and in C1 features.)
- **Feasibility is explicit.** Every candidate states reachable / blocked / budget-clipped, so
  search never wastes rollouts on infeasible branches and G3 fallbacks are attributable.

**Movement intents** (per activation; Hold always present):

- **M1 Hold** — stay, optionally reform/re-face toward the dominant threat.
- **M2 AdvanceOnObjective(o)** — path toward objective *o* at advance budget (can still shoot).
- **M3 RushObjective(o)** — path toward *o* at rush budget (no shooting).
- **M4 EngageAtRange(e, band)** — position relative to enemy *e* at a chosen range band:
  *MaxRange* (own best weapon's reach), *HalfRange* (when the weapon profile rewards it), or
  *SafeShooting* (kite): inside own range but OUTSIDE e's threat envelope (e's move + weapon
  reach), so we shoot and e cannot answer even after moving. The kite band may move the unit
  *away* from e; that is the point.
- **M5 ChargeToContact(e)** — existing charge machinery, gap-targeted. Generated even when the
  immediate exchange is unfavorable (see diversity rule — fatigue bait, tarpits).
- **M6 FallBack** — away from the highest-threat enemies, maximizing survival while staying
  within objective-relevant distance if currently holding one.
- **M7 SeekCoverFrom(e)** — nearest position with cover against *e* within budget, biased toward
  the current strategic goal.
- **M8 Block(e, asset)** — form a barrier across enemy *e*'s shortest path toward *asset* (an
  objective or a friendly unit): enemies cannot move or shoot through our units, so a line stops
  an advance outright. Subsumes v1's speculative ScreenLane. Whether the blocker is a durable
  wall or a cheap speed bump is search's call, not the generator's. *Implementation note:*
  blocking wants a stretched line formation, not `PackGrid`'s tight block — the formation packer
  needs a line mode (new work, flag in A3a).
- **M9 Escort(ally)** — keep pace with a key friendly unit, interposing against its dominant
  threats (bodyguard for a caster, a transport, an objective-holder).
- **M10 Concentrate** — move toward the army's main friendly cluster / focal sector. This is the
  per-unit enabler of a "death ball": massing sacrifices map coverage to overwhelm one area, and
  is sometimes right, sometimes wrong — the generator only offers the option; search and (in C)
  the learned evaluator decide when concentration beats spreading. C1 features must include
  local force-concentration measures so this is learnable.
- **M11 MoveToCast(spell, target)** — position the caster within cast range (and, where required,
  line of sight) of an intended target — friendly buff recipients (e.g. Furious onto a
  high-attack melee unit, a defensive buff onto something vulnerable) or enemy targets for
  damage/debuffs. Also generated for cast-*assist* positioning (the 18" assist radius). The
  value is often anticipatory (cast lands this turn or next); search/eval judges it. *Verify
  during A5:* whether the Cast action permits movement in the same activation — if not, this
  intent is inherently a set-up move and only search can value it.
- **M12 DeliverCargo(transport)** — a transport routes to where its *cargo* wants to be (the
  cargo's own projected best goals: objectives, charge targets, range bands), including
  disembark timing. The transport's own position is subordinate to the cargo's plan.
  *Confirmed edit (Chris, 2026-07-09):* the inverse intent — mid-game **MoveToEmbark** — is CUT
  from the generator: post-deployment embarking is almost never useful in real play (seen once,
  and only because the transport flew). Deploy-time embark stays (deployment intents). Revival
  condition if it ever returns: gate it on the transport's mobility meaningfully exceeding the
  cargo's (e.g. Flying), never as a universal candidate.

- **M13 SideStep** (#359, 2026-08) - perpendicular Advance-budget steps off the advance lane of an
  unactivated friendly. Recorded here after the fact; see `MacroActionGenerator`.
- **M14 Contest(o)** (#191 step 10 P4, added 2026-09-06 with Chris's go-ahead after the B-gate's
  Orks failure analysis) - *sliver denial*: move so ONE model ends inside the 3" seizure radius of
  a marker our side does not own (enemy-held, neutral or contested) while the rest of the unit
  strings back along the route at the widest cohesion gap, i.e. the mass ends as far from the
  marker as the 1"/9" rules allow (with a short route the tail extends behind the start). Under
  the neutral rule one body is a full deny/seize; M2/M3 path the centroid onto the marker, a human
  parks a toe and keeps the squad out of the holder's charge arc or spread toward the next marker.
  Generated at both budgets in one family (Advance keeps the unit shooting, Rush reaches farther);
  not offered where a model already touches the marker (Hold covers it). Feasibility is graded by
  the lead model's achieved base-edge distance, never the centroid. Alongside it the planner's
  objective delta and the leaf evaluator measure "on the marker" on END positions (the reconcile
  rule) instead of the centroid stand-in, and the evaluator's contested and approach terms became
  contest STRENGTH (value share inside the contest zone) and per-marker OPEN approach
  (`MarkerTerms`).

**Deployment intents:** zone-constrained analogues of M2/M4/M7/M10, plus reserve declarations
(Ambush/Scout timing: simple round/threat heuristics in A5).

**Casting intents:** (spell x valid target) enumeration; assist contribute/decline by expected
value; M11 supplies the positioning half.

With twelve intent families the raw candidate count can exceed the old ~12 cap; the cap becomes
a ranking budget governed by the diversity rule above (at least one candidate per feasible
family survives). Tune the budget empirically at A3c/B2 and record the choice.

---

## Appendix B — vocabulary

- **Composite activation decision**: the tuple (unit to activate, action, macro-action, primary
  target) treated as one search edge, because engine state is only resumable at activation
  boundaries.
- **Gate**: the benchmark + probe + human-play criteria a phase must pass before the next starts.
- **Pin test**: a test asserting a refactor/approximation matches existing behavior exactly (or
  within stated tolerance).
- **Probe**: a hand-authored scenario with a known-best decision, scored automatically (6.2).
- **Solo rules**: the existing heuristic bot (`Ai/AiResolverRegistryFactory`), permanent baseline.
