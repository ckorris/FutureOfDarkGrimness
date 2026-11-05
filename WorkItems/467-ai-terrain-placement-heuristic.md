# 467 — AI terrain placement is uniform-random: dead pieces against the table edges

**Status**: todo
**Related**: #002 (terrain placement; its Decisions scoped "smart terrain AI" out), #466 (the AI's own mire
ended up in its own zone), #443 (3.6 terrain)

## Goal

The AI terrain placer puts pieces where they affect play. It favours the mid-table band and lanes between the
likely deployment zones, and does not drop walls or streams in the strip by a table edge where nothing ever
moves or shoots. Done means a set of seeded placements shows no piece centred within about 3" of an edge
unless the validator leaves no other choice.

## Evidence (Chris's 2026-11-04 game, v0.4.1)

Replay `replay-20261105-003847-High-Elf-Fleets-vs-Lightning-Ladies.fdgreplay`. Table 72x48. Zones were rolled
after terrain: P2 at y 0-9, P1 at y 39-48. Chris: "a long wall and stream toward the top".

- **Long wall** (step #006): 6x0.75, centre (37.8,46.4), horizontal, spanning y 46.0-46.8. That is about 1.2"
  from the back edge, a dead strip.
- **Stream** (step #003): 8x1.5, centre (31.7,43.3), rotated 45 degrees, entirely inside what became P1's
  deployment zone.
- The other Long wall (#004, centre (65.6,22.7)) was mid-table and fine.
- The Sunken mire (#009) sat against P2's own back edge (see #466).

## Notes

- 2026-11-04: filed from the replay. Code context: `Ai/Resolvers/AiPlaceOneTerrainResolver.cs`, registered for
  every AI profile in `Ai/AiResolverRegistryFactory.cs`.
  - It picks a random template, a random 45-degree rotation and a uniform random interior point
    (`RandomInteriorPoint`).
  - It accepts the first spot `TerrainPlacementValidator` passes (up to 200 tries, then a grid-search fallback).
  - There is no scoring at all. The class doc says "Deliberately dumb".

## Decisions

- Zones are rolled after terrain, so the placer cannot know sides. The heuristic has to be side-agnostic:
  - weight toward the central band (for example y 12-36 on a 48" table);
  - avoid within about 3" of any edge;
  - prefer pieces that break long open lines across the centre.
- Design fork to raise with Chris before building: whether the AI should also place to suit its own army
  (cover for a gunline, blocking for melee), which needs a scoring pass rather than a sampling bias.
