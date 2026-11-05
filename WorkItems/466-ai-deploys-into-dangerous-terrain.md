# 466 — AI deployment ignores Dangerous terrain

**Status**: todo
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
