# 468 — Movement: the orange charge-only band accepts clicks with no explanation; Rush clamp

**Status**: implemented 2026-11-10; awaiting GUI hand-verify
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

- 2026-11-10: implemented after Chris's sign-off (see Decisions).
  - Engine: `MovementUtilities.ValidateChargeReach` is split into two public halves, `IsPastRush` and
    `AnyModelEndsInMeleeReach`, so the GUI's click gate asks the same question with the same tolerance as the
    Done gate. No behaviour change in the validator. 3 new tests in `ChargeReachValidationTests`.
  - App: new `ChargeBandGate` (pure, tested): `MoveCap` (Advance beats Rush beats charge), and
    `RefusesPendingStep` (committed plan + the pending step -> refused when a stepping model ends past its own
    Rush budget and no model of the unit ends within melee reach).
  - `GuiDefineMovementResolver`, single mode: a ghost past Rush shows a label over it. Legal: orange "Charge
    only / Past Rush range - this move is a charge". Refused: red ghost, red "Charge only / A model must end
    within 3\" of an enemy", and the click does nothing (folded into `ghostOverlaps`).
  - Group mode: the same test over the whole formation step, one label at the formation centre; refused
    phantoms in the charge band draw red and the click does nothing.
  - New "Stay within Rush (hold Ctrl to force)" checkbox under "Stay within Advance", shown only when some
    model of the unit has charge > Rush (asked per model, #093). Resets each Resolve, like the Advance one.
    Ctrl+Wheel still cycles formation; the clamp applies while Ctrl is down.
  - Order matters in single mode: the model that makes contact has to be placed first, then others may follow
    into orange. Undoing the contacting model's waypoint afterwards leaves the others past Rush; Done still
    catches that (unchanged).
  - Not touched: the CLI movement resolver (still validates at submit), and the #280 remote preview.
  - Tests: `ChargeBandGateTests` (9).
  - **Hand-verify** (a Highborn unit, e.g. the 2k High Elf Fleets list):
    1. Move screen shows the "Stay within Rush" checkbox; a unit with charge == Rush does not.
    2. Hover the orange band away from enemies: red ghost + red label, click does nothing.
    3. Hover orange within 3" of an enemy: orange label, click places.
    4. Single mode: place a contacting model, then a rear model into orange away from the enemy: accepted.
    5. Tick the checkbox, or hold Ctrl: the ghost stops at the Rush edge. Shift still stops at Advance.
    6. Group mode: same refusal and label for the whole formation.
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

- 2026-11-10, Chris: (a) refuse the click unless the UNIT has contact (this ghost or an already-placed model
  within 3" of an enemy) - the engine's rule, not the stricter per-model one; (b) checkbox + hold Ctrl.
- Original proposal:
  - (1) A hover label in the orange band: "Charge only - end within 3" of an enemy".
  - (2) Refuse the click (like `ghostOverlaps`) when the ghost there would have no melee contact.
  - (3) A "Stay within Rush" checkbox beside "Stay within Advance", with a held modifier (Ctrl or Alt) as the
    hotkey.
