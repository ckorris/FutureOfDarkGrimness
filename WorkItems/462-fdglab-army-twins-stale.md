# 462 — FdgLab/armies twins are stale copies of the curated 2k lists

**Status**: todo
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

- 2026-11-13: **the twins are live, and #474 benchmarked on them.** Correction to the note below: `pool.json`'s
  2k entries (heldOut, the 2v2-2k cell, `points-2k`) name `FdgLab/armies/...` 61 times; only the other levels
  read `armies/GDF`. `bench --pool FdgLab/armies` reads the folder itself, and `B0Spike.cs` defaults to two of
  the files. So every 2k pool figure in #474 (2026-11-12/13) is on the pre-curation conversions.
  Sizes, entries / models / points - twin vs curated: Alien Hives 9/56/1900 vs 10/67/1995; Battle Brothers
  7/17/1990 vs 8/22/2000; Dark Elf Raiders 9/36/2000 vs 9/36/2000; Dwarf Guilds 11/45/1990 vs 13/49/1990; High
  Elf Fleets 8/29/1955 vs 10/29/2000; HDF 8/17/1910 vs 9/20/2000; Orks 10/54/1975 vs 9/59/2000; Robot Legions
  9/30/1920 vs 10/33/2000.
  **Chris (2026-11-13) wants to go through the eight lists by hand again** - all close to 2k and each one making
  sense - before they are the benchmark pool. Asked for as a new ticket; folded in here because the curated
  `armies/GDF` set already meets the points half and this item already owns the re-sync. Order: Chris's review
  of `armies/GDF/2k - *`, then delete or re-sync the twins, then re-date the pool baselines. Not before #474's
  gate unless Chris says so (it resets every #474 number).
  Also in `armies/GDF`, untracked: `2k - High Elf Fleets.fdgarmy` (8 entries / 45 models / 2000), a second High
  Elf list beside the Caster-Heavy one - Chris's file, left alone.
- 2026-11-01: filed during the curation session. `FdgLab/armies/pool.json` references only `armies/GDF/...`;
  whether `FdgLab/Armies.cs` or any report under `FdgLab/reports/` names the twins directly is unchecked.

## Decisions

- (none yet)

## Outcome

(open)
