# 471 — Teleport 3.6: 3" with Advance/Charge, 6" with Rush. Engine allows a flat 6"; placement has no band colouring

**Status**: todo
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
- Open design question for Chris: when the teleport comes *before* the move, the action isn't chosen yet.
  Either the 3"/6" choice commits the action (proposed), or the player declares the action first.
