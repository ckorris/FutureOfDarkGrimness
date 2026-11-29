# 477 — OPR 3.6.1 small batch: Immobile, Fragment / Obliterate / Reap, Ignores Cover / Regeneration renames, description parity

**Status**: in-progress
**Related**: #476 (umbrella), plan `docs/opr-3.6.1-upgrade-plan.md` (section 1 H1/H2/R8/R9/R10, section 3 "#477", D5),
#427 (3.6.0 Immobile/Strider), #431 (3.6.0 weapon rules), #434 (Mind Control once per round), #436 (3.6.0 text parity),
#481 (re-bake - removes the temporary allowances below)
**Branch**: `feature/opr-3.6.1` in both repos.

## Goal

Land the 3.6.1 core / faction-rule deltas that are not part of the two big condition families (#478, #479):

- **A. Immobile** (GF + AoF core, common-rules API): 3.6.0 "May only use Hold actions." -> 3.6.1 "May not move or be
  moved, and may only use Hold actions." Scope per plan D5: an Immobile unit ignores forced moves, does not pile in when
  charged, does not consolidate, and takes no activation-start / end-of-activation reposition moves. Placement is not
  movement (deployment, Ambush, reinforcements, spawning, disembarking, spillout, revive placement unchanged).
- **B. Fragment / Obliterate / Reap** (R8):
  - Fragment: "When attacking units where most models have Defense 4+ to Defense 6+, the target must re-roll successful
    unmodified Defense results of 4-6."
  - Obliterate: "Ignores Regeneration, and when attacking units where most models have Tough(3) or higher, the target
    must re-roll successful unmodified Defense results of 4-6."
  - Reap: "When attacking units that are Shaken or Fatigued, the target must re-roll successful unmodified Defense
    results of 4-6."
- **C. Renames** (R9, text unchanged): Anti-Cover -> Ignores Cover; Anti-Regen -> Ignores Regeneration; Anti-Cover Aura
  -> Ignores Cover Aura ("This model and its unit get Ignores Cover on its weapons when shooting."); Anti-Cover when
  Shooting -> Ignores Cover when Shooting ("This model gets Ignores Cover on its weapons when shooting."); Anti-Cover
  when Shooting Aura -> Ignores Cover when Shooting Aura ("This model and its unit get Ignores Cover on its weapons when
  shooting."). Old names deleted, no aliases.
- **D. Description parity** (R10, H2): Versatile Expert, Unpredictable / Unpredictable Fighter / Unpredictable Shooter,
  Mind Control, AoF Sergeant (texts in the Notes entry that lands them).

Done = every behaviour change has an integration test with a control; descriptions match 3.6.1; both suites green;
`--validate-rules` OK; a scratch import of all 90 3.6.1 snapshots resolves the renamed names.

## Notes

- 2026-11-28: **Slice C (renames) landed** - engine `b476ddb0`.
  - `GdfRuleSupplement.json`: the five definitions renamed in place (Anti-Cover -> Ignores Cover, Anti-Regen -> Ignores
    Regeneration, Anti-Cover when Shooting -> Ignores Cover when Shooting, Anti-Cover Aura -> Ignores Cover Aura,
    Anti-Cover when Shooting Aura -> Ignores Cover when Shooting Aura); both auras' inner grant now names "Ignores Cover
    when Shooting"; the three variant texts say "Ignores Cover". Old names deleted, no aliases. The AoF supplement and
    the catalog never defined any of them.
  - Collision check: no definition named "Ignores Cover", "Ignores Regeneration" or any 3.5 variant ("... in Melee",
    "... Aura", "... when Shooting") survives anywhere - #436 deleted them, and the catalog only uses the words inside
    descriptions (Blast, Rending, Bane, Unstoppable; supplement Demolish, Puncture, Obliterate, Disintegrate), which now
    name real rules again.
  - Tests: `WeaponRules36Definitions` (`IgnoresCover`, `IgnoresRegeneration`), `WeaponRules36ApRuleIntegrationTests`,
    `WeaponRules36SaveRuleIntegrationTests`, the two importer fixtures (`OprListImporterTests`, `OprBookImporterTests` -
    D12), app `WeaponRules36ShippedDataTests` (renamed cases + aura test, and a new
    `TheThreeSixZeroNames_AreGoneFromBothSupplements` x5). `CoverCheckStage` comment.
  - Verify: engine 4714, app 4229 -> 4234, build 0 errors, validate OK 401, smoke exit 0.
  - **Coverage, shipped: Total 30864, Dead 0 - not the Dead Anti-Cover / Anti-Regen references the brief predicted.**
    `--rule-coverage` (and play, and `BookRuleCensusTests`) resolve a book's references against the definitions that
    book EMBEDS, and every shipped book still embeds its 3.6.0 Anti-Cover / Anti-Regen copies, so they still resolve.
    Consequently no shipped-data test went red and **no temporary allowance was needed** (see "#481 must remove").
  - **Coverage, scratch (all 90 3.6.1 snapshots imported outside the repo, 88 books written): Total 30900, Dead 0**
    (was 953 across the 5 renamed names). No Brutal Gunner or other #478 / #479 name shows up.
- 2026-11-28: **Slice B (Fragment / Obliterate / Reap) landed** - engine `03ff54b8`.
  - `GdfRuleSupplement.json`: Fragment's gate `targetMostModelsDefenseInRange` 5..6 -> 4..6 and all three re-rolls
    `onUnmodifiedValue` 5 -> 4; descriptions are the 3.6.1 sentences. No copies elsewhere (AoF supplement inherits the
    GDF names - `TheAofSupplement_InheritsTheseNames_RatherThanRedefiningThem` still holds; nothing in the catalog).
    `AssignWoundsStage` / `CombatMath` read the threshold from the op, so no code changed (two comments updated).
  - Tests: `WeaponRules36Definitions` re-cut; `WeaponRules36SaveRuleIntegrationTests` Fragment block rewritten for 3.6.1:
    Defense 4 re-rolls the saved 4, 5, 6 (2.5); Defense 5 re-rolls the saved 5, 6 at 5+; Defense 3 (the new edge) re-rolls
    nothing; a saved unmodified 3 (Defense 4 unit saving on 3+) stands while a saved 4 is re-rolled; against Defense 6 the
    failed 4 and 5 are not re-rolled. Obliterate and Reap cases now carry a saved 4 (or 3 and 4) so 4-6 vs 5-6 is
    visible. `WeaponRules36ConditionTests`' Fragment band -> 4..6. App `WeaponRules36ShippedDataTests` re-pinned.
  - Verify: engine 4712 -> 4714 passed, app 4229, build 0 errors, validate OK 401, shipped coverage Dead 0, smoke exit 0.
  - **Reaches play with the re-bake, not before.** Every shipped `.fdgbook` embeds its own copy of the supplement
    definitions it references (`BookRuleSupplement.Apply` at import), and play, the glossary and `--rule-coverage` read
    those copies. Alien Hives, AoF Ogres and AoF Vampiric Undead still embed the 3.6.0 Fragment (5-6) until #481
    re-bakes them (or an `--apply-rules` pass, the #380 precedent); this item does not touch the books, per the brief.
    Immobile is a catalog (core) rule and is live now.
- 2026-11-28: **Slice A (Immobile) landed** - engine `a7e88cee`.
  - Mechanism: a second Immobile entry, `Effect.CannotBeMoved` at `Lifecycle_OnCapabilityQuery` ->
    `RuleOperation.ForbidBeingMoved` (a `CapabilityOperation`), read by one query,
    `CapabilityRuleQueries.MovementForbiddenBy(unit, evaluator)` (alias-aware rule name or null; `CanBeMoved` is the
    yes/no). No name checks: any rule authoring the op is honoured (test `TheQuery_ReadsTheOperation_NotTheName`).
  - Seams that ask: `GameOperationServices.MoveUnit` (every triggered move - Mind Control, Deep Hypnosis, Seductive
    Invocation, Harassing / Hit & Run / Guerrilla, the 3.6 activation-start move family), `PileInStage`,
    `ConsolidateStage`, `RepositionPlacement.OfferFromOperations` (activation start and end; the deploy-time call passes
    `atDeployment: true` and is not refused). Each refusal logs one ASCII line, e.g. "Drop Pod is Immobile (may not move
    or be moved) - it is not moved." / "- it does not pile in." / "- it does not consolidate." / "- it does not
    reposition."
  - AI: `SpellValuation.TargetValue` prices a move-only spell (bare `TriggeredMove`, or `MoraleTestThen` whose failure
    is a `TriggeredMove`) at 0 on a unit that cannot be moved.
  - Catalog description is the 3.6.1 sentence; `CoreRuleDescriptions36Tests` gained a 3.6.1 case,
    `StriderImmobile36RuleTests` re-pinned.
  - Tests: new `Immobile361RuleIntegrationTests` (13 cases: catalog shape, op-not-name, Mind Control refused + logged,
    own triggered move refused, activation repositions refused in both shapes, controls offered, deploy-time reposition
    still offered, the real `MeleeStage` graph with an Immobile defender - no pile-in, the strike-back still kills the
    charger, no consolidation - and its plain control, the Tactician spell value); `VanguardRuleIntegrationTests` +1
    (an Immobile Vanguard unit is deployed and still offered the deploy-time reposition); `AmbushRuleIntegrationTests`
    +1 (an Immobile unit still arrives from Ambush). Mutation check: replacing the new catalog entry's effect made 8 of
    them fail, as expected. `WoundTestContext` / `TriggeredMoveTestContext` gained an optional `textOutput` so a test can
    read the log.
  - Verify: engine 4696 -> 4712 passed (1 skipped, unchanged), app 4229 -> 4229, `dotnet build` 0 errors,
    `--validate-rules` OK 401, shipped `--rule-coverage` Dead 0, headless smoke exit 0 with `Game result:` and
    `Replay saved to:`.
- 2026-11-28: Baselines before any change: engine 4696 passed / 1 skipped (4697), app 4229 passed;
  `--validate-rules` "OK: 401 definitions, no problems."; shipped `--rule-coverage` Total 30864, Dead 0; scratch import of
  the 90 3.6.1 snapshots (88 books written; Wormhole / Rift Daemons are 0-unit parents) Total 30900,
  Dead 953 across 5 names: Ignores Cover 850, Ignores Regeneration 94, Ignores Cover when Shooting 5, Ignores Cover Aura 2,
  Ignores Cover when Shooting Aura 2. Brutal Gunner does not show as Dead: in the 3.6.1 data it appears only in the
  books' `specialRules` definitions (DAO Union checked: all 6 mentions), which the importer does not read; no unit
  references it by name. Targeting Visor / Buccaneer are #478's.

## Decisions

Reviewed by exception. The ones I am least sure of are marked **(flag)**.

- **D1 One capability query, at the capability hook.** The "may not be moved" answer lives at
  `Lifecycle_OnCapabilityQuery` (a `CapabilityOperation`, kept out of the game log) rather than beside
  `RestrictActions` at `Activation_OnActionChoice`: forced moves happen outside the unit's own activation, and a
  standing property of the unit is what the capability family is for (Transport, Re-Deployment, Instinctive). It reads
  the unit's models too, like every capability query, so a joined hero carrying Immobile would pin the whole unit. The
  action-restriction half still reads the unit only; nothing in the corpus can tell the two apart (the only Immobile
  units are GDF Drop Pods, single models).
- **D2 Gate at the seams, not per rule.** `GameOperationServices.MoveUnit` is the one funnel for every triggered move,
  so one check covers spells, abilities, the post-combat family and the 3.6 activation-start move family; pile-in,
  consolidation and the reposition fold each get the same query. Nothing is filtered at target selection.
- **D3 (flag) Mind Control-style effects may still TARGET an Immobile unit.** The text is "pick one enemy unit ...,
  which must take a Morale Test. If failed you may move it": the pick and the test are legal, only the move is refused
  (logged), and the once-per-round marker is not spent because nothing moved. Alternative: drop Immobile units from the
  eligible targets - rejected as rules-wise unsupported, and it would hide the reason from the player.
- **D4 The unit's own triggered moves are refused too** (Harassing / Hit & Run / Guerrilla, or a granted Bounding):
  "may not move" covers the unit's own free moves as well as forced ones.
- **D5 (flag) Activation-time repositions are refused in BOTH shapes** - the 3.6 move (`AsMove`) and the older
  placement shape a saved list can still carry ("place all models anywhere fully within D3"") - because at activation
  time either one is the unit moving. The deploy-time reposition (Vanguard / Fanatic / Drakesworn, "may be placed ...
  after this model is deployed") is part of placing the unit and stays (`atDeployment: true`). If Chris reads the old
  placement shape as placement, that one line in `OfferFromOperations` flips.
- **D6 A charged Immobile defender fights with what is already in range.** No pile-in; `DetermineInRangeDefendersStage`
  still picks every model within 3", and the charger has moved into contact itself, so the melee resolves normally.
- **D7 Consolidation is refused for whichever side would consolidate** (a wipeout survivor in either seat, or the
  disengaging attacker), with a log line.
- **D8 AI.** The Tactician's spell valuation prices a move-only spell at 0 on an unmovable target. Nothing else
  needed changing: the Tactician never uses Mind Control-style before-attack abilities (it only takes the Spell Drain
  shape, #442); `CombatMath` already assumes every living defender strikes "post pile-in", which is exact for a single
  model in contact (all corpus Immobile units). The solo-rules AI casts the first castable spell by fixed policy
  (`AiChooseSpellResolver`) and was not changed - it can still waste a Seductive Invocation on a Drop Pod, which is
  now logged as refused.
- **D9 Log wording**: "<unit> is <rule> (may not move or be moved) - <outcome>." worded once in
  `CapabilityRuleQueries.DescribeRefusedMove`; the rule name is the alias-aware one.

## Deferred

- Nothing from slice A.

## GUI hand-verify (owner)

- [ ] Cast Mind Control (or Seductive Invocation / Deep Hypnosis) at a Drop Pod: the Morale Test is shown, a failed
  test produces "... is Immobile (may not move or be moved) - it is not moved." and no move overlay opens.
- [ ] Charge a Drop Pod: no pile-in, the melee resolves, the pod does not consolidate if it wins.
- [ ] A Drop Pod still deploys normally and arrives from Ambush.
- [ ] Rule hover / glossary shows the 3.6.1 Immobile sentence.

## Outcome

(open)
