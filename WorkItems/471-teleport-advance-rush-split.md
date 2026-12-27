# 471 — Teleport 3.6: 3" with Advance/Charge, 6" with Rush. Engine allows a flat 6"; placement has no band colouring

**Status**: built 2026-11-13 (engine, placement UI, the follow-up Move) - awaiting Chris's GUI hand-verify
**Related**: #214 / #269 (reposition reach ring + placement), #434 / #436 (D6: the gap was noted there as a
"new-number candidate" but never filed), #468 (band colouring in normal movement)

## Goal

The engine enforces the 3.6 Teleport split:

- up to 3" when the unit Advances or Charges;
- up to 6" when it Rushes, and a teleport past 3" then commits the unit to no shooting and no charging.

The placement UI shows both radii, tints each placed model by its band, and warns like normal movement does
("beyond 3": Rush only - no shooting or charging").

## Evidence (Chris's 2026-11-04 game, v0.4.1)

Chris: "Shifter Teleport, since it has a constraint on moving a certain distance if using Advance/Charge vs.
Rush, should color the models accordingly when you move them, with potential warning text like when you move
normally."

The investigation found the engine half is missing too. The rule text (`CoreRuleCatalog.cs` ~:1576-1591) is
3.6: 3" with Advance/Charge, 6" with Rush. `TeleportStage.cs` places every model flat within
`TELEPORT_RANGE_INCHES = 6f`, whatever the action. In this game the Shifters Advanced 6", teleported (up to 6")
and then shot, which 3.6 caps at 3":

- R2 A11 #166-#171;
- R3 A01 #184-#189;
- R3 A05 #215-#220.

## Notes

