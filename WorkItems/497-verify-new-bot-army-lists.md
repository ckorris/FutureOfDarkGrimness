# 497 — Verify the 31 new bot army lists before they ship

**Status**: todo
**Related**: #191 (lists made 2026-12 for wide-pool self-play; they also ship as bot choices for players)

## Goal
Each of the 31 lists added under `armies/AoF` (20) and `armies/GDF` (11) loads in the Army Forge with no warnings,
every special rule on it is one the engine implements (see "Known stubs" in `docs/EngineNotes.md`), and its points
total is legal. The 4,000-point Battle Brothers list's balance is looked at (it stood out in self-play results).

## Notes (newest first)
- 2026-12-25: Filed. The lists were built to be balanced and reasonable but their special rules were never checked
  one by one. They have played thousands of self-play games with no faulted games, which shows they load and run,
  not that every rule on them does what the book says.

## Decisions

## Outcome
