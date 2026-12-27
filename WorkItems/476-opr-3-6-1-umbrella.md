# 476 — OPR 3.6.1 hotfix upgrade (umbrella)

**Status**: in-progress
**Related**: #477-#484, `docs/opr-3.6.1-upgrade-plan.md`, predecessor #415

## Goal
The game implements OPR v3.6.1 (published 2026-11-26): rules, 88 re-baked books, derived data, AI parity,
released as v0.4.2 (OPR 3.6.1). Done when #484's exit criteria are green, `feature/opr-3.6.1` is merged to
master in both repos (engine first), and Chris has tagged the release.

## Notes

- 2026-11-28: Intake done by four read-only agents (patch notes + core-rules diff, 90-book snapshot + deep
  diff, repo version inventory, engine anchor survey). Reference data is off-repo in
  `~/Projects/GDF Armies/Rules 3.6.1/` and the two `opr-json-snapshots-3.6.1/` folders. Plan written; Chris
  ruled D1-D8 (D4 amended: free extra moves count as moving). Local master pushed (engine `43a21d2c`,
  superproject `b0ea325`), #476-#484 reserved on master, branch `feature/opr-3.6.1` created in both repos.

## Decisions

- D1-D8: plan section 5 (Chris, 2026-11-28).
- Order 477 -> 479 -> 478 -> 480 -> 481 -> 482 -> 483 -> 484, one implementation agent in the tree at a time:
  the three rule items edit the same supplement files.

## Outcome
