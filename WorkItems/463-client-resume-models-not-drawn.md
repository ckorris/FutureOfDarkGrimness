# 463 — Networked client of a resumed game draws no model bases (labels only)

**Status**: done (2026-11-28)
**Related**: found by #457's two-process networked runs; #309 (client model instances replaced per update);
`RaylibRenderer.SubscribeToModel` / `OnModelPlaced`

## Goal
A remote client that joins a resumed save sees every model on the table from the first frame, as the host does.
Done when the repro below shows the model circles on the client at launch, and they stay drawn through the game.

## Notes
- 2026-11-28 (later): the two-process GUI check, run at the owner's request (host in Xephyr `:5`, client in `:6`,
  real TCP on 127.0.0.1, scratch config dirs, list server off). Host Load Game on `net457.fdgsave` - the
  scenario-compiled save the bug was filed on - client Direct Connect, host Resume. The client's first frame shows
  all 20 bases in both colours, matching the host. Then the host's Marksmen shot the client's (2 killed: the client
  drew 18, the two dead bases gone) and the client auto-advanced its Marksmen (drawn at the new position); round 4
  began with every base still drawn. Screenshots: `~/Projects/fdg-lab-scratch/463/` (`c4` first frame, `c6` after
  the casualties, `c8` after the move; `h5` the host's first frame).
  - Seen in passing, not looked into: both processes were ended with SIGTERM and neither wrote a replay to its
    `--replay-out` dir. #452 says "on any exit"; a kill may simply not count, but it is unverified either way.
- 2026-11-28: root cause found and fixed, app-side only (`FdgRaylib/Rendering/PlacedModels.cs`, new;
  `RaylibRenderer` draws from it).
  - **Cause.** The renderer registered a model for drawing in `OnModelPlaced`, and only if the owning unit could
    be found at that instant; nothing retried. A client's renderer attaches to an EMPTY table state, and the
    host's catch-up (`AddAllDataMessage` -> `StoreReplay.Rebuild`) then creates the store in dependency order: a
    unit holds bindings to its models, so every model is created before its unit. In a fresh game that is
    harmless - models are created unplaced and the later position change registers them, by which time the unit
    exists. On a resume each model is created already positioned, so the creation-time seed is its only chance,
    the unit is not there yet, and no position change ever follows. Labels read the table state live, which is
    why they drew. (The second suspect in the filing note, a position arriving on a replacement instance, is not
    it: position events ride the store binding, not the instance.)
  - **Measured**, by replaying each repro save's entries into an empty store with a renderer-shaped subscriber:
    `net457.fdgsave`, `recovery.fdgsave` AND `mid.fdgsave` all give 20 models, 20 created positioned, 20 with no
    unit yet, 0 later position changes, 0 registered.
  - **So "depends on the save" was not the save.** The game-written `mid.fdgsave` has exactly the same shape. The
    run where it drew normally is best explained by timing - the catch-up landing before the renderer attached,
    in which case the attach-time walk finds models and units together - but that run was not reproduced, so
    this is an inference, not a measurement.
  - **Fix.** A model joins the drawn set as soon as it has a position, unit or no unit; the unit is resolved at
    draw time by ModelID (what #309 already did for stale unit instances), and a model whose unit has not
    arrived is skipped until it has. Colour comes from the resolved unit each frame.
  - Tests: `FdgRaylib.Tests/PlacedModelsTests.cs` (6) drive the real catch-up path - a compiled save's entries
    replayed into an empty store - including one that pins the premise (every model created positioned, ahead
    of its unit) so a change to the replay order shows up there. App 4218 passed, engine 4635 passed / 1
    skipped, build 0 errors, headless smoke exit 0.
  - **Not done: the two-process GUI repro.** The only X server here is Xephyr, which opens windows on the
    owner's desktop; not run without being asked. To check by hand: host Load Game on any save, client Direct
    Connect, host Resume - the client shows every model base from the first frame, and they stay through a turn.
- 2026-10-31 (#457): two GUI processes on one machine over real TCP (host in Xephyr `:5`, client in `:6`). The host
  loads a scenario-compiled save (`--make-scenario`, round 3, one Marksmen + one Rending Squad per side) with
  Load Game, the client joins by Direct Connect, the host clicks Resume. On the **client**, every unit's label and
  activation badge is drawn but **no model circles** - not its own, not the host's; the host's table is normal.
  The client can still play (the resolver panels list its units) and its replay records correctly.
  - **Pre-existing, not a replay regression:** the same flow on an `origin/master` build (`46072fd`) shows the
    same thing.
  - **Depends on the save:** the same client, rejoining a save written by the game itself mid-round
    (Esc -> Save Game in a networked game, then Load Game), drew its models normally. A #187 recovery save derived
    from the scenario game showed the bug again. So it looks tied to how a `--make-scenario` save's models carry
    their positions, or to the order the client's full sync creates models vs units, rather than to resuming as
    such.
  - Suspects: `SubscribeToModel` seeds only when `model.Position` is non-zero at subscribe time and otherwise
    waits for `OnPositionChanged` on the instance it captured; #309 notes a client deserializes a NEW instance
    per update, so a position that arrives on a replacement instance never fires on the subscribed one.
  - Repro files (lab, not in the repo): `~/Projects/fdg-lab-scratch/457/net/net457.json` (scenario) and
    `net457.fdgsave` (compiled).

## Decisions
- **Fixed in the renderer, not by reordering the catch-up.** Creating units before their models is impossible
  (the unit's bindings must resolve), and firing creation events only after the whole rebuild would change the
  contract for every other subscriber. The renderer was the one consumer assuming an order.
- **The registry is its own small class** so the catch-up path can be tested without a window; the renderer
  keeps only the subscribe/unsubscribe and the draw loop.

## Outcome
Closed 2026-11-28. A client joining a resumed game draws every model base from its first frame and keeps them
through play: models join the drawn set when they have a position and their unit is resolved at draw time
(`FdgRaylib/Rendering/PlacedModels.cs`). Confirmed in a two-process run on the save the bug was filed on.
