# 496 — Remove the old-bot measurement switch

**Status**: todo (after the patch notes that quote the number are written)
**Related**: #191 (whole-bot bench 2026-12-25: current bot 54.5% +- 2.8 over 256 games)

## Goal
`UctOptions.Legacy`, `SearchOptions.Legacy`, `TacticianPlanner.Legacy`, `MovementPlanner.Legacy`, the `legacy`
parameters of `MacroActionGenerator.Enumerate` and `TacticianCastAssistResolver`, and `FdgLab bench --old-bot` are
gone, with the engine suite green. They exist only to bench the current bot against the shipped one.

## Notes (newest first)
- 2026-12-25: Filed. Keep it while a second whole-bot bench is still possible; result and method are in the #191
  notes. `RouteAroundUnits` / `bench --no-route-units` is a separate, older switch.

## Decisions

## Outcome
