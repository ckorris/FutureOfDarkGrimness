# C1 self-play data schema (campaign step 4; v3 since 2026-09-06)

Authored 2026-09-03 (Opus, per the campaign doc's "the feature schema is a lock-in, so it gets an
Opus review before the first long run"). Implementation is Sonnet work; this file is the spec, and
it exists because regenerating days of data costs box-days. Design authority for the WHY:
`docs/ai-agent-plan.md` sec 10 (C1) plus invariant **G13** (scale/shape generalization).

**Status: built and generating. Current schema v3** (2026-09-06, #191 step 11 sign-off S1; v1 record
2026-09-03, v2 2026-09-05 - both change records are kept below). Changing this schema after a long
generation run is a stop-and-ask, every time: it invalidates data that costs box-days to replace.

---

## 0. The three rules everything below obeys

1. **No absolutes.** No raw inches, points, wound counts or unit counts as a feature. Every value
   is a fraction, a share, or normalized by a scale reference. This is G13(a), and it is what lets
   one net read a 1k skirmish and a 4k battle.
2. **Per-SIDE aggregation, fixed width.** Features are computed for four blocks - SELF, ALLY,
   ENEMY_SUM, ENEMY_MAX - so a 1v1 and a 2v2 produce the SAME vector width (ALLY is zeros in 1v1).
   This is G13(b) and it is why 3v3 or FFA would also fit later without a schema change.
3. **Cheap.** The encoder runs at every activation boundary: ~190 (1k) to ~690 (2v2) times per
   game, across hundreds of thousands of games. Budget: **< 5ms per call**. Anything needing a
   CombatMath sweep per unit is out of v1 (see sec 4).

---

## 1. Row identity and labels

One row per activation boundary, from the ACTING player's perspective.

| Field | Meaning |
|---|---|
| `game_id` | Per-game id, joins rows to their outcome. **v3:** derived from the game seed (SHA-256, first 16 bytes), not random - see the v3 record in sec 3 |
| `boundary` | 0-based index of this activation boundary within the game |
| `round` | `GameProgressData.RoundCount` |
| `acting_slot` | slot ID of the player about to activate (never the PlayerID GUID - #193's rule) |

Labels are joined **at game end** (rows buffer in memory per game; ~700 rows x ~120 floats is
about 1MB, so this is free):

| Label | Definition |
|---|---|
| `result` | 1.0 win / 0.5 tie / 0.0 loss, for the ACTING player's SIDE (team, not player - #257) |
| `obj_diff_norm` | (own side's final objectives - best enemy side's) / objective count, in [-1, 1] |
| `rounds_played` | for filtering short/faulted games |

Faulted, disconnected and watchdog-killed games are **discarded entirely**, not labelled - a
game that did not reach victory calculation has no ground truth.

**Decision taken at this boundary (added 2026-09-03, sign-off item).** A row records the STATE
before the decision; without also recording WHAT was then decided, the data supports a value net
only, and a v2 policy head (or a behavior-cloning warm start for B's tree policy) would need a
regeneration run. Three cheap fields, captured when the boundary's decision resolves and
written with the row:

| Field | Meaning |
|---|---|
| `chosen_unit` | index of the activated unit in the acting player's roster order (never a GUID) |
| `chosen_action` | the Choose Action reply string (`ChooseActionStage` constants or a rule-offer name); empty if the activation backed out |
| `hand_value` | **v3 (2026-09-06).** The shipping `HandWeightedEvaluator`'s value for the ACTING side at this boundary, in [0,1]. The offline baseline step 13 must beat; never an input feature |
| `chosen_macro` | the Tactician's winning macro-action label, or empty for non-planning profiles (labels are the generator's `intent=...` rationale strings; `intent=Contest` joined the vocabulary 2026-09-06, #191 step 10 P4 - rows from before that date simply never carry it) |

Capturing `chosen_action` is trivially reliable once step 5a's typed `ChooseActionRequest`
exists (the exporter wraps one request type instead of sniffing a prompt); until then the
exporter keys on the same `"Choose Action"` instructions the AI resolvers do.

---

## 2. Global scalars (7)

| Feature | Definition | Why not an absolute |
|---|---|---|
| `round_frac` | round / `NUMBER_OF_ROUNDS` | |
| `rounds_left_frac` | (total - round) / total | the single most decision-relevant clock |
| `objective_count_norm` | objectives / 5 | D3+2 gives 3..5, so this varies per game |
| `players_per_side_norm` | players on the acting side / 4 | tells the net the SHAPE (1v1 vs 2v2) |
| `points_norm` | min(1, total game points / 4000) | *Deliberate exception:* game SIZE is real context (1k plays differently from 4k), and it is admitted as ONE normalized scalar precisely so every other feature can stay scale-free. Without it the net cannot tell a small game from a big one at all. |
| `activation_frac` | boundary / expected boundaries this round | where in the round we are |
| `acting_side_is_first` | 1 if the acting side moved first this round | alternation matters |

## 3. Per-side block (18 features x 4 blocks = 72 since v3; v2 16x4=64, v1 15x4=60)

Computed for SELF (the acting player), ALLY (sum over allied players, zeros in 1v1), ENEMY_SUM
(sum over all opposing players), ENEMY_MAX (per-feature max over opposing players - "the
strongest single opponent", which is what a max^n backup cares about).

| Feature | Definition | Source |
|---|---|---|
| `health_frac` | current wounds / max wounds over living models | `ModelData` max wounds is set at creation (Tough), so this needs NO history |
| `value_share` | this side's living `UnitValue` / all sides' living `UnitValue` | `TacticalAnalysis.UnitValue` |
| `units_alive_frac` | living units / all units ever (UnitBindings is append-only, so the denominator is the starting roster for free) | |
| `ranged_share` | this side's `RangedOutputWounds` / all sides' | `TacticalAnalysis.RangedOutputWounds` |
| `melee_share` | same for melee output | derived the same way |
| `activations_left_frac` | unactivated / living units | `Progress`/`UnactivatedUnits` |
| `obj_held_share` | projected-owned objectives / objective count | `TacticalAnalysis.ProjectObjectives` (per SIDE, #297) |
| `obj_contested_share` | objectives with this side in range but not owned | same call |
| `mean_obj_dist_norm` | mean over living units of min base-edge distance to any objective, / table diagonal | `MinBaseEdgeDistanceToPoint` |
| `min_obj_dist_norm` | the closest unit's normalized distance | who can contest soonest |
| `mobility_norm` | mean `AdvanceDistance` / table width | `TacticalAnalysis.AdvanceDistance` |
| `threat_coverage` | fraction of enemy living units inside this side's threat range | `ThreatRangeAgainst` |
| `reserve_frac` | off-table units (reserve/embarked) / living units | `ReserveRules` / tokens |
| `seizer_frac` | units that `CanSeizeObjectives` / living units | aircraft cannot seize, so this is not the same as unit count |
| `activation_share` | this side's living units / all sides' living units (added 2026-09-03, sign-off item) | the activation-economy asymmetry: a share, so still no absolutes. See the Titan Lords note below |
| `obj_held_threatened_share` | **v2 (2026-09-05).** Of this side's projected-held markers, the share an opposing unit can still reach this round: its cheap threat reach + the 3" seizure radius covers the marker point (so it can contest it or hit the holder). Last round: only UNACTIVATED enemies count (an activated one never acts again); earlier rounds: any living enemy in reach (it acts again next round) | same reach as `threat_coverage`, for the opposing units |

**Titan Lords note (Chris, 2026-09-03).** Titan Lords are the schema's stress test: at 3k the list is
SIX single-model high-Tough units against an opponent's fifteen to twenty-five. Two things follow.
(1) Unit count and wound pool diverge maximally, which is exactly why `health_frac` (wounds) and
`value_share` (points) are both present and `units_alive_frac` is not trusted alone. (2) The
number of activations a side has RELATIVE to its opponent is a real tactical quantity (who runs out
of moves first, who gets to react) that no per-side fraction captures - hence `activation_share`.
The step 2 baseline's weakest cell (79%) was the only one containing Titan Lords; a 1v1 Titan cell
was added to the 3k panel the same day, and the mix for generation must include it so the net sees
single-model armies, not only hordes.

| `obj_contest_strength` | **v3 (2026-09-06).** For every marker this side is in range of but does not own, its share of the unit VALUE both sides have within the contest zone (seizure radius + 3"), summed and divided by the objective count. A contest we out-mass is nearly a held marker; a toe-hold under a horde is nearly nothing | `MarkerTerms.Compute` |
| `obj_open_approach` | **v3 (2026-09-06).** For every marker this side does not own, 1 - (nearest eligible unit's base-edge distance beyond the seizure radius) / 24", averaged over those markers. A slope from two rush moves out, per marker; holding everything reads as 1 (nothing left to approach) | same call |

**Vector width v3: 7 + 72 = 79 floats** (18 per block; v2 was 71 with 16, v1 67 with 15).

**v3 change record (2026-09-06, #191 step 11 C replan, Chris's sign-off S1).** The step-11 replan found
the shipping leaf evaluator reads v2's block PLUS two `MarkerTerms` quantities that no exported row
carried - the very terms P4 added, which moved the Orks cells from 26.4% to 44.4%. A net trained on v2
rows would be blind to them, and would be graded against an evaluator that can see more than it can.
So v3 adds both as per-side features, and the parity is **structural**: `HandWeightedEvaluator` now
reads indices 16/17 out of the encoder block instead of computing the terms itself, so the two cannot
drift (test: `PositionEncoderTests.MarkerTerms_AreExposedAtIndices16And17`). The rule this sets, for
every later schema bump: *the net must see everything the hand evaluator sees.*

**Also v3: `hand_value` per row** (sec 1's table). Not a feature - the acting side's value under the
shipping `HandWeightedEvaluator` at that boundary, logged so step 13 can ask the only question that
matters before any bench time is spent: *does the net predict the outcome better than the evaluator it
would replace, on the same held-out rows?* Without it that comparison needs a re-scoring pass over the
data with a pinned evaluator build, which is exactly the kind of thing that rots.

**Also v3: `game_id` is derived from the game seed** (SHA-256 of the seed, first 16 bytes) rather than
`Guid.NewGuid()`. Check 5 below asks for byte-identical output on a fixed seed; with a random id per
game that could never be checked literally (it was verified by hand, keyed on seed+boundary, and passed).
Seeds never repeat inside an output directory, so ids stay unique where it matters.

*Data consequence, same shape as v2's:* files written before 2026-09-06 are v1 (67, `schema=1`) or v2
(71, `schema=2`) and stay valid data at their own schema; v3 files are 79 wide with `schema=3`. The new
columns are NOT recomputable from an old row (they need the board). Self-play restarted into
`FdgLab/data/2026-09-06-v3` at seed base 300000; no directory mixes schemas. The 2026-09-05-v2 run
(33.4k games) and the 2026-09-03 v1 run (86k games) are kept.

**Vector width v2 (superseded): 7 + 64 = 71 floats** (16 per block since `obj_held_threatened_share`, 2026-09-05; v1 was 67 with 15 per block).

**v2 change record (2026-09-05, #191 step 10, Chris's sign-off).** The B-gate failure analysis found the
hand evaluator treated material as fungible - a unit 6" from your held marker counted the same as one
40" away - and Chris's review made the round-4 case explicit: unactivated enemy material off the
markers still matters because it can move onto one or kill the holder. `obj_held_threatened_share`
is that quantity; B's evaluator counts a threatened held marker as half held, and C's net gets the
same feature. **Data consequence:** every self-play file written before this change is v1 (67
wide, `schema=1` in its header); files written after are v2 (71 wide, `schema=2`). The v1 files stay
valid v1 data. Step 12/13's loader must either train on v2 only, or widen v1 rows with the 4 new
columns imputed (they are NOT recomputable from a row - the feature needs the board). The
2026-09-03 self-play run (~85k games at v1) resumes into a NEW output directory with a seed base
past its last batch, so no directory mixes schemas. (The plan sketched "~200"; that was a guess before the
primitives existed. Smaller is better here - every feature is one we can defend, and a wider
vector is easy to add at v2 while a regenerated dataset is not.)

## 4. Deliberately deferred to v2 (recorded, not dropped - CLAUDE.md's "never silently cut scope")

- **Firepower vs defense bands 2+..6+.** The plan names this as the thing that makes features
  army-agnostic, and it is the strongest candidate for v2. It is OUT of v1 purely on cost: it
  needs a `CombatMath.EstimateShooting` sweep against five synthetic defenders per unit per
  boundary, which is the planner's hot path, not a 5ms budget. `ranged_share`/`melee_share` are
  the cheap stand-ins. Revisit with a measurement, not a guess (G6).
- **Fatigue state**, which Appendix A's diversity rule explicitly says C1 features must carry.
  Cheap to add; deferred only because the fatigue token's read path wants checking first.
- **Local force concentration** (M10's learnable signal). Needs a clustering pass; measure first.

## 5. Per-unit entity table (logged from day one, SAMPLED)

v2 may want per-unit vectors with attention/DeepSets pooling, and the campaign doc's rule is to
log it now so v2 never needs a regeneration run. But a full entity table is ~50 units x ~15
features x ~700 boundaries per game - two orders of magnitude more data than the global vector.

**Decision: log entity tables for a 5% sample of GAMES (whole games, not scattered boundaries),
recorded as `entity_sample_rate` in the file header.** Whole games because a v2 trainer needs
complete trajectories, and 5% of a multi-day run is still tens of thousands of games.

Per-unit features (all normalized the same way): value share of own side, health frac, alive,
activated, in reserve, can seize, mobility norm, ranged share, melee share, normalized distance
to nearest objective, normalized distance to nearest enemy, threat-coverage frac, is-caster,
owning block (SELF/ALLY/ENEMY one-hot).

## 5b. Boundary subsampling (added 2026-09-03 from step 2's throughput data)

Measured throughput at DOP 16, today's engine: 3.4 games/s (1k mirror), 1.6 (3k vs solo), 0.8
(3k/4k mirror), 0.5 (2v2). A mixed generation run therefore averages roughly **1 game/s, so about
85k games/day and ~340k over a four-day window** - at 190-690 boundaries per game that is well
over 100M rows, or tens of GB gzipped. Disk is not the binding constraint (421GB free), but
training on it would be.

**Decision: write 1 row in 4 boundaries (`boundary_sample_rate`, uniform, recorded in the
header).** Rows from one game share a single outcome label and are highly correlated, so the
700th row of a game is worth far less than the 1st row of a NEW game - subsampling within games
while maximising game count is the right trade. Uniform (not head- or tail-biased) so early,
middle and late game phases stay equally represented. Yields ~25M rows over the window, which is
ample for a 67-feature model and still leaves headroom to lower the rate if v2 wants more.

The rate is a header field, not a constant, so a later run can change it without a schema bump.

## 6. File format and provenance

Gzipped JSONL, one file per 200 completed games, under `FdgLab/data/<UTC date>/`.

Header record (first line of every file), per G9 - training data provenance is per file:

```
schema=1, engine_commit, superproject_commit, created_utc, profile_a, profile_b,
seed_range, shape, points_level, army_a, army_b, held_out (bool), entity_sample_rate,
boundary_sample_rate, encoder_ms_mean
```

Per-game provenance is a `game` record per completed game (the header can only describe a batch's
first game, since a mix samples per game): `game_id, seed, points_level, shape, army_a, army_b,
profile_a, profile_b, outcome, rounds_played`, plus since 2026-09-06 (#191 step 12b, additive -
older files read as the defaults) `search_budget` (`none` for A-play, else the mix entry's budget
name: `benchmark` / `interactive`) and `evaluator` (`hand`, or the `--evaluator` weights file). The
loader carries both into the parquet as columns so B-play rows can be weighted or split apart.

`held_out` is stamped from `FdgLab/armies/pool.json`'s `heldOut` list so a held-out pairing can
never silently enter training even if the mix config is wrong - the exporter refuses to write a
row whose pairing is held out, rather than relying on the sampler to have excluded it.

## 7. Verification before any long run (non-negotiable)

The campaign doc's step 4 gate, made concrete. A 10-minute sample must show:

1. Row count per game == that game's activation-boundary count (no dropped or double rows).
2. Every feature within its declared range - fractions in [0,1], `obj_diff_norm` in [-1,1] -
   asserted per column, not eyeballed.
3. Label balance sane (roughly the bench's win/tie rate for that matchup, not 100% one class).
4. Held-out pairings absent from the sample.
5. Byte-identical output for a fixed seed (the encoder must not itself be a source of
   nondeterminism - it reads state, it must never roll).
6. `encoder_ms_mean` under the 5ms budget; if not, cut features before generating, not after.

A silent encoder bug is the single most expensive failure mode available here: it wastes the
whole unattended window and is invisible until training. Hence 1-6 run BEFORE the long launch,
and the driver re-runs check 6 periodically as a canary.

---

## 8. Schema v4 - per-unit tokens and search decisions (Phase D, 2026-12-12) - SIGNED OFF by Chris 2026-12-12 with the rule-effect encoding of 8.2

Phase D trains a policy net and a value net on per-unit inputs (plan sec 11, decisions D12/D13). v4 ADDS two
line kinds to the same files; v3 `row` lines are written exactly as before (same sampling, same 79 floats), so
the incumbent net stays measurable on new data. Engine: `Ai/Tactician/Learning/TokenEncoder.cs`
(`SchemaVersion = 4`); the header gains `DecisionSchema`, the four widths and `TokenMsMean`.

**Changing any list below after the first long run invalidates that run's data (stop-and-ask).**

**Coordinates** are table fractions in the table's own frame (x / 72, z / 48). The encoder does not turn the
board to face the acting player (the table state does not record who deployed where); training mirrors rows on
both axes instead. Relation (self / ally / enemy) is always from the acting player's side.

### 8.1 `decision` line - one per SEARCHED activation, never subsampled

Identity and labels as a v3 row (`GameId`, `Boundary`, `Round`, `ActingSlot`, `Features` = the 79 v3 floats,
used as the net's global token, `HandValue`, `Result`, `ObjDiffNorm`, `RoundsPlayed`), plus `Decision`:

| Field | Meaning |
|---|---|
| `Units` | one 328-float row per LIVING unit of every player (8.2), army then roster order, state BEFORE the decision |
| `Objectives` | one 8-float row per objective (8.3) |
| `Branches` | the search's root, one entry per activatable unit in the hand policy's prior order: `Token` (row in `Units`), `Prior` (hand level-1 prior), `Visits`, `Edges` |
| `Edges` | every candidate enumerated under that unit, opened or not: `F` (34 floats, 8.4), `TE` / `TO` / `TA` (target enemy row, objective row, ally row; -1 = none), `Prior` (hand level-2 prior), `Visits`, `Value` (mean backed-up value for the acting side), `Closed`. Empty when the search never widened to this unit |
| `ChosenBranch`, `ChosenEdge` | the edge the search played (indices into `Branches` / its `Edges`) |
| `RootValue` | visit-weighted mean value at the root, acting side |
| `Iterations` | total search iterations across workers |
| `Explored` | (added 2026-12-13, additive; absent = false) true when the played edge was SAMPLED from the visits by self-play exploration (plan 11.3): `ChosenBranch` / `ChosenEdge` are then what was played, not the most-visited edge. `Prior` stays the clean hand prior either way |

Targets: unit head = `Visits` share over `Branches`; move head = `Visits` share over a branch's `Edges`;
value = `Result` (and `ObjDiffNorm`), with `RootValue` as an auxiliary. A row exists only where a search ran
and did not fall back to the A policy.

### 8.2 Unit row (328 floats)

| Index | Feature |
|---|---|
| 0-2 | relation one-hot: self, ally, enemy |
| 3-4 | centroid x, z (0.5, 0.5 when off the table) |
| 5-7 | on table, in reserve, embarked |
| 8-12 | activated this round, Shaken, Fatigued, moved this round (#480 D19), was in melee this round |
| 13-14 | models alive / models, wounds remaining / max |
| 15-17 | wounds share of own side, value share of own side, value share of the whole game |
| 18-20 | chance to hit (from Quality), chance to save at AP 0 (from Defense), wounds per model / 12 |
| 21-22 | advance distance / 72, charge budget / 72 (0 when it cannot fight in melee) |
| 23-26 | longest weapon range / 72, ranged output share, melee output share, best AP / 4 |
| 27 | can seize objectives |
| 28-30 | distance to nearest objective / diagonal, distance to nearest enemy / diagonal, share of on-table enemies inside its threat reach |
| 31-35 | caster (name match, as v1's entity row), transport, has a joined hero, at half strength, can fight in melee |
| 36-38 | centroid inside Cover / Dangerous / Difficult terrain |
| 39 | living models / 20 - the one absolute (a count; seizing, contesting and melee mass turn on it) |
| 40-135 | what the unit's rules DO: one slot per engine `Effect` type (`RuleEffectVocabulary`, 84 listed of 96 slots), set when any of its own rules - or a rule it currently HOLDS through a RuleGrant token (aura, spell buff) - has an effect of that type |
| 136-231 | the same 96 slots for the rules on its living models' weapons |
| 232-295 | unit rule NAME buckets: stable hash (FNV-1a, lower-cased name, argument stripped) into 64; held rules included |
| 296-327 | weapon rule name buckets, the same hash into 32 |

*Why effects and not just names (Chris, 2026-12-12: "I only see a little bit about special rules").* The first
cut had 24 + 12 name buckets and nothing else; the 32 shipped armies alone carry 219 distinct rule names, so
each slot was shared by 3 to 18 unrelated rules. A rule is data (hooks, conditions, effects from a fixed
vocabulary), so the row now says what a unit's rules do, which also reads correctly for a rule no training
game contained. The effect slot order is FROZEN and append-only (`RuleEffectVocabularyTests` fails on an
unlisted type; slot 95 catches one until it is appended). Still not captured: magnitudes ("+1" vs "+2",
Tough(3) vs Tough(6) beyond the wounds-per-model stat) and conditions ("when charging", "within 6 inches") -
that needs each rule as its own small structure, a later schema.

No army id, unit name or roster index is a feature. The name buckets are not identity either: two armies that
share a rule share its bucket.

### 8.3 Objective row (8) and `terrain` line

Objective: x, z; owner one-hot self / ally / enemy / nobody; a friendly seizing unit in range; an enemy one.
`terrain`: ONE line per game (`GameId`, `Pieces`), one 10-float row per piece: bounding-box centre x, z and
half extents x, z (table fractions), then Cover, Impassible, Difficult, Dangerous, Blocking, Elevated.

### 8.4 Candidate row (34 floats)

| Index | Feature |
|---|---|
| 0-15 | macro intent one-hot M1-M15 in `EMacroIntent` order; 15 = no macro (Cast, Disembark) |
| 16-21 | action: Hold, Advance, Rush, Charge, Cast, other rule action |
| 22-25 | feasibility: Reachable, BudgetClipped, Blocked, none |
| 26-29 | range band: MaxRange, HalfRange, SafeShooting, none |
| 30-33 | projected centroid x, z; has-centroid flag; centroid displacement / diagonal |

### 8.5 Measured (smoke, 2026-12-12, 3 games at `iters:8`: 1k, 3k, 2v2)

173 decisions against 45 sampled v3 rows; token encoder 0.59 ms a call (v3 encoder 0.68 ms); about 1.5 KB a
decision compressed; 0 faults; every branch joined to a unit row and every decision has its chosen edge. 4,572
candidates recorded, 477 of them visited (at 8 iterations a worker). Rule effects on real armies: 27 distinct
unit-effect slots and 16 weapon-effect slots in use across 3,014 unit rows, 7.7 slots lit per unit on average,
no hit on the unlisted slot.

*Checks (sec 7 style), same three seeds:* v3 `row` and `game` lines are IDENTICAL to the pre-change binary's
(45 rows). Token tables, candidates, priors and the chosen edge are identical across two runs of the new
binary. **The search's own statistics are not:** edge `Value` and `RootValue` differ between two processes on
the same seed (first decision of a game: 0.49 against 0.67 on every edge, visits equal), and a few edge visit
counts differ under load. That is the search, not the exporter - the leaf values of simulated lines differ
from process to process although `iters:N` is documented as deterministic. Open finding, see the #191 ledger
(2026-12-12); it does not move the policy targets much (visit shares) but `Value` / `RootValue` are noisy.

### 8.6 Not in v4 (recorded, not dropped)

Per-model positions and unit facing; per-weapon rows (a unit's weapons are summarized as reach, output shares,
best AP and rule buckets); spell lists and spell tokens; line-of-sight facts between unit pairs; a turn-the-
board canonical frame; non-root search statistics. Each is a candidate for a later schema once generation 0
shows what the net is short of.
