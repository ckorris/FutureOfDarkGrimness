# 468 — Movement: the orange charge-only band accepts clicks with no explanation; Rush clamp

**Status**: todo (UI fork: needs Chris's sign-off on the clamp control)
**Related**: #312 (ValidateChargeReach), #334 (forced-charge band preview), #417 (3" melee)

## Goal

When a unit's charge reach exceeds its Rush reach, the band between them (orange) is clearly "charge only".
Hovering in it says so before any click. A click there with no enemy in melee reach is refused at click time,
not at Done. The player has a quick way to clamp the move to Rush, like the existing "Stay within Advance".

## Evidence (Chris's 2026-11-04 game, v0.4.1)

Chris: "When your charge range is longer than your rush range, it should not let you click, and there should
be some tooltip text before clicking indicating that you can only move that far if you charge, so it's obvious
what the orange is. Also ... a hotkey in that instance for Rush, or maybe at least a checkbox." The High Elf
Highborn units have charge +2" (the log shows "Highborn changed ... charge range by +2""), and Enhanced
Highborn adds +2" more, so the orange band shows up a lot with this army.

## Notes

- 2026-11-04: filed. Code context (`FdgRaylib/Rendering/Resolvers/GuiDefineMovementResolver.cs`):
  - Three bands: Advance (green), Rush (yellow) and Charge (orange, `ChargeColor`/`ChargeRingCol`), set up
    around :247-264. The Charge band exists only when `hasChargeBand` (charge > rush, ~:472).
  - `ClassifyBand` (~:1948) only picks the colour. Clicks are clamped at
    `cap = advanceOnly ? maxAdvance : maxCharge` (single mode ~:566, group mode ~:830), and the
    `PathTemplate` is built with the charge max (~:368). So a waypoint can go anywhere in the orange band.
  - Nothing objects until Done, when `MovementUtilities.ValidateChargeReach` (engine) refuses any model past
    the Rush budget unless some model ends within 3" of an enemy.
  - On-screen text is only `FormatDistanceSummary` ("charge up to X", ~:1970). There is no hover label on the
    band.
  - The precedent to copy is the `_stayInAdvance` checkbox, "Stay within Advance (hold Shift to force)".
    Hotkeys already used in this resolver: Backspace, R/Shift+R, Tab, G, Ctrl+Wheel. Shift is taken.

## Decisions

- Proposed shape, needs sign-off:
  - (1) A hover label in the orange band: "Charge only - end within 3" of an enemy".
  - (2) Refuse the click (like `ghostOverlaps`) when the ghost there would have no melee contact.
  - (3) A "Stay within Rush" checkbox beside "Stay within Advance", with a held modifier (Ctrl or Alt) as the
    hotkey.
