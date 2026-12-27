# 477 — OPR 3.6.1 small batch: Immobile, Fragment / Obliterate / Reap, Ignores Cover / Regeneration renames, description parity

**Status**: awaiting GUI hand-verify (all four slices landed 2026-11-28; checklist at the bottom). Owner review asked on
D3, D5, D14, D15, D19 and D22.
**Related**: #476 (umbrella), plan `docs/opr-3.6.1-upgrade-plan.md` (section 1 H1/H2/R8/R9/R10, section 3 "#477", D5),
#427 (3.6.0 Immobile/Strider), #431 (3.6.0 weapon rules), #434 (Mind Control once per round), #436 (3.6.0 text parity),
#439 (spell grammar), #481 (re-bake - makes the supplement changes below reach play).
Engine `a7e88cee` (A), `03ff54b8` (B), `b476ddb0` (C), `0c4ac7a9` (D), `e13b8af0` (review follow-up); superproject
`e6e25c1`, `88a208c`, `91ddf69`, `60f571b`, and the follow-up commit that carries this line. Review follow-up D17-D25.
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

- 2026-11-28: **Review follow-up (independent review of slices A-D)** - engine `e13b8af0`. Each finding was checked in the
  code first; all were real.
  - (a) **Deploy-time triggered move was refused.** `RuleValidator.IsWholeUnitSelfEffect` accepts a self `TriggeredMove`
    at `Deployment_OnUnitDeployed`; `DeployUnitStage` ran it through `AbilityEffectChoice.Resolve` ->
    `GameOperationServices.MoveUnit`, which refused an Immobile unit, while the placement form was allowed. Now
    `GameOperationServices(ctx, atDeployment)` skips the refusal, `AbilityEffectChoice.Resolve(..., atDeployment)` passes it,
    `DeployUnitStage` sets it, and `RepositionPlacement.OfferMove` carries it too (D17). Test:
    `VanguardRuleIntegrationTests.ADeployTimeTriggeredMove_IsOfferedToImmobileAndPlainUnitsAlike` (x2). No shipped rule
    has the shape.
  - (b) **Cost paid before the refusal.** `ReconcileEndOfActivationStage` resolved Dash (spent its once-per-round, logged
    "X applies.") before `OfferFromOperations` refused; `ActivationStartStage` asked "Use X on Y?" for a self move ability.
    New `RepositionPlacement.OnlyMovesTheBearer(ability)` (activation / deploy reposition effects, or a self-targeted
    `TriggeredMove`) and `WithoutRefusedMoves(ctx, unit, offers)`, which drops those offers for a unit
    `MovementForbiddenBy` names (one Debug line per rule; the query is only asked when some offer is a bearer move).
    Applied at activation start, end of activation and the before-attack offers in `ChooseActionStage` (D18).
  - (c) **Wolf Drop Pod rolled and lost its back-out.** `ResolvePassiveEntries` evaluated Wolfborn (rolling the D3 inside
    `Effect.RepositionAtActivation.Apply`) and called `MarkIrreversibleAction()` before the refusal. Now the stage asks
    `MovementForbiddenBy` once, passes `ActivationStartContext(unit, MovementForbidden: true)`, and the effect emits
    nothing for it, before the roll; with no other ops the activation stays reversible. Not logged at all (D19).
  - (d) **`CannotBeMoved` alone left the unit free to walk.** Chose the validator: `RuleValidator.ValidateAuthoring`
    refuses a rule that authors `cannotBeMoved` without a `restrictActions` entry at `Activation_OnActionChoice` allowing
    no Advance / Rush / Charge (D20). Test `TheValidator_RejectsCannotBeMoved_WithoutAHoldRestriction`.
  - (e) **Unclassified paths.** Embark: the offer was not gated on allowed actions, so an Immobile unit in contact with a
    transport was offered Embark (pre-#477 gap). Now gated like Teleport: no Advance / Rush / Charge allowed -> no Embark,
    not even greyed (D21). `RedeployAsAmbush` (Ambush Re-Deployment): classified as placement, unchanged (D22, flag).
  - (f) Tests (all in the engine): multi-model Mind Control target; a three-model Immobile charge target whose third model
    is over 3" away (only the two in range strike, nothing moves) plus its plain control (the far model piles in and
    strikes); end-to-end `ActivationStartStage` with a Wolfborn-shaped passive (no die rolled, no request, still
    reversible, no log) and a Sprint-shaped "you may" move ability (no Yes/No, cost unspent), each with a plain control;
    `ReconcileEndOfActivationStage` with a Dash-shaped ability (nothing resolved, the round not spent) and its control;
    Harassing through `PostCombatMoveGate` (`PostCombatMove_ImmobileUnit_NotOffered`, nothing in the player log);
    disembarking from an Immobile transport; Embark refused; a plain control for the own-triggered-move case.
    `StriderImmobile36RuleTests.TheDescriptions_AreTheCore360Wording` renamed
    `TheDescriptions_AreTheCoreWording_Strider360_Immobile361`. App: the Sergeant parity test compares `Activated` too;
    `TheCommandGroup_IsOneDefinitionForBothSystems` renamed `..._ExceptSergeant` and asserts Sergeant is the one AoF
    redefinition (its body is pinned by `Sergeant_TheAofCopy_IsTheGdfBody_UnderTheAof361Text`).
  - Mutation check: turning off each new guard in turn (offer filter, passive skip, deploy flag, post-combat gate, Embark
    gate) failed exactly the tests written for it (2, 1, 1, 1, 1).
  - (g) **Unpredictable texts are live now, not after #481.** Verified: the 41 books that use the Unpredictable family
    reference it as `"kind": "core"` (catalog-resolved); only four "... Mark" helpers are embedded. The hand-verify list
    is corrected below, and so are D5 / D7.
  - Verify: engine 4714 -> 4730 passed (1 skipped), app 4236 -> 4236, build 0 errors, `--validate-rules` (both) OK 401,
    shipped coverage Total 30864 / Dead 0, smoke exit 0 with `Game result:` and `Replay saved to:`.
