# 462 — FdgLab/armies twins are stale copies of the curated 2k lists

**Status**: done
**Related**: #440 (rebuilt both sets on 2026-10-31), #191 (Tactician lab)

## Goal

`FdgLab/armies/*.fdgarmy` (8 files) duplicates eight of the `armies/GDF/2k - *.fdgarmy` lists. #440 rebuilt both
sets identically; the 2026-11-01 hand-curation of the shipped lists (legal under the 3.6 force-org caps, filled to
bracket, loadouts redesigned) touched only `armies/`, so the lab twins are now the pre-curation 3.6 conversions.
`FdgLab/armies/pool.json` already points at `armies/GDF/...` paths, so decide: delete the twins (and anything in
`FdgLab/Armies.cs` / `GameSpec.cs` that names them), or re-sync them from `armies/GDF` and say in `FdgLab` which
copy is canonical. Recommendation: delete; one source of truth, and the lab reads the shipped folder anyway.
Re-run a short self-play/benchmark pool afterwards so any Tactician baseline that quoted the old lists is re-dated.

## Notes

- 2026-11-28: done - the twins are deleted. **The filing note was wrong about `pool.json`:** it read the lab's
  own copies for every 2k cell (60 paths: both 2k held-out pairings, `points-2k`, `budget-probe`, `shape-2v2`,
  `shape-2v2-2k`); only the 1k/3k/4k cells already pointed at `armies/GDF`. Also naming the twins: the
  `smoke --ffa` and `b0` default armies, `tools/c4-slice.sh`, `tools/tune_weights.py`, and the documented main
  matrix `bench --pool FdgLab/armies` (a directory scan - `armies/GDF` holds 1k/3k lists and a ninth 2k one, so
  the directory form could not simply be repointed). All moved to `armies/GDF/2k - <Faction> - <Archetype>.fdgarmy`.
  `FdgLab/Armies.cs` and `GameSpec.cs` name no files. Reports under `FdgLab/reports/` and older work-item notes
  still quote the old paths; they are history and stay as written.
  - Verified on the shipped lists (Release lab, engine `c787c07`): `bench --pool main-2k --triangle --games 2`
    = 72 games, 0 faults, 0 timeouts, outcome hash `BDD0467412098AF9` (Tactician mirror, seeds from 1000);
    `bench --panel points-2k` and `--panel shape-2v2-2k` at 1 game/cell = 8 games each, 0 faults;
    `smoke --ffa` on its defaults completes; an unknown pool name exits 2 listing the known ones.
  - **Baselines:** every 2k figure recorded before 2026-11-01 (the 83.9 main matrix, step 10's 70.1 vs A, the
    P4/C4 slices) was played on the pre-curation lists and is not comparable to a run from here on. No full
    re-baseline was run - that is a campaign-sized job (#191), not this cleanup.

- 2026-11-01: filed during the curation session. `FdgLab/armies/pool.json` references only `armies/GDF/...`;
  whether `FdgLab/Armies.cs` or any report under `FdgLab/reports/` names the twins directly is unchecked.

## Decisions

- **Delete, not re-sync** (the ticket's recommendation). A second copy can only drift again, and the lab
  already read `armies/GDF` for every other point level.
- **`bench --pool` takes a name as well as a directory.** `pool.json` gained `"pools": { "main-2k": [...] }`,
  the eight lists in the old directory's order, so the main matrix keeps its exact cell set
  (`bench --pool main-2k`) without a folder that exists only to hold eight files. A directory still works.
- **Held-out identity is by path.** The two 2k held-out pairings were renamed with everything else, so new
  self-play data is stamped correctly; data generated earlier carries the old paths in its records.

## Outcome

Closed 2026-11-28. The eight `FdgLab/armies/*.fdgarmy` twins are deleted; `pool.json`, the lab's default armies
and both tools scripts read the shipped `armies/GDF` 2k lists, and `bench --pool main-2k` is the main matrix.
Short pool run green on the curated lists. Deferred: re-measuring the Tactician 2k baselines on them (#191).
