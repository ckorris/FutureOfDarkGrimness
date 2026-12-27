# 493 — AI gun units rush forward or ram instead of shooting

**Status**: todo
**Related**: #191 (2026-12-25 lopsided-game review), #495 (the "when to commit" plan may be the real fix)

## Goal
Decide, with a bench, whether a change to how options are valued or ranked makes shooting units shoot when that is
plainly better - without costing win rate (this re-weighs decisions, so the 55% bar in `docs/ai-agent-plan.md`
applies). Two observed behaviours, each with a saved position that the fix must change.

## Notes (newest first)
- 2026-12-25: Filed.
  - **Rush instead of shoot.** Retributors (11 models, 10 Shard Rifles) have Destroyers in range without moving;
    they rush 12" into the open, shoot nothing, reach no marker, and are shot to 5 next round.
    Save: `Scenarios/493-retributors-rush-not-shoot.fdgsave` (step 130, round 2). Full game:
    `Scenarios/493-high-elves-vs-battle-brothers.fdgreplay`.
    At iters:128 the shoot options get 0 visits (progressive widening opens about five edges per unit, in prior
    order, and those are all rushes). At iters:2048 they are explored (80-200 visits) and still valued lower:
    net leaf 0.34-0.37 vs 0.45 for the rushes; hand leaf 0.455-0.462 vs 0.477. So the cause is valuation, not
    exploration. Across 64 logs gun units rushed and could not shoot 52 / 31 / 15 times in rounds 2 / 3 / 4
    (sub-agent count, not all wrong).
  - **Gun skimmers ram.** Dark Elf Light Skimmers charge a Hive Lord with a 2-attack AP0 Overrun, do nothing and
    lose the melee, instead of firing the Dark-Energy Cannon. Save: `Scenarios/493-skimmer-rams-hive-lord.fdgsave`
    (step 151). Full game: `Scenarios/493-alien-hives-vs-dark-elves.fdgreplay` (also steps 137, 238). `ask`: charge
    0.182, advance 0.179, shoot 0.151. 13 charges on a Hive Lord or Battle Tank in 28 Dark Elf logs.
  - Idea from Chris, not built: open options in proportion to the unit's strengths (a strong melee unit with a
    pistol explores 3-4 melee options per shoot option, and the reverse). `TacticalAnalysis.RangedOutputWounds` /
    `MeleeOutputWounds` give the ratio; the opening order is set in `TacticianActionSpace.EnumerateEdgesCore`.
    The Retributors check above says this alone would not have changed that move.

## Decisions

## Outcome