- 2026-11-28: **Slice D (description parity) landed** - engine `0c4ac7a9`. Texts taken from the 3.6.1 book snapshots'
  `specialRules` (identical across GDF and AoF) and, for Sergeant, the AoF core PDF:
  - Unpredictable / Unpredictable Fighter / Unpredictable Shooter (catalog): "{When attacking | When in melee | When
    shooting}, roll one die and apply one effect to all models with this rule: on a 1-3 they get AP(+1) on their
    weapons, and on a 4-6 they get +1 to hit rolls instead." Behaviour already matched: a spell's attack carries
    `EUnpredictableBranch.None` (the branch is rolled only in `CombatActionContext`), so the AP arm never reached spells.
  - Versatile Expert (GDF supplement): "When this unit is activated, pick one effect: until the end of the activation all
    models with this rule in this unit either get AP(+1) on their weapons, or get +1 to hit rolls." Behaviour already
    matched (the AP helper is `isNotSpell`-gated; a hit-roll bonus only meets weapon attacks). The two engine-authored
    helper texts follow (D13).
  - Mind Control (GDF supplement): "Once per activation, before attacking, pick one enemy unit within 18" in line of
    sight, which must take a Morale Test. If failed you may move it by up to 6" in a straight line in any direction. Each
    unit may only be moved once per round in this way." Behaviour unchanged: #434's key was always per target unit (D16).
  - Sergeant (AoF): "This model gets AP(+1) on its weapons when attacking." (AoF Core Rules v3.6.1; the 3.6.1 GDF AND
    AoF book snapshots still print "This model gets AP(+1) when attacking."). An AoF-only redefinition with the GDF body
    (D14); `AofSweep36ShippedDataTests` names it as the one exception to "the AoF file shadows no GDF definition" and
    gained `Sergeant_TheAofCopy_IsTheGdfBody_UnderTheAof361Text`; Banner / Musician stay shared.
  - **Found and fixed (importer):** Deep Hypnosis and Seductive Invocation say "Each unit may only be moved once per
    round in this way." in 3.6.1. `OprBookImporter.OncePerRoundMoveClause` matched only the 3.6.0 "Units may only ...",
    so the re-bake would have imported both spells WITHOUT the once-per-round limit, silently (the scratch import showed
    `oncePerRoundKey: null` for both). It now accepts either wording (D15); the scratch re-import keys both by spell
    name. `OprBookImporterTests.Import36_SpellGrammar_...` gained Deep Hypnosis in the 3.6.1 wording (18 -> 19 spells).
  - Verify: engine 4714 passed / 1 skipped, app 4234 -> 4236, build 0 errors, `--validate-rules` (both) "OK: 401
    definitions, no problems." (the AoF file alone still reports its 4 pre-existing cross-file grants, 74 -> 75
    definitions), shipped coverage Total 30864 / Dead 0, scratch coverage Total 30900 / Dead 0, smoke exit 0 with
    `Game result:` and `Replay saved to:`.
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
  placement shape as placement, that one line in `OfferFromOperations` flips. Caveats (review follow-up): the deploy
  exemption now covers a deploy-time triggered move too (D17); an activation-time move ABILITY is not even offered to
  an Immobile unit (D18), and a PASSIVE one (Wolfborn) produces nothing, silently (D19) - the refusal log line only
  remains for the paths that still reach `OfferFromOperations` / `MoveUnit` some other way.
