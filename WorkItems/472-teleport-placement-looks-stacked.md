# 472 — Teleport placement draws the vacated bases solid under the new ones, so models look stacked

**Status**: implemented 2026-11-10 (faded-outline fix); awaiting GUI hand-verify
**Related**: #214 / #269 (reposition placement), #471 (Teleport 3.6 split), #366 (real same-unit stacking, snake)

## Goal

Find out why Chris saw a Shifters model ("a leader") stacked on another at the end of his round-4 move, and
make sure no model is ever drawn on top of another unless it really overlaps.

## Evidence (Chris's 2026-11-04 game, v0.4.1)

Replay `replay-20261105-003847-High-Elf-Fleets-vs-Lightning-Ladies.fdgreplay`, R4 A02. The 11-model Shifters
(with joined Elven Noble hero, model `5e3ccb`) moved 5.6" (#266) and then teleported (#268); the activation
then auto-passed. Chris: "ended with a leader somehow stacked on top of another model. Maybe it was like that
before, not sure."

**The engine state never had an overlap.**

- Cuts at #264, #266-#269 and end, plus every Shifters move/teleport in R2-R4 (#100-#103, #155-#170,
  #184-#200, #215-#219), were checked model against model, same-unit and cross-unit. Nothing overlapped.
- Spacing stayed about 1.05-1.09" centre to centre on 0.49" radius bases.
- `--replay --verify` passes.
- So the stack was something drawn, not real positions.

## Notes

- 2026-11-10: fix landed (app-side). Chris picked the faded-outline option. New `IVacatingModelSource`
  (`IsVacating(model)`, matched by model ID, not reference, for #309 networked clients), implemented by
  `GuiPlaceObjectsResolver` (true once the model has an entry in `_placed`) and routed by
  `GuiResolverOverlay.ActiveVacatingSource` (pending resolver only). `RaylibRenderer.DrawModels` draws a
  vacating model's real base as a 1px outline in the player colour at alpha 110, with no fill, heading or hero
  star. `DrawActiveUnitSpotlight` skips its halo, because a halo on the old spot would make it read as a live
  base again. Off-table placements (deployment, Ambush, spillout) are untouched: their units are not on the
  battlefield, so nothing was drawn there before either. Tests: `VacatingModelSourceTests` (6). App suite
  4213/0, build clean, headless smoke exit 0.
  - **Hand-verify:** `--replay replay-20261105-003847-High-Elf-Fleets-vs-Lightning-Ladies.fdgreplay --at 267
    --make-save t.fdgsave`, then `--scenario t.fdgsave`, Teleport the Shifters as a group about 5" left. Before
    Done, each old spot should be a faint outline with no star, and the cyan new bases should be solid. After
    Done, the outlines should be gone and the units drawn normally.
  - The cause is still inferred, not confirmed: Chris did not say whether the stack vanished after Done. If he
    sees a stack again with this build, reopen and audit the #266 move-planning draw (see below).
- 2026-11-04: filed. Most likely mechanism (medium-low confidence):
  - The #268 teleport was one rigid group drop. Every model shifted by (-5.33, +1.80), which is
    `DrawGroupDeploy`'s current-shape option in `GuiPlaceObjectsResolver.cs`.
  - During a teleport, the models' real positions are not written until the whole placement is accepted. The
    placement screen keeps drawing every model's old base solid. `DrawPlacedSoFar` only adds cyan bases at the
    new spots, and the renderer has no "being repositioned" state.
  - #269 deliberately allows new spots on top of the unit's own old spots. So from the drop until Done there
    are 22 bases on screen.
  - Old `bdcbb7` at (41.18,23.44) sits 0.41" under new `40db9b` at (41.08,23.84), which looks exactly like one
    model stacked on another. That was the last screen of Chris's activation before the AI went.
- Ruled out:
  - PresentationPlayer overrides: they exist only during move and death animations and are dropped at
    `Finish`.
  - A hero star offset: it is centred on the hero's base.
- Not audited: drawing during `GuiDefineMovementResolver` planning of the #266 move.
- Repro: `--replay <file> --at 267 --make-save t.fdgsave`, then `--scenario t.fdgsave` and teleport the unit as a
  group about 5" left.

## Decisions

- Proposed fix (app-side, ~20-40 lines plus a pure test): while a reposition placement has models placed, draw
  their real bases as faded outlines (an `IsVacating(model)` hook on `GuiResolverOverlay` that the model loop
  reads). Alternatively, draw a faded origin marker plus a thin line from each placed model's start. Either way
  the old/new pairs read as a move, not a stack.
