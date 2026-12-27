# 501 — AI game setup: side choice, deployment and terrain placement

**Status**: done (2026-12-26) - side choice kept (+6.9 points where it changes the side); matchup lane stacking fixed (about +3.8 points against the shipped rule); lane choice kept (neutral); cover and hiding built but off in play; facets 4, 5 and the rest of 6 closed by decision
**Related**: #191 (A4b, A4b-2, A5-9), #466, #467, #493, #500, `Ai/Resolvers/AiChooseDeploymentZoneResolver.cs`,
`Ai/Tactician/Resolvers/TacticianPlaceObjectsResolver.cs`, `Ai/Tactician/Resolvers/TacticianPlaceObjectiveResolver.cs`,
`Ai/Resolvers/AiPlaceOneTerrainResolver.cs`, `Ai/Tactician/DeploymentMatchup.cs`

## Goal
The bot makes its setup decisions (which side to take, where each unit deploys, where its terrain and
objectives go) by looking at the table and at both armies, instead of by a fixed or army-blind rule. Done =
each facet below is either built with a test and a bench check, or explicitly closed as not worth it with the
reason recorded here. One facet per slice.

## Facets (ordered by expected value for effort)
1. **Side choice has no logic.** `AiChooseDeploymentZoneResolver` returns `AvailableZones[0]`. The roll winner
   chooses in `ChooseMapSideStage`, after terrain and objectives are on the table, so everything needed to
   judge a side is known: path distance from each zone to each objective (the same route measure deployment
   and movement already use, #264), Dangerous or blocking terrain inside or just in front of the zone (#466),
   cover within reach of the zone for a shooting army, open lanes for a fast or melee army. Score both zones
   for our army and, where it matters, for the enemy's, and take the better one.
2. **Deployment ignores cover.** Recorded as deferred in #191 ("cover-aware centre choice deferred to a later
   A4b sub-slice") and in the class comment of `TacticianPlaceObjectsResolver`; never built. Shooters and
   fragile units should prefer a block centre in or behind cover and out of the enemy's opening lines of fire
   when one is available near their lane.
3. **Deployment does not check its own firing lanes or opening threat.** Shooters sit a fixed 3-6" back from
   the zone edge by range band. Nothing asks whether the spot can see the objective it is covering, or
   whether an enemy unit already on the table can shoot or charge it in round 1. Likely related to #493
   (gun units that then rush forward).
4. **Deployment matchup scoring is deliberately rough** (#191 A5-9: one nominal engagement range, best weapon
   set only). Revisit only if facets 1-3 leave a measurable gap.
5. **(Closed 2026-12-25 by decision, see Decisions.) Terrain placement does not suit the bot's own army.** Deferred in #467 as an open design fork and never
   put to Chris: zones are unknown at terrain time, so it can only be "terrain my army likes somewhere
   mid-table" (line-of-sight blockers for a melee army, open fire lanes for a gunline), and it needs a scoring
   pass over the army list. #467 also left the template draw random on purpose (it interacts with the terrain
   points budget, #301). **Design fork - get Chris's sign-off before building.**
6. **Objective placement uses one lever.** `TacticianPlaceObjectiveResolver` only chooses bunched versus
   spread along X by army profile; it ignores terrain already placed (a marker behind a blocker or inside
   Dangerous terrain) and the enemy's army. Sides are unknown at this point too.
7. **Slow armies.** A slowed army that deploys at the wrong end of a blocked lane loses a turn it cannot make
   up. Check that lane choice in deployment weighs route length by the unit's own speed, not just whether the
   lane is walled off.

## Notes

### 2026-12-26 (late night) - Facet 4: matchup lane choice limited to the least-covered lanes - the 4 points come back

- **Fix.** `TacticianPlaceObjectsResolver.BestMatchupLane` now scores only the lanes holding the fewest of our
  units already on the table (`LeastCoveredLanes`; a unit counts for the marker nearest it sideways). So the
  matchup decides WHICH thin lane a unit takes and never stacks a lane while another is empty. Test:
  `AntiTankPlatform_LeavesTheTankLane_WhenAFriendAlreadyCoversIt` (fails without the fix).
- **Bench (one new arm against `matchup-control`, same games, 10,472, 0 faulted, snapshot `src8`):** side B with
  the limited rule scores 53.8% against 54.0% with no matchup choice at all: **-0.19 points +- 0.55**; objective
  margin -0.015 +- 0.019; 87 tables up, 88 down. So stacking was the cause, and the fix is worth about **+3.8
  points against the shipped rule** (-3.98 before, -0.19 after, same control).
- **What it does not show:** a gain from matchup lanes over plain turn-taking. Limited this way the rule is
  level with not having it. By list it ranges from Robot Legions -2.8 to HDF +1.9 (each +- about 1.5).
- **Kept on** as Chris's #191 A5-9 design, now harmless; `--setup-off matchup` still switches it off.
- **Facet 4 as filed** (rough matchup scoring: one nominal range, best weapon set only): not touched. With the
  rule level at best, finer scoring has little to act on; I would close it as not worth it. Chris's call.
- **Limits as before:** search-less bot; side B is always the seat that won the side roll-off.
- Scratch: `matchup2-treat`, `run_tac8.sh`.
- **Facet 6, found while reading:** objectives are auto-placed by default in the app as well as the lab
  (`GameSettings.ObjectivePlacementMode` defaults to `AutoPlaced`), so the bot's objective placement only plays
  when a host picks player-placed objectives. Measuring it needs a lab option for that mode; not built. Given
  that and how little the deployment levers moved, I would close the rest of facet 6 (marker behind a sight
  blocker, the enemy's army) as not worth it. Chris's call.

### 2026-12-26 (night, later) - Facet 4: the existing matchup lane choice measured - it costs about 4 points

Before refining the rough matchup scoring (facet 4), measured what the shipped rule is worth. New bench-only
switch `ESetupFacet.MatchupLane` (`--setup-off matchup`; not part of `all`, the rule predates #501 and plays).
Test: `MatchupLaneSwitch_...` in `TacticianDeploymentMatchupTests`.

- **Bench:** same method and games (search-less Tactician both sides, `sidebench-tac.games`, 10,472 games per
  arm, 0 faulted, snapshot `src7`). Control: neither side uses the matchup lane choice (#191 A5-9), so units
  take markers in turn. Treatment: side B uses it, as the shipped bot does.
- **Result:** side B scores 54.0% without it and 50.0% with it: **-3.98 points +- 0.59** over 187 tables
  (z = -6.8); objective margin -0.137 +- 0.020. It loses on 121 tables and gains on 58. 6,993 games end
  differently, so unlike the other deployment rules this one acts in most games.
- **Every list loses with it:** Battle Brothers -7.0, Robot Legions -6.3, Dark Elf -4.1, Orks -3.9, Alien Hives
  -3.7, High Elf -3.5, Dwarf Guilds -2.8 (each +- about 1.4), HDF -0.5.
- **Likely cause (not confirmed):** the override replaces the spread across markers, so units pile into the lane
  with the best matchup and leave markers uncovered; the objective margin drops with the score.
- **Limits:** search-less bot only; side B is the seat that won the side roll-off in every game, so the result is
  for that seat.
- Scratch: `matchup-control`, `matchup-treat`, `bylist.py` (gain per list side B plays).

### 2026-12-26 (night) - Cover (facet 2) re-checked on the fast bench: rarely acts, leans negative

- **Bench:** same method and games as the facet 7 runs (search-less Tactician both sides, `sidebench-tac.games`,
  10,472 games per arm, 0 faulted, build `src5` = engine 39882f97). Control: neither side takes cover at
  deployment. Treatment: side B does.
- **Result:** side B 53.5% without cover, 53.4% with: **-0.15 points +- 0.09** over 187 tables (z = -1.7);
  objective margin -0.007 +- 0.003. It gains on 16 tables and loses on 25.
- **It acts in 132 games of 10,472 (1.3%), and every one has Robot Legions Mixed as side B.** No other list's
  deployment changed a single result. For that list the gain is -1.18 points +- 0.71; inside the 132 changed
  games side B is about 12 points worse.
- **Reading:** not proof (1.7 standard errors), but it is the same sign as the overnight run (-2.3 +- 12 on 22
  games) and the same shape as hiding: where the unit steps off its lane for cover, it does worse. Why only one
  list ever takes cover was not looked at (70% of the block inside the piece is a high bar for big units; that is
  a guess).
- **Switched off in play** the same evening on Chris's word ("let's keep it off but leave the mechanism in"):
  `SetupFacets.OffInPlay = Hide | Cover`. The code and its tests stay; the resolver built directly still takes
  cover. Test: `CoverIsOffInPlay_TheBuiltRegistryKeepsTheShooterInItsLane`. As with hiding, `--setup-off cover`
  is now a no-op in the lab, so benching cover again needs a way to switch it on.
- Scratch: `cover-control`, `cover-treat`.

### 2026-12-26 (evening, later) - Facet 7, second slice: Slow units off the far markers - benched, no gain, not kept

- **Tried.** Units take markers in turn by deploy order (`deployIndex % markers`, nearest the zone first). The slice
  sent a Slow unit (Advance under 6") that drew a marker from the far half to its counterpart in the near half
  instead (three or more markers only). Switch `ESetupFacet.SlowMarkers`, four tests.
- **Bench (same method and games as the lane slice, 10,472 per arm, 0 faulted):** side B 53.4% without it, 53.3%
  with it: **-0.08 points +- 0.16** over 187 tables; objective margin -0.008 +- 0.005. 665 games end differently.
  Only two of the eight lists have Slow units that deploy: Dwarf Guilds Walker Guild (316 games changed,
  -0.15 points +- 0.92) and Robot Legions Mixed (349 changed, -0.50 +- 0.90). No sign of a gain in either.
- **Decision (mine, a bot-quality call):** not kept. The code was never committed; it survives only in the scratch
  snapshot `fdg-lab-scratch/501-setup/src6` (`TacticianPlaceObjectsResolver.MarkerIndexFor`). Arms: `slow-control`,
  `slow-treat`.
- **Not tried:** judging "slow" against the army's own median speed instead of the standard 6" (it would leave
  the mostly-Slow Dwarf list alone and act only on mixed lists). Given the result above I expect it inside the
  noise too.
- **Reading for facet 7 as a whole:** which lane and which marker a unit starts on moves results very little on
  the lab's tables; the mid-game planner picks its own markers from round 1. Facet 7 is done as far as I would
  take it: lane slice kept (neutral), marker slice dropped.

### 2026-12-26 (evening) - Facet 7, first slice: lane choice by walk length and unit speed - built, benched, neutral

Picked up from master on branch `501-ai-setup` (both repos) in a different clone; nothing pushed.

- **Built.** `TacticianPlaceObjectsResolver.ClearestRouteLane`: (a) the detour a unit accepts before it leaves its
  lane is scaled to its own Advance - 4" for a standard 6" move, 2.7" for a Slow unit; quicker units keep 4".
  (b) When a lane is given up, the replacement is the probe with the shortest walk to the marker measured from the
  probe (so the ground a sideways step adds counts), not the nearest probe whose own detour is within tolerance.
  New switch `ESetupFacet.LaneSpeed` (`--setup-off lane` in the lab, included in `all`). Tests:
  `TacticianDeploymentLaneTests` (5).
- **Finding on (b):** I could not build a table where the old "nearest lane that looks clear" rule picks a longer
  walk than the new one; in the long-wall test scene both pick the same lane. So (b) is a tidier measure, not a
  behaviour change worth much.
- **Bench (fast, search-less Tactician both sides):** the 10,472 games of `sidebench-tac.games` (187 tables, 56
  pairings each). Control: neither side has the lane change. Treatment: side B has it. Side B scores 53.3% in both
  arms: **+0.04 points +- 0.08** over tables. Only 156 games (on 15 tables) end differently, and those split
  evenly. So the lane change rarely acts and is neutral where it does. Kept on (it is the more defensible rule
  and costs nothing); `--setup-off lane` switches it off.
- **Why it rarely acts:** a lane is only reconsidered when Impassible terrain puts a detour on it, and the lab's
  automatic terrain layout keeps Impassible pieces out of the deployment strips.
- **Limit:** the game sample is the side-choice table set (tables where the zone scorer leaves the first zone),
  not a random draw of tables.
- Scratch: `fdg-lab-scratch/501-setup/` `lane-control`, `lane-treat`, `run_tac5.sh` (same as `run_tac.sh` on the
  `src5`/`bin5` snapshot). One arm takes about 19 minutes at 28 processes.
- **Still open in facet 7 at this point:** units take markers round-robin by deploy order, so a Slow unit can
  draw the marker furthest from the zone. See the next note up.

### 2026-12-26 (afternoon) - Side choice measured: +6.9 points where it changes the side

Chris expected a real but small effect and asked for a smaller, sound bench instead of the 3.5-hour Strategist
run. Done with the search-less Tactician profile on both sides (well under a second a game); the Strategist run
was stopped at 92 control games (`side-control`, resumable). Engine change needed first: the Tactician profile
now takes the setup switch (`TacticianOptions.SetupOff`, fed from the budget argument).

- **Design, fixed before running:** all 187 tables of seeds 100000-100399 where the scorer leaves the first zone in
  every pairing; all 56 non-mirror ordered pairings on each; the seat where side B wins the side roll-off;
  10,472 games per arm, 0 faulted. Control: neither side has side choice. Treatment: side B has it. Same seeds,
  lists and seats in both arms. Error computed over tables, not games.
- **Result:** side B scores 46.4% in control and 53.3% with side choice: **+6.9 points +- 0.85** (187 tables).
  It gains on 130 tables and loses on 57; per-table gain runs from -20 to +39, median +6. Objective margin
  +0.25 +- 0.03. So the side the scorer prefers really is the better side by about 3.5 points, and the bot that
  takes the first zone was sitting on the worse one.
- **Scale:** this is the gain in games where the bot wins the roll-off AND the scorer disagrees with the first
  zone - about a quarter of all games - so roughly 1.7 points over all games. Small overall, as Chris expected.
- **Limits:** measured on the search-less bot; not confirmed on the Strategist (same deployment and movement code,
  so the direction should hold). The 2"/0.5" route rates for Dangerous/Difficult ground are untuned. 57 losing
  tables say the scorer is still wrong sometimes; not looked at.
- Scratch: `fdg-lab-scratch/501-setup/` `tac-control`, `tac-treat`, `sidebench-tac.games`, `sidescore.py`.
- **To pick this up:** branch `501-ai-setup` in both repos, nothing pushed. `run_tac.sh` in the scratch folder
  reruns a fast bench (its header has the exact commands); `src4`/`bin4` there are a snapshot of this branch and
  need rebuilding after code changes. The lab only benches the box when Blue's session is not using it - ask.
  Next: facet 7, and cover (facet 2) deserves a fast-bench re-check - the overnight run gave it only 22 games.

### 2026-12-26 (midday) - Side-choice bench prepared; the baseline seeds were an unlucky sample

Chris agreed to a targeted bench for side choice. New lab options: `bench --scan-side-choice FILE` starts each
game only as far as the side choice and records whether the zone scorer would leave the first zone offered and
which side chose (51,200 games scanned in about 15 minutes); `bench --only-games FILE` plays only listed games.

- Scan of seeds 100000-100399 (8 lists, all pairings, both seats): the scorer leaves the first zone on 196 of
  400 tables - on 187 of them in every pairing, so it is the table that decides, not the armies. Seeds
  90000-90007 (the baseline) have none after the route fix and had one before it; 90008-90039 have 17 of 32. So
  the overnight bench saw side choice act on one table by bad luck, and that one was a mistake.
- Bench plan (`fdg-lab-scratch/501-setup/sidebench.games`, `run_side.sh`): 106 such tables, the seat where side
  B wins the roll-off, 4 pairings each rotating through the 56 non-mirror ordered pairings = 424 games. Two arms on
  the same games: control (neither side has side choice) and treatment (side B has it). Paired difference is the
  result. Waiting for the box.

### 2026-12-26 (later) - Hiding switched off in play; the seed 90005 table inspected and side choice fixed

Chris: "Sure, please go for these" to (1) switching hiding off by default and (2) inspecting the seed 90005 table
before deciding whether side choice stays.

- **Hiding off in play.** `SetupFacets.OffInPlay = ESetupFacet.Hide`; the registry factory adds it to whatever a
  bench switched off. The code and its tests stay (the resolver built directly still hides), so it can be benched
  again if the mid-game bot learns to use a hidden start. Test: `HidingIsOffInPlay_...` (fails if `OffInPlay` is
  emptied). Note `--setup-off hide` is now a no-op in the lab; re-benching hiding needs a way to switch it on.
- **The 90005 table.** Markers at (3,18), (68,28), (4,27), (48,24). The top side is about half an inch nearer on
  average and has less blocked ground, so the zone score preferred it by roughly 0.9" (doubled by the "what we
  leave the enemy" term). But a minefield (x 1.6-7.6, z 28-34) sits between the top side and the (4,27) marker, and
  a forest between it and (48,24). The route measure only knew Impassible terrain, so both read as open ground.
- **Fix.** Objective routes in the zone score now cost 2" extra per inch through Dangerous ground and 0.5" per inch
  through Difficult. On the 90005 table the top goes from -14.97 to -18.30 (bottom stays -15.89), so the bot now
  takes the bottom there, as the old bot did. Tests: `AMinefieldOnTheWayToAMarker_...`,
  `ARouteThroughDifficultGround_...`, `BenchTable90005_BottomSideScoresHigher`.
- **Not benched.** On these eight tables side choice now most likely agrees with "first zone offered" everywhere, so
  it would show as no change: the fix removes the one measured loss but side choice still has no measured gain.
  Measuring it needs tables where the choice differs - scan many seeds for those without playing them, then play
  only those games. Not built; needs box time.

### 2026-12-26 - Overnight bench: the new setup loses, and hiding shooters is why

Three runs on Blue's baseline settings (the 8 lists of pool3, seeds 90000-90007, 16 games per ordered pairing,
strategist both sides, iters:128, 32 shards). Baseline = Blue's `faction-spread/pool3big` (old bot both sides, same
seeds), so every game has a twin that differs only in side B's setup. Scratch: `fdg-lab-scratch/501-setup/`
(`h2h-all`, `h2h-nohide`, `h2h-coveronly`; scripts `run.sh`, `run_b.sh`, `paired.py`, `split.py`, `seed.py`).

1. **All facets (side A none, side B all), 1,024 games, 0 faulted.** New setup scores 46.8% +- 1.3. Against the
   baseline twin of each game, side B is 3.2 points +- 0.9 worse. 720 games are line-for-line the baseline game (no
   facet fired); in the 304 that changed, side B is 10.9 points +- 2.8 worse. By list, in the games its setup changed:
   High Elf -18.8 (69 games), Battle Brothers -18.4 (19), HDF -12.8 (39), Orks -9.4 (32), Dark Elf -9.3 (43),
   Robots -7.6 (86); Alien Hives and Dwarf Guilds +12.5 on 8 games each (noise).
2. **Hiding left out (side B: side choice + cover), the 304 changed games replayed.** Only 86 games still differ
   from the baseline, so hiding alone had changed 218. Over all 1,024 games side B is now -0.8 +- 0.5 against the
   baseline; the hide facet by itself is worth -2.4 +- 0.8. Outside one table (below) the remainder is -0.1 +- 0.3.
3. **Cover only (side B: cover), the 86 replayed - cut off at 06:55 with 27 played.** The 22 games outside the one
   table all finished: cover changes 22 games in 1,024 and is neutral in them (-2.3 +- 12). It rarely fires.

**Side choice changed the side on one table only.** The roll-off is seeded, so one seed gives the same roll-off winner
in every pairing. On seed 90005 with the lists swapped, side B wins the roll-off and the new scoring takes the other
zone from the old bot in all 64 games; on the other seeds it agrees with "first zone offered" (or side A chose). On
that table side B is 12.5 points +- 6.3 worse without hiding (-15.6 with). The five cover-only games that finished
there are identical to the baseline, so cover is not what changed them. That is one table: suggestive that the zone
score is wrong there, not proof. Worth looking at what that table has (replays in `h2h-nohide/logs11`, `logs27`).

**Reading.** Decision B for facet 3 assumed the hidden shooter controls when it comes out. The bot does not: it
gives up round-1 shooting and then plays the rest of the game from a worse spot. As built, hiding costs games.
Nothing was changed in the engine after the bench - facet 3 was Chris's call, so what to do with it is his too
(options: switch it off by default; keep it only where the hidden spot still sees the unit's objective; or teach the
mid-game bot to step out). Facets 4 and 7 stay open; nothing in these runs speaks to them.

**Method notes.** `FdgLab bench --setup-off-b LIST` (new) switches facets off for side B, so one facet can be left
out while side A has none. A game whose log matches its baseline twin (GUIDs masked, `[ai ` decision lines dropped)
had no facet fire, and stays unchanged for any subset of facets, so follow-up runs pre-record those rows in
`bench.progress.jsonl` and the lab's resume plays only the changed games (`seed.py`). The game log carries no
deployment positions or zone, so "which facet fired" is only readable by switching facets off.
- 2026-12-25: **Bench switch sanity-checked on real games** (seed 70000, Battle Brothers Fist and Tank vs Robot
  Legions Mixed, both seats). With Robot Legions as side A, switching its facets off changed one of the two
  games (1714 log lines differ) and left the other identical; the changed game matches the pre-501 binary's
  difference count, so "all off" reproduces the old bot. With Battle Brothers as side A nothing changed in
  either game: its facets never fired. So expect the facets to act in only a fraction of games, which dilutes
  whatever the bench measures.
  - The bench also auto-places objectives ("Objectives are auto-placed"), so the facet 6 change is not
    exercised by it; its evidence is its tests only.
- 2026-12-25: **Bench method and plan.** Running one binary on both sides only shows list win rates moving,
  not whether setup got better, so the measure is head to head: `FdgLab bench --setup-off LIST` (side,
  cover, hide, objective, or all) makes side A play WITHOUT those facets (`ESetupFacet`,
  `UctOptions.SetupOff`) while side B keeps them, same seeds, both seats of every pairing. Read inverted:
  side B's score is the new setup's score against the bot without it.
  - Kit: `/home/chris/Projects/fdg-lab-scratch/501-setup/` - `src` (snapshot of the commit in `src.commit`),
    `bin` (Release build), `pool` (the 8 lists of Blue's pool3), `run.sh <tag> <facets> <games-per-pairing>
    <seed-base>` (64 ordered pairings, strategist both sides, `iters:128`, 32 shards),
    `score.py <tag>...`.
  - Plan once the box is free (Chris, 2026-12-25: run it overnight when Blue signals, and iterate until 7am
    if there is time): first `all` at 16 games per pairing (1024 games), then the facets one at a time.
- 2026-12-25: **Facet 6, first part built.** `TacticianPlaceObjectiveResolver` now takes the nearest legal
  spot to its target that is not inside Dangerous terrain; a spot inside one is used only when the band has
  nothing else. Tests: two added to `TacticianObjectivePlacementTests`.
  - **Still open in facet 6:** a marker behind a sight blocker, and the enemy's army (the cluster-or-spread
    lever still reads only the bot's own list). Sides are unknown when objectives go down, so "behind" has
    no direction yet; both need a design before a build.
- 2026-12-25: **Facet 3 built** to Chris's decision (see Decisions). `TacticianPlaceObjectsResolver.HiddenSpotNear`,
  run after the lane and cover steps, for units with a 12"+ gun only. Watchers are the enemy gun units on the
  table (centroid, reach = advance + longest range, weight 1 each) and, while the enemy still has guns to
  deploy, points every 6" along their forward edge that together weigh 1. A spot's exposure is the weight of
  watchers in reach with a sight line to the block (centre or either end); cover halves it. Cost = exposure
  + inches off the lane / 24. The search covers 12" either side of the lane and the zone's whole depth; the
  cheapest spot that beats the default by 0.1 and can still walk to its marker with at most 8" of detour is
  taken. No sight-blocking terrain, no watchers, or an unseen default: nothing changes. Tests:
  `TacticianDeploymentHidingTests` (5). Not benched yet.
  - **Not built from the facet as filed:** "can the spot see the objective it is covering". Under the decision
    a shooter prefers being unseen to seeing its marker, so sight to the marker is not scored at all.
  - **Known limits:** melee and short-range units never hide; Indirect weapons and Elevated ground are not
    modelled; sight is tested to three points of the block, not per model; the enemy edge is assumed at the
    standard deployment depth (a Scout-extended zone is not followed); a hidden unit's later decision to come
    out is the planner's, unchanged (#493 says gun units already rush too readily - watch for that in the
    bench).
- 2026-12-25: **Findings from reading ahead (nothing built for these).**
  - *Facet 3:* at deployment the two forward edges are 24"+ apart, so the only round-1 threat to a deployed
    unit is a deployed enemy gun with range plus advance reaching it and a sight line; charges do not reach
    (bar Scout). So facet 3 is in practice a sight-line question both ways: can this spot see the marker it
    covers, and which deployed enemy guns can see it. What it trades for safety (depth, lateral offset,
    leaving the lane) is a valuation choice, so it wants a short design note and Chris's nod before building.
  - *Facet 5:* the lab bench does not use the bot's terrain placer. Its game logs read "Terrain is placed
    automatically ... skipping the terrain roll-off" and the pieces come from `PlaceTerrainStage`'s auto
    layout, which also skips Impassible pieces in the deployment strips. So army-aware terrain placement
    cannot be measured with the current bench invocation; it needs a bench mode with alternating placement
    first: FdgLab has no terrain option (grep of its sources), so games run on the default
    game settings and `PlaceTerrainStage.NeedsTerrainRollOff` is false.
  - *Facet 7:* confirmed absent. `ClearestRouteLane` accepts any lane within a fixed 4" detour whatever the
    unit's speed, and its detour is route length minus the straight line from the PROBE, so the extra ground
    a sideways probe adds is not counted. Units also take objectives round-robin by deploy order
    (`deployIndex % objectives`), so a slow unit can draw the marker furthest up the table. A fix changes
    lane choice for every unit, so it should wait for a bench.
- 2026-12-25: **Seed determinism confirmed.** Two separate runs of the same pairing and seed (Alien Hives
  Horde Melee vs Battle Brothers Elite Shooting, seed 70000, strategist both sides, `iters:128`, the #500
  binary, box under heavy load) produced the same game: the 1388-line game logs are identical once player
  GUIDs are masked, including terrain, objectives, side roll, deployment and the result (2-1). So an
  old-versus-new bench on the same seeds compares the same tables. (The `.fdgreplay` files differ in bytes
  because they carry the per-run GUIDs.)
- 2026-12-25: **Facet 2 built.** `TacticianPlaceObjectsResolver.CoverSpotNear`: after the objective lane and
  depth are chosen, the block centre moves to the nearest spot that stands the unit in cover (at least 70% of
  the block footprint inside a Cover piece, no part on Impassible or Dangerous ground), within 6" sideways
  of the lane. A unit with a 12"+ gun may use the zone's whole depth and may take Difficult cover; any other
  unit gives up at most 2" of depth and never takes Difficult cover (it would cost its first move). A cover
  spot whose walk to the objective is walled off, when the lane's is open, is refused. Deployment and Scout
  placement only; Ambush arrival is unchanged. Tests: `TacticianDeploymentCoverTests` (7); the walled-pocket
  guard was mutation-checked. Not benched yet (same reason as facet 1).
  - **Left for facet 3:** standing BEHIND cover relative to enemy guns, and staying out of the enemy's opening
    lines of fire. Facet 2 only stands units IN cover and does not look at the enemy at all.
  - **Known limits:** every unit takes cover when it is in reach, with no weighing of how fragile or valuable
    the unit is; the first unit to deploy gets the nearest cover, not the unit that needs it most.
- 2026-12-25: **Facet 1 built** (branch `501-ai-setup`, cut from `500-spell-buff-pricing`).
  `Ai/Tactician/Resolvers/TacticianChooseDeploymentZoneResolver.cs`, registered in the Tactician factory; the
  solo bot still takes the first zone. Each zone scores, in inches-equivalent: minus the mean walking distance
  from its forward edge to each objective (starts every 3" along the edge, best route per marker, impassible
  terrain only, one 0.5" base); minus 10 x the share of zone ground under Impassible or Dangerous terrain;
  plus 10 x (the army's shooting share of output) x the share of ground in the zone or 6" ahead of it that is
  standable cover. With two zones the pick is our score for a zone minus the enemy's score for the other, which
  only moves the choice through the cover term (a melee army takes the cover side to deny a gunline). A tie
  keeps the first zone, so a symmetric table plays as before. Tests: `TacticianSideChoiceTests` (8).
  - **Dropped on purpose:** the "open lanes for a fast or melee army" term. A route across the table is the
    same length from either end, so it cannot separate the two sides beyond the objective routes already
    measured.
  - **Not done yet:** the bench. The weights (10 / 10 / 6" reach / 0.25" tie margin) are first guesses with no
    game data behind them. Held because the shared box is running Blue's 1024-game bench; run old-versus-new
    on the same seeds when it is free.
  - **Known limits:** Difficult terrain is not priced (neither in the route nor as ground); the army's own
    speed does not weight the route term (it cannot change which side wins it); Elevated ground is ignored;
    zones are assumed to face the table's centre line along Z.
- 2026-12-25: Filed from the faction win-rate investigation (`fdg-lab-scratch/faction-spread`). Evidence that
  setup matters: with `iters:128` the same list swings widely by seed. Dwarf Guilds "Walker Guild" scored
  14-93% across four seeds against the same seven opponents (64% overall), and 32% on two other seeds in a
  full-pool bench. Terrain is drawn from the seeded stream; the rest of setup is deterministic. Not yet
  confirmed by comparing two replays of one seed that the whole opening repeats - do that first.
- 2026-12-25: Measuring this needs many seeds per pairing, not many games per seed. Changing setup shifts every
  list's win rate, so bench a facet as old-versus-new on the same seeds (the #500 A/B pattern), not against
  earlier pool results.

## Decisions
- 2026-12-26, Chris, **close facet 4 as filed, close the rest of facet 6, archive the item and merge to master**
  ("Yes please") on my recommendation: the matchup rule is level at best after its fix, so finer scoring has
  little to act on; objectives are auto-placed by default, so the bot's objective placement rarely plays.
- 2026-12-26, Chris, **facet 2: cover off in play, mechanism kept** ("let's keep it off but leave the mechanism in"),
  after the fast-bench re-check.
- Facet 5 (and any change to which terrain pieces the bot picks) is a design fork for Chris; the others are
  bot-quality fixes within the existing design.
- 2026-12-25, Chris, **facet 3: shooters hide properly** (option B over a small nudge): "Under proper cover,
  you control when you come out and shoot. You have four rounds at that point to get the objective. You can
  afford to be a little safe as a shooter and give your opponent a chance to expose some units." A shooter may
  leave its lane or drop back in the zone to deploy unseen.
- 2026-12-25, Chris, **facet 5: closed, not building.** Army-aware terrain placement is parked "not because it
  wouldn't help, but because it's more in the spirit of the game to keep it random." The bot's terrain placer
  stays as #467 left it.

## Outcome
Closed 2026-12-26. All benches: search-less Tactician on both sides, 187 tables x 56 pairings (10,472 games per
arm), paired per table; the measured side is always the seat that won the side roll-off. Nothing here was
confirmed on the Strategist.

| Facet | Result | In play |
|---|---|---|
| 1 side choice | +6.9 points +- 0.85 where it changes the side (about 1.7 over all games) | on |
| 2 cover at deployment | -0.15 +- 0.09; acts in 1.3% of games, one list only | off, code kept |
| 3 hiding shooters | about -2.4 over 1,024 Strategist games | off, code kept |
| 4 matchup scoring | the shipped lane rule cost -3.98 +- 0.59 by stacking lanes; limited to the least-covered lanes it is level (-0.19 +- 0.55). Finer scoring not built, closed | fix on |
| 5 army-aware terrain | closed by Chris: keep terrain random | - |
| 6 objective placement | markers stay out of Dangerous terrain (tests only, never benched); the rest closed | on |
| 7 slow armies / lanes | lane by walk length and unit speed: +0.04 +- 0.08, kept. Slow units off far markers: -0.08 +- 0.16, dropped | lane on |

Left behind, not filed as new items:
- Side choice lost on 57 of 187 tables (not looked at); its route costs for Dangerous/Difficult ground are untuned.
- `--setup-off cover` and `--setup-off hide` are no-ops in the lab now; re-benching either needs a way to switch
  a facet on.
- Why only Robot Legions ever took cover was not investigated.
- The bench kit and all arms are in `fdg-lab-scratch/501-setup/` (outside the repo).