- 2026-11-13: **engine + placement UI built.** Rulings from Chris the same day (the open question below, and
  one more):
  - **Distance decides.** No "declare the action" prompt. A teleport of 3in or less costs nothing; past 3in
    (up to 6in) the activation is a Rush - no shooting, no charging - whether the teleport came before or
    after the Move. This replaces the old line "a teleport after an Advance caps at 3in": a short Move can
    still become a Rush by teleporting far, exactly as a Move is an Advance or a Rush by its own distance.
  - **A unit that teleported has moved.** 3.6 gives Teleport only "when using Advance/Charge or Rush actions",
    so a unit that teleports and then shoots without taking its Move is Advancing, not Holding: Hold-only
    bonuses are off, Cumbersome's "can't shoot when moving" applies, and `MovedThisRound` is stamped.
  - **No illegal ends.** A teleport past 3in may not leave the unit inside an enemy's 1in standoff - it would
    owe a charge (#206) that a Rush forbids.
  - UI asks (Chris): hold Shift to force the 3in limit as when moving; clear text when the teleport has gone
    too far to attack; the models coloured by band.

  Engine (`7a685b24`):
  - `PlaceObjectsRequest` gains `FreeDistanceFromStartInches`, `BeyondFreeDistanceNote`,
    `BeyondFreeDistanceStandoffNote` (the stage words both lines; no front end restates a distance).
    `PlacementBandRules` is the one reading of "which band" and of the standoff rule, shared by the stage and
    the resolvers. `ForcedChargeUtilities.EnemyPoses` is the enemy side of it.
  - `TeleportStage`: 6in reach with a 3in free band; a unit that may not Rush (Cumbersome) gets 3in and no
    outer band. The reply is validated in the stage through `ValidatedRequesting` (reach, and the standoff
    rule) - asked again, then the unit stays put. Past 3in: `IUnitActionContext.RushCommitted`.
  - `IUnitActionContext`: `HasTeleported`, `RushCommitted`, `IsNotHolding` (= moved or teleported). Charge is
    closed by `RushCommitted`; Shoot is closed the way a Rush closes it (Quick Shot / Quick Shot marks still
    apply); the shoot and melee stages read `IsNotHolding` for "attacker moved". The Move itself is not spent.
  - A Hold-only unit (Immobile) is no longer offered Teleport.
  - The solo AI still stands still on a Teleport offer and the Tactician never picks it, so no AI path
    changed. (AI use of Teleport: after this item, own work item - see #474 notes.)
  - Tests: `Teleport36BandTests` (14). Engine 4698 passed.

  App:
  - `GuiPlaceObjectsResolver`: two rings per model (green to 3in, yellow to 6in - `MoveBandColors`, now the
    movement resolver's source for the same two hues); ghosts and placed models tinted by the band they are
    in; a "Stay within 3in (hold Shift to force)" toggle - a single ghost slides round the inside of the 3in
    ring, a whole-unit drop follows the cursor only as far as every model stays inside
    (`PlacementBandPlan`); a band line in the panel - grey reminder, Rush yellow with the consequence the
    moment any model (placed or under the cursor) is past 3in, red and blocking Done when the placement as it
    stands would end in an enemy's face. A ghost that would do that is red at click time with the reason.
  - CLI resolver prints the two lines and flags a position past 3in; the stage does the judging.
  - Tests: `PlacementBandPlanTests` (7). App suite 4229 passed; headless smoke clean.

  **The Move after a past-3in teleport** (second slice, same day): the unit may still take its Move, and the
  ordinary validator lets a move end inside an enemy's standoff (#206 - normally the unit then charges).
  Charge is closed here, so:
  - `IMovementActionContext.NoChargeNote` (set by `MovementStage` from `RushCommitted`) and the same field
    on `DefineMovementPathRequest`. `DefinePathStage` drops the charge-only reach (hard cap = Rush, per
    model too) and refuses a reply that leaves any model inside a standoff - asked again, then the unit
    holds. `ForcedChargeUtilities.FinalPoses` is the one pose builder for that check and its previews.
  - Movement panel: the note is always up in Rush yellow; the forced-charge line reads "NOT ALLOWED: ...
    teleported beyond 3in and can't charge" instead of promising a charge; Done is gated on the committed
    path. CLI prints the same.
  - Tests: 3 more in `Teleport36BandTests` (17). Engine 4701 passed, app 4229, smoke clean.
  - AI play is untouched: the fixed-budget outcome hash (#474's check - Strategist vs Tactician, RL vs HDF,
    `iters:48`, 4 games, seed 9100) is `B7E5DB927FE8E6F3` on the pre-471 binary and on this one. No pool army
    fields a Teleport unit, so the #474 benchmarks are not affected either.

  **For Chris to hand-verify in the GUI** (nothing here was looked at on screen):
  1. Teleport a Shifter unit: green 3in ring and yellow 6in ring per model; ghost green inside 3in, yellow
     past it; the panel line turns yellow with "Beyond 3in: counts as a Rush - no shooting or charging this
     activation." as soon as a ghost crosses.
  2. Hold Shift (or tick the box): single mode, the ghost stops at the green ring; group mode, the formation
     stops following the cursor at the point the first model reaches its ring.
  3. After a past-3in teleport: Shoot and Charge are greyed in the action menu with the reason; Move is not.
  4. Try to drop a past-3in teleport within 1in of an enemy: red ghost, reason shown, Done disabled if a
     placed set ends up that way. The same spot from within 3in is allowed (it is a charge).
  5. After a past-3in teleport, take the Move: no orange charge band; the yellow note is in the panel; a path
     ending within 1in of an enemy shows "NOT ALLOWED" and Done is disabled.

- 2026-11-04: filed. Code context:
  - Teleport is layered. It sets neither HasMoved nor HasAttacked, can come before or after the move, and adds
    a `TeleportedThisActivation` token. The engine does not record which band was used.
  - The placement UI is `GuiPlaceObjectsResolver.cs`. It draws one reach ring per model (`DrawReachRings`,
    `ReachRingPlan`) and validates against `MaxDistanceFromStartInches`. There is no band colouring and no
    warning text.
  - Normal movement colours ghosts with `FillColorFor`/`LineColorFor(ClassifyBand(...))` in
    `GuiDefineMovementResolver.cs`.

## Decisions

- Engine first (rules gap), then GUI:
  - The placement request carries two radii. A teleport past 3" records a Rush commitment, which gates Shoot
    and Charge and caps any later movement to the Rush budget. A teleport after an Advance caps at 3".
  - The CLI resolver and the AI teleport path need the same constraint.
- ~~Open design question~~ answered 2026-11-13 (Chris): the distance decides, before or after the Move; see
  the dated note. The earlier bullet's "a teleport after an Advance caps at 3in" is superseded by it.
