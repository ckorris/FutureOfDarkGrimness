# 470 — Spent Spotter markers apply to one weapon only; the rule gives the bonus to the unit's whole attack

**Status**: implemented 2026-11-10 (engine); awaiting GUI hand-verify. Holy Rage check deferred (see notes)
**Related**: #100 (#14b marker family), #465 (zero-hit spend prompt, fixed), #434 (3.6 Tag tokens)

## Goal

When a unit removes Spotter markers from its target, the bonus applies to **every weapon of that unit
attacking that target in the same attack** (one shooting action, or one melee). It does not apply only to the
weapon whose save roll happened to prompt first. Weapons split onto a different target use that target's own
markers.

## Rules check

Piercing Spotter text (GdfRuleSupplement, 3.6): "When attacking, friendly units may remove tokens from their
target before rolling to block to get +AP(X) **on their weapons**, where X is the number of removed tokens."

- "Their weapons" is plural, and in OPR a unit's shooting is one attack resolved weapon group by weapon group.
  So the removed tokens buy +AP(X) for all of the unit's weapons against that target.
- Chris's assumption ("applied to all shots from that unit that turn") is right as far as one attack goes.
- The bonus does not carry into a second attack in the same activation, such as a later strike-back. There is
  at most one shooting action per activation anyway.
- Precision Spotter (+X to hit) has the same wording, so it gets the same treatment.

## Evidence (Chris's 2026-11-04 game, v0.4.1)

Replay `replay-20261105-003847-High-Elf-Fleets-vs-Lightning-Ladies.fdgreplay`, R2 #104-#107: the 11-model
Shifters shot the Assault Walker, which carried 1 Piercing Spotter AP marker (placed at #062).

- #104 Phaser Blaster: prompt at #105, "Spend 1 marker(s)". The save log shows `markers +1`.
- #106 Burst Phaser Blasters, same target, same action: `markers +0`.
- #107 Heavy Phaser Blaster: `markers +0`. **It should have been +1 for both.**
- Same pattern at R2 #160-#161 and R3 #189-#190.

## Notes

- 2026-11-10: fix landed (engine).
  - New `MarkerSpendLedger` on `CombatActionContext`, beside `ParryBudget` and with the same lifetime: one per
    attack, a strike-back gets a new context, and `SwapCombatRoles` (Counter) resets it.
  - The ledger reaches every weapon attack through the new `ICombatMetadata.MarkerSpends`, set by
    `ConsumeAttackIntoContext` for shooting and melee alike. `TargetMarkerSpend.ConsumeNet` takes it as an
    optional parameter.
  - The first weapon group's prompt is recorded per (defender, roll kind). Later groups against the same target
    fold the same bonus, with no prompt and no further removal, and log "Markers removed from X earlier in this
    attack".
  - Covers Spotter markers (any count) and 3.6 Tag tokens (one per attack). Both rules say "on their weapons",
    as the supplement text confirms.
  - "Spend 0" is recorded too. Otherwise a later weapon could be asked again and take the bonus alone.
  - Persistent Target markers are unchanged: they still count on every roll.
  - The #465 zero-hit skip still records nothing, so the first weapon that scores hits asks.
  - Paths with no context (spell damage, Impact hits, synthetic hits) pass no ledger and still ask per roll.
    Each of those is its own attack.
  - AI: the `CombatMath.MarkerNet` mirror (#442) already gave the bonus to each volley. Only its comment changed:
    it was an approximation and now matches the engine exactly.
  - Tests: `MarkerSpendPerAttackRuleIntegrationTests` (7). They drive a real `CombatActionContext` plus the hit
    and save stages, one weapon group at a time. Mutation-checked: dropping the ledger from
    `ConsumeAttackIntoContext` turns 4 tests red, and the split-fire, new-attack and role-swap pins pass either way
    by design.
  - **Hand-verify:** load `--replay replay-20261105-003847-High-Elf-Fleets-vs-Lightning-Ladies.fdgreplay --at 103
    --make-save t.fdgsave` and play the Shifters' shot at the Assault Walker. Expect one spend prompt, and a
    `markers +1` save log line for all three weapons.
  - **Deferred:** the Holy Rage "next time they shoot" Piercing Marksman grant (below). It is a separate
    mechanism (`GrantedRollModifiers` one-shot consumption, not markers), and calling it a bug first needs the
    R4 #303 distance check. Not looked at in this pass.
- 2026-11-04: filed. Code context: `TargetMarkerSpend.ConsumeNet` is called per weapon fire, from
  `DetermineSaveRollsNeededStage` (AP) and `DetermineHitRollStage` (hit), and removes the tokens there. Nothing
  remembers the spend for the rest of the action.
- Fix shape: record the spent net on the attack action (per defender), for example a per-activation token or
  attack-scoped state keyed by (attacker, defender, roll kind). Later weapon fires in the same action fold that
  net without prompting again. The AI's `CombatMath` mirror (#442) needs the same per-attack fold.
- Related check while in there: Holy Rage's "next time they shoot" Piercing Marksman grant. At R4 #303 it was
  logged "grant is spent" on the first weapon (Heavy Machinegun), and the second weapon (#305 Battle Rifle)
  showed `Rending/save mods 0`. If the grant is meant to cover the whole next shooting action, it has the same
  per-weapon bug. Piercing Marksman also needs the target over 9" away, which the log does not show, so check
  the distance before calling it a bug.