- **D6 A charged Immobile defender fights with what is already in range.** No pile-in; `DetermineInRangeDefendersStage`
  still picks every model within 3", and the charger has moved into contact itself, so the melee resolves normally.
- **D7 Consolidation is refused for whichever side would consolidate** (a wipeout survivor in either seat, or the
  disengaging attacker), with a log line. Caveats: "the disengaging attacker" is whoever sits in the `AttackingUnit` seat
  when consolidation runs, and after a Counter / Unwieldy role swap that was the CHARGED unit, not the charger - the
  pre-existing role-swap bug filed and fixed as #485 (engine `087dbfed`): the disengaging unit is now the charger, so
  this check is asked about the right unit. And shipped Drop Pods
  carry no melee weapon, so in real play an Immobile unit never wins a wipeout; the refusal is exercised by tests only.
- **D8 AI.** The Tactician's spell valuation prices a move-only spell at 0 on an unmovable target. Nothing else
  needed changing: the Tactician never uses Mind Control-style before-attack abilities (it only takes the Spell Drain
  shape, #442); `CombatMath` already assumes every living defender strikes "post pile-in", which is exact for a single
  model in contact (all corpus Immobile units). The solo-rules AI casts the first castable spell by fixed policy
  (`AiChooseSpellResolver`) and was not changed - it can still waste a Seductive Invocation on a Drop Pod, which is
  now logged as refused.
- **D9 Log wording**: "<unit> is <rule> (may not move or be moved) - <outcome>." worded once in
  `CapabilityRuleQueries.DescribeRefusedMove`; the rule name is the alias-aware one.
- **D10 The books were not touched, so B, C and D reach play with #481.** Every shipped `.fdgbook` embeds the
  supplement definitions it references and play reads those; re-embedding now (`--apply-rules`, the #380 precedent)
  would be the brief's forbidden book edit and is #481's re-bake anyway. Immobile (a catalog rule) is live now.
- **D11 No temporary allowances.** The brief expected shipped-data tests to go red on the renames; none did, because
  `BookRuleCensusTests`, `--rule-coverage` and play all resolve a book against its own embedded copies, which still
  carry the 3.6.0 names. Nothing was weakened; "#481 must remove" is empty.
- **D12 The two importer fixtures were renamed too.** `OprListImporterTests.ListJson36` and
  `OprBookImporterTests.HighElfExcerpt36` are trimmed 3.6.0 captures; their "Anti-Cover" became "Ignores Cover" (same
  rule id, a comment says so) so no live test literal names a deleted rule. The tests pin Assault-as-one-entry and
  cost handling, which the rename does not touch. Leaving them verbatim was the alternative.
- **D13 The Versatile Expert helper texts follow the new wording** ("AP(+1) on their weapons, for this activation.",
  "+1 to hit rolls, for this activation."). They are engine-authored helper descriptions, not OPR text.
- **D14 (flag) Sergeant: an AoF-only redefinition rather than rewording the shared one.** Only the AoF core PDF changed;
  GDF has no core Sergeant and its books keep the old sentence. Core text outranks book text (3.6.0 plan ground rule 5),
  and `AofSweep36ShippedDataTests` already named "a future AoF-only divergence of a shared name" as the #375 C9 mechanism,
  so the AoF file carries the same body under the AoF text and a test pins the bodies equal. Alternative: reword the
  single shared definition (GDF then reads AoF's wording, meaning identical) - one line to revert to if preferred.
- **D15 (flag) The importer accepts both once-per-round wordings.** A tolerant parse of one sentence (like the
  `(?: on (?:its|their) weapons)?` the grammar already has), not a version switch: re-importing a 3.6.0 snapshot for a
  diff stays correct. If 3.6.0 text should stop parsing, drop `units|` from the regex.
- **D16 Mind Control needed no behaviour change.** "Each unit may only be moved once per round in this way" is what
  #434 built (a per-target stamp keyed on the rule); only the text moved.

- **D17 Deploy-time moves are placement in either form.** The owner ruling keeps deploy-time repositions possible, so
  the exemption follows the occasion (deployment), not the effect type: `GameOperationServices` carries an
  `atDeployment` flag set only by `DeployUnitStage` (and `OfferMove` from the deploy fold).
- **D18 Abilities that only move the bearer are not offered to an Immobile unit** at activation start, end of activation
  and before attacking - so no "Use X?" prompt, no cost spent, no "X applies." line. Classified by EFFECT
  (`RepositionAtActivation`, `RepositionOnDeploy`, self `TriggeredMove`), never by rule name. One Debug line per dropped
  rule. A multi-ability "pick one effect" rule loses only its move options. Deployment does not filter (D17).
- **D19 (flag) A passive activation-start move on an Immobile unit is silent.** No player-log line at all: the Wolf
  Drop Pod would otherwise print a refusal every activation for a rule it can never use. The rule trace (`--trace-rules`)
  still shows the entry firing; it just produces nothing. Alternative: one player-log line per activation.
- **D20 The validator, not an implication.** `CannotBeMoved` must be paired with a Hold-only `RestrictActions` in new
  data (`ValidateAuthoring`, the authoring gate - army load is unaffected, old files still open). Making the op imply the
  restriction would put two rule answers behind one op and add a capability evaluation to
  `ActionRestrictionQueries.AllowedActions`, which the Tactician calls constantly.
- **D21 No Embark for a unit held to Hold.** Entering a transport is the end of a move action, so "may not move ... may
  only use Hold actions" closes it; gated on the allowed-action set (the Teleport precedent), so Cumbersome (Hold or
  Advance) can still embark. Not offered rather than greyed. This also fixes the pre-#477 gap the review noted.
- **D22 (flag) Ambush Re-Deployment is placement.** `RedeployAsAmbush` takes the unit off the table into reserve and it
  later arrives by Ambush placement; no path is moved, so it stays allowed for an Immobile unit (Ambush arrival is
  explicitly placement in plan D5). No shipped Immobile unit has the rule. Judgment call - removing a Drop Pod from the
  table could be read as "being moved".
- **D23 Harassing / Hit & Run / Guerrilla are gated at `PostCombatMoveGate`**, beside the Shaken gate, Debug-logged and
  budget kept, so a refused own post-combat move does not reach the player log after every attack (D19's reasoning).
  Forced moves by an enemy still log their refusal visibly (the caster chose to try).
- **D24 Disembarking from an Immobile transport is unchanged** - it places the passenger; the pod stays put (test).
- **D25 Remaining refusals by design**: pile-in still logs "does not pile in" (the charging player sees why the target
  did not move), and Mind Control-style forced moves still log "it is not moved".

## Notes for #481/#482

- Once the books are re-baked, a 3.6.0 list that does NOT embed its rule definitions (one too old to carry them) would
  report "Anti-Cover" / "Anti-Regen" (and the three variants) as **Unimplemented** rather than **OutdatedList**:
  `BundledBookRulebook.Defines` answers from the bundled supplement files, and the old names are gone from them. #482's
  re-forge and notice work should expect that classification for those five names (or teach `Defines` the 3.6.0 -> 3.6.1
  renames if the OutdatedList wording matters).
- After the re-bake, AoF books embed the AoF Sergeant copy (D14) and GDF books the GDF one; Deep Hypnosis / Seductive
  Invocation must come out keyed by spell name (D15).

## Deferred

- Nothing in #477's scope was deferred. Out of scope by the brief: the "closest valid target" / "haven't moved" families,
  Targeting Visor / Buccaneer / Brutal Gunner (#478 / #479), the re-bake (#481), version stamps (#483).

## Gaps found, not fixed (pre-existing, not #477)

- **"in a straight line in any direction"** (Mind Control, Deep Hypnosis, Seductive Invocation - unchanged text since
  3.6.0): the forced move is a free path of up to 6" through `GameOperationServices.MoveUnit`; nothing constrains it to a
  straight line. Not a 3.6.1 change, so not touched; worth its own item if Chris wants it enforced.
- The solo-rules AI's first-castable spell policy can waste a forced-move spell on a Drop Pod (D8); the Tactician no
  longer does.

## #481 must remove

- Nothing. No temporary allowance was added (D11). For #481 to know: after the re-bake every book embeds the 3.6.1
  definitions; then `--rule-coverage` must still read Dead 0 and no `Anti-Cover` / `Anti-Regen` may remain in any book
  (the 3.6.0 armies under `armies/` and `FdgLab/armies/` embed their own copies and are #482's).

## Final test counts

Engine 4696 -> 4714 (slices A-D) -> 4730 (review follow-up) passed, 1 skipped throughout; app 4229 -> 4236 passed.

## GUI hand-verify (owner)

Live now (catalog rules): Immobile and the Unpredictable / Unpredictable Fighter / Unpredictable Shooter texts. The
supplement changes (Fragment / Obliterate / Reap, the renames, Versatile Expert, Mind Control, AoF Sergeant) reach play
with the #481 re-bake (D10).

- [ ] Cast Mind Control (or Seductive Invocation / Deep Hypnosis) at a Drop Pod: the Morale Test is shown, a failed
  test logs "... is Immobile (may not move or be moved) - it is not moved." and no move overlay opens.
- [ ] Charge a Drop Pod: the log says "... is Immobile (may not move or be moved) - it does not pile in.", the pod does
  not move, and the melee resolves (the pod has no melee weapon, so it does not strike back). The "does not consolidate"
  case is test-only: a shipped Drop Pod can never win a wipeout.
- [ ] Activate a Wolf Drop Pod (Wolf Brothers / Wolf Prime Brothers, Wolfborn): no move is offered, no die is rolled, and Back at
  the action menu still un-picks it.
- [ ] A Drop Pod still deploys normally, arrives from Ambush, and its passengers disembark normally.
- [ ] Rule hover / glossary shows the 3.6.1 Immobile sentence, and a unit with Unpredictable (Fighter / Shooter) shows
  "... they get AP(+1) on their weapons, and on a 4-6 ...".
- [ ] After #481: a Fragment / Obliterate / Reap weapon's save re-rolls take the 4s; the glossary shows Ignores Cover /
  Ignores Regeneration and the 3.6.1 Versatile Expert / Mind Control / AoF Sergeant texts.

## Outcome

(open)
