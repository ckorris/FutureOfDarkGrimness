# 467 — AI terrain placement is uniform-random: dead pieces against the table edges

**Status**: done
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

- 2026-11-10: side-agnostic heuristic landed (engine `db0b876c`). Engine suite 4653/0, full build, headless
  smoke green.
  - `AiPlaceOneTerrainResolver` still draws the template at random: the first legal sample fixes it, so the
    mix of pieces is what the old first-legal-draw gave. It then scores up to 16 legal samples (rotation +
    centre) of that template and places the best.
  - Sampling keeps every footprint 3in off the long (deployment) edges and every centre 3in off the short
    ones. Only after 150 attempts without one legal spot does it sample the whole table, and after 200 it
    falls to the grid search, which now takes the best-scoring cell instead of the first (low-x, low-y) one.
  - `Score` terms, all symmetric between the two long edges:
    - inches the centre falls short of the mid band (y 12-36 on a 48in table: 3in clear of each zone);
    - a footprint reaching into either 9in zone strip: -3, and -8 more if the piece is Dangerous (#466);
    - open lane: up to +3 for the share of the footprint's width that no earlier mid-table piece already
      stands in front of;
    - across the line: up to +/-2 for lying along the long edges rather than end-on to them.
  - Tests: `AiPlaceOneTerrainResolverTests` (new, 5). The seeded sweep places 10 pieces from the default
    palette on each of 40 tables: no centre within 3in of an edge, no footprint within 3in of a deployment
    edge, no Dangerous piece in a zone strip, >= 90% of centres in the mid band (a uniform draw gives ~50%).
  - Not seen in a live game: the headless smoke uses the AutoFromLayout terrain mode, which never calls the
    placer. The sweep test drives the resolver directly with the real palette.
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
- The template draw was deliberately left alone. Scoring across templates would have changed WHICH pieces
  the AI picks (Dangerous ones would lose to everything), which is a different decision from where to put
  them and interacts with the points budget (#301).
- 2026-11-10: the design fork above (placing to suit the AI's own army) was NOT built and has not been put
  to Chris yet beyond this note. It needs a scoring pass over the army list, and zones are still unknown
  at terrain time, so it could only ever be "terrain my army likes somewhere mid-table".

## Outcome

Closed 2026-11-10. The AI places terrain in the band between the two possible deployment zones, off the
table edges, with Dangerous pieces out of both zone strips, preferring lanes no earlier piece closes.
Deferred: army-aware placement (the open design fork in Decisions; no item filed).
