# 487 — Search edge values differ between processes on the same seed

**Status**: todo
**Related**: #191 (Phase D, where it was found), #474 (fixed-effort benching relies on `iters:N` being exact), #209

## Goal
Two runs of the same game seed at `iters:N`, in two processes, report the same root statistics: the same visits
AND the same backed-up value on every root edge. Done = the cause is traced, fixed or documented as inherent, and a
test compares two PROCESSES (today's reproducibility tests compare two searches inside one process, which pass).

## Notes

**2026-12-13 - filed.** Found 2026-12-12 while checking the schema v4 exporter (#191 ledger, 2026-12-12 evening;
`docs/tactician-c1-schema.md` sec 8.5). Same binary, same seeds, three games (1k, 3k, 2v2) at `iters:8`:
- Identical across two runs: the v3 rows, the unit / objective tokens, every candidate and its hand prior, and the
  edge the search played.
- NOT identical: each root edge's `Value` and the `RootValue`. First decision of one game: 0.4908 / 0.4959 / 0.5436
  in one process against 0.6749 / 0.6435 / 0.6847 in the other, with equal visit counts. Reproduced sequentially
  on an idle box, so it is not load. Under load a few edge VISIT counts differed too.
- So the leaf values of simulated lines differ from process to process, although `iters:N` is documented as
  deterministic (`UctSearch` type doc, `SearchBudgets`) and `UctSearchTests` pins exact reproducibility inside
  one process.

**Suspects, none traced:** anything ordered by per-process identity that a simulated line's dice or choices can
depend on - the #209 weapon-order `ConcurrentDictionary`, GUID-ordered collections (fresh GUIDs per process),
`HashCode.Combine` / string hash randomization, enumeration order of a `HashSet` or `Dictionary` keyed by a
reference type. Also unexamined: `StrategistActivationResolver` passes the same `UctOptions.RootSeed` (0 in the
lab) to every search of a game, so worker seeds do not vary by activation - not this bug, but adjacent.

**Why it matters:** (1) #474's fixed-effort benches assume a seed replays; if only values drift the played move
usually survives, but a close decision can flip, and with it the rest of the game. (2) Phase D records `Value` and
`RootValue` as training signals; they carry process noise (the policy targets, visit shares, are barely affected).

**First step:** run one search on one saved boundary in two processes with the simulation trace on and diff the
first simulated line that diverges.

## Decisions

## Outcome
