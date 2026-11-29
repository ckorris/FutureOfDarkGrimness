# 479 — OPR 3.6.1 "haven't activated and moved" family: defensive, morale and range-debuff rules, their Enhanced complements, free moves count as moving

**Status**: awaiting GUI hand-verify (landed 2026-11-28; checklist at the bottom). Owner review asked on D2, D3, D6, D11,
D13, D14 and D15 (marked **(flag)**).
**Related**: #476 (umbrella), plan `docs/opr-3.6.1-upgrade-plan.md` (section 1.2 R2-R6, section 3 "#479", D4 as amended),
#432 (3.6.0 range-conditional family), #433 (Enhanced, Option B), #425 (Artillery / MovedThisRound, its D4), #459
(AssumedTokens), #434 D3 (Versatile Defense interim pick), #333 (a 0" move is not a move), #478 (the offensive half),
#480 (AI tuning), #481 (re-bake - makes the supplement changes reach play).
Engine `1e3648b3` (stamping, catalog Shrouding, readership, 3.6.1 test shapes), `e76990d5` (AI overlay seams);
superproject: the `479:` commit that carries this file.
**Branch**: `feature/opr-3.6.1` in both repos.

## Goal

OPR 3.6.1 replaced the defensive "from over 9"/6" away" condition with "as long as they haven't activated and moved during
their activation this round". Done = every rule below carries the 3.6.1 text on the `not(tokenPresent MovedThisRound)`
gate (plan D4), the Enhanced complements are the moved arm (base and Enhanced never stack; Enhanced Darkborn can no
longer reach -8"/-4"), the unit's own free moves stamp `MovedThisRound` (Chris's amendment: "I'd make free extra moves
also count as moving") while enemy-forced moves and placements do not, every reader of the token is checked, and the
estimators (#459 overlay, Combat Calculator tick) honour the new readers at every hook they use.

The 3.6.1 texts (book snapshots' `specialRules`, identical across books; ASCII-folded):

1. Changebound, Machine-Fog, Screened (GDF), Empyrean Spirit (AoF): "If most models in this unit have this rule, as long as
   they haven't activated and moved during their activation round, enemy units shooting/charging them get -1 to hit
   rolls ." (OPR's "activation round" slip kept; the stray space normalised, #436 D-whitespace.)
2. Guarded, Sturdy: "If most models in this unit have this rule, as long as they haven't activated and moved during their
   activation this round, they get +1 to Defense rolls."
3. Hive Bond, Hold the Line, Valiant: "... they get +1 to Morale Test rolls."
4. Knightborn, Warding (GDF), Angelic Blessing (AoF): "When a unit where most models have this rule takes wounds, roll one
   die for each. If the wound was from a spell, then it is ignored on a 2+. If the wound was not from a spell, and the
   models haven't activated and moved during their activation this round, then it is ignored on a 6+ instead."
5. Versatile Defense: "When a unit where most models have this rule is attacked, as long as they haven't activated and
   moved during their activation this round, pick one effect: the unit either gets +1 to Defense rolls, or enemy units
   get -1 to hit rolls against it. Note that you may pick a different effect each time the unit is attacked."
6. Darkborn, Shadowborn, Shrouded (GDF), Wild Veil (AoF): "If most models in this unit have this rule, as long as they
   haven't activated and moved during their activation this round, when they are targeted by an enemy unit for
   shooting/charging, the enemy unit gets -4"/-2" range to a min. of 6"." Catalog Ranged Shrouding ("... for shooting,
   ... -4" range ...") and Melee Shrouding ("... for charging, ... -2" range ...") likewise.
7. Enhanced X: "If most models in this unit have X, enemies attacking them always get -1 to hit rolls from X (instead of
   only as long as they haven't activated and moved during their activation)." / "... they always get +1 to Defense rolls
   from X ..." / "... +1 to Morale Test rolls from X ..." / "... they always ignore shooting/charging wounds on rolls of 6+
   from X ...".
8. Enhanced Darkborn / Shadowborn / Shrouded / Wild Veil: "If most models in this unit have X, enemy units
   shooting/charging it always get -4"/-2" range when targeting it from X (instead of only as long as they haven't
   activated and moved during their activation)." (Was "-8"/-4" ... (instead of only -4"/-2")".)

Unchanged in 3.6.1 (checked): Entrenched (text identical bar a curly quote), every Aura / Buff wrapper text (Screened Aura,
Guarded Buff, Versatile Defense Aura, Ranged / Melee Shrouding Aura, Entrenched Buff, Enhanced X Aura / Buff). No
Enhanced Melee / Ranged Shrouding exists in the 3.6.1 data. No Hive Bond / Valiant Aura exists.

## Notes

- 2026-11-28: **Corrections after an independent review** (done at the start of #478; engine `cc796276`, superproject
  `607a9f8`). Each finding was checked in the code first; all four were real.
  - (a) **`attackedFromOver {0, 0}` did not mean "shot or charged at all".** It means "launched from MORE than 0 inches":
    `CombatActionContext.ChargeOriginDistanceAgainstDefender` returns 0 when the charger stood in base contact at activation
    start (or the defender is missing from the snapshot), the hit contexts then report a 0" charge (`0 > 0` is false) and
    `SaveRollCompleteContext.ChargeDistanceInches` returns null for any origin not above 0. So base Changebound /
    Machine-Fog / Screened / Empyrean Spirit gave no -1 against such a charge, and a moved unit with Knightborn (Warding,
    Angelic Blessing) + its Enhanced rule charged from a 0" gap got NEITHER arm. Fixed with a real fact: new capability
    `IHasShootChargeTarget.IsShootingOrCharging` on the hit-modifier, hit-complete and save-complete contexts (a shot that
    is not spell damage, or the charger's swing; `SaveRollCompleteContext` gained `IsCharging`, fed by `AssignWoundsStage`
    from `ICombatMetadata.IsCharging` and by `CombatMath.ResolveSaves`), read by the new condition
    `isShootingOrCharging` (seat-agnostic, JSON `{"kind": "isShootingOrCharging"}`). The 11 `{0, 0}` uses in the
    supplements (8 GDF, 3 AoF: the -1 family's base and Enhanced arms, Enhanced Knightborn / Warding / Angelic Blessing)
    now read it. The legacy kind keeps its meaning for 3.6.0 copies. #478 adds its closest-target fact to the same
    capability. Tests: `ShootChargeTarget361ConditionTests` (8), `NotMoved361RuleIntegrationTests` +7 (the renamed-in-place
    `Changebound_Charged_MinusOneToHit_AtAnyChargeDistance` gains its 0" case, so the name is now true; three new
    real-charge-path tests from base contact: base Changebound, Enhanced Changebound once, Knightborn + Enhanced moved and
    unmoved); the lint seeds charging save contexts.
  - (b) **Stale comment.** `GameOperationServices.MoraleTestThen` said the on-failure effect is resolved "against the
    failing unit as both bearer and target"; the code passes the caster as bearer, which is exactly what keeps a Mind
    Control / Deep Hypnosis victim from stamping `MovedThisRound` (`Effect.TriggeredMove` calls a move "own" only when the
    mover is the bearer). Comment now says so. New pins: the Deep Hypnosis spell path through the real `CastSpellStage`
    stamps neither the victim nor the caster (`CasterRuleIntegrationTests.CastSpellStage_ConditionalSpell_FailedMorale_
    CasterMovesEnemy`), and the charged unit's own Hit & Run Fighter move in the CHARGER's activation stamps it
    (`MovedThisRound361StampTests.TheChargedUnitsOwnHitAndRun_InTheEnemysActivation_Stamps`, D15).
  - (c) **Three epsilons.** `MovedThisRoundStamp` (> 0.0001" on the plane), `PostCombatMoveGate` (> 0.001" per axis) and
    the "held its position" reports of `RepositionPlacement.Offer` and `TeleportStage` (> 0.001") now share one
    definition, `MovedThisRoundStamp.ModelMoved` / `AnyModelMoved` (> 0.0001" on the table plane). A post-combat move between
    0.0001" and 0.001" now spends the budget it stamps (it used to stamp but keep the budget).
  - (d) **This file was wrong twice.** D8 (corrected below, D21) and the readers-table row for `TacticianPlanner` ("no /
    right"): the `assumed` parameters added to `TacticalAnalysis.ChargeDistanceAgainst`,
    `MovementRuleQueries.EffectiveChargeDistanceAgainst` and `TacticalAnalysis.MoralePassChance` have NO production
    caller - every call passes nothing (`TacticianPlanner` :798 / :1770 / :2066 / :2097 / :2131 / :2138 / :2161,
    `MacroActionGenerator` :652, `TacticianRangedAttackResolver` :96). So for a MOVE candidate the planner still prices the
    enemy's charge against us (`EnemyFacts.ThreatReach`, :1770) with our live Melee Shrouding -2" in place, although the
    move would stamp us and switch it off - live now for catalog Melee Shrouding (DAO Union's bikes, the Aura carriers),
    and for the whole family after #481. Not fixed here; owed to #480 (Notes for #480, item 2). The engine commit
    `e76990d5`'s subject ("assumed-token overlay reaches the range, charge-reach and morale estimates") overstates it: the
    overlay reaches the RANGE estimate (`CombatMath`'s gate and the `ShotEstimate` shortcut, both wired); for charge reach
    and morale only the parameter exists.
- 2026-11-28: **Landed** (engine `1e3648b3`, `e76990d5`; superproject commit with this file).
  - **Stamping (D4 amendment).** New `FDG.Stages.MovedThisRoundStamp` is the one writer: `Stamp(unit)` (idempotent),
    `StampIfMoved(unit, before)` (any model > 0.0001" on the table plane, the #333 epsilon). `MovementStage` and
    `TeleportStage` route through it. New stamps: `RepositionPlacement.OfferFromOperations` (activation start and end of
    activation, both the move shape and the older placement shape; never `atDeployment`) and
    `GameOperationServices.MoveUnit(..., ownMove)` (never at deployment). `RuleOperation.InvokeTriggeredMove` gained
    `OwnMove`, set structurally by `Effect.TriggeredMove.Apply` as `EffectiveTarget.ID == Bearer.ID` (Harassing / Hit &
    Run / Guerrilla, a self-targeted move ability: true; Mind Control / Deep Hypnosis / Seductive Invocation, resolved
    with the caster as bearer: false). `IOperationServices.MoveUnit` gained the optional `ownMove` (only
    `GameOperationServices` implements it). `PostCombatMoveGate` needed nothing: it executes the op.
  - **Rules.** Catalog Ranged / Melee Shrouding: `and(not(tokenPresent MovedThisRound), mostModelsHaveThisRule)` with the
    3.6.1 texts. Supplements (35 definitions, edited in place, only those spans re-serialised): GDF Changebound,
    Machine-Fog, Screened, Guarded, Sturdy, Knightborn, Warding, Hive Bond, Hold the Line, Valiant, Darkborn, Shadowborn,
    Shrouded, Versatile Defense (text), Versatile Defense (Guard) / (Evasion), and the 13 Enhanced complements; AoF
    Empyrean Spirit, Angelic Blessing, Wild Veil and their 3 Enhanced complements. Shapes: `NotMoved361Definitions`
    (engine tests), mirrored entry for entry by the app shipped-data tests.
  - **Readers fixed.** (a) `TacticianRangedAttackResolver` inferred "this shot follows a move" from MovedThisRound; a free
    move now stamps it without being a move action, so a held shot would have been priced as moving. Now
    `ChooseRangedAttackRequest.AttackerMoved` (new, set by `ChooseRangedAttackStage` from the context's AttackerMoved).
    (b) `TokenReadership.IsReadByAnyRule(bearer, type, resolver)` follows the rules a unit holds BY GRANT (RuleGrant tokens
    on the unit / models, an Aura effect, a self `AddRule` pick) - without it, Melee / Ranged Shrouding Aura (52 / 25
    shipped refs), Versatile Defense Aura (55) and every Enhanced X Aura holder showed no "Moved" chip and got no
    Calculator tick. `TokenDisplay.ResolveProminence` and `CombatCalculator` pass the resolver.
  - **AI overlay seams (#459).** Checked hook by hook through `CombatMath`: hit modifier, hit complete and save complete
    already took the overlay. NOT honoured, fixed: the per-weapon range gate in `CombatMath.EstimateShooting` (now reads
    the defender under `DefenderAssumptions`), the planner's `ShotEstimate` max-range shortcut (`EnemyMaxRangeAgainstUs`
    keyed on the DefenderMoved assumption - it would otherwise return Zero for a 3.6.1 Darkborn move candidate the
    estimate itself now reaches), `RangeRuleQueries.EffectiveRange` / `TargetChargeRangeModifiers`,
    `MovementRuleQueries.EffectiveChargeDistanceAgainst`, `TacticalAnalysis.MaxWeaponRange` / `ChargeDistanceAgainst` and
    `TacticalAnalysis.MoralePassChance` (all gained an optional `AssumedTokens? assumed`; null on every live path). The
    Calculator stamps a real token, so it honours every hook (range included) with no change. Negative control by hand:
    reverting the CombatMath range-gate line fails `EstimateShooting_TheRangeGate_HonoursTheOverlay_ForDarkborn` only.
    Callers that would pass a moved assumption to the new charge-reach / morale parameters are #480's (see below).
  - **Docs.** `TokenType.MOVED_THIS_ROUND_ID` design note rewritten (who stamps, who does not, round boundary);
    `TokenDefinitionCatalog` note; `docs/EngineNotes.md` (#432 bullet and #425 Hold-gate bullet). ResolverGuide: nothing
    became false.
  - **Tests.** Engine: new `MovedThisRound361StampTests` (18: each new stamping path and each non-stamping one, Artillery
    and Entrenched after a free move), `NotMoved361RuleIntegrationTests` (65: every shape x {unmoved, own Advance through
    the real MovementStage, moved by an enemy's Mind Control, a free Wolfborn move through the real ActivationStartStage},
    most-models, Enhanced always-and-once, Enhanced inert alone, strike-backs, spells, catalog Shrouding),
    `NotMoved361AiSeamTests` (5), `MovedTokenVisibilityTests` +3 (readers by grant), `CombatCalculatorTests` +1,
    `TacticianTargetChoiceTests` +1 case; "does not stamp" assertions beside the existing disembark, embark, spillout,
    spawn, reinforcement and Ambush-arrival tests. App: `RangeConditional36ShippedDataTests` (defensive half re-cut to
    3.6.1, the three end-to-end tests re-cut, new `ALegacy360EmbeddedCopy_StillLoadsAndEvaluates_OnTheNineSixGate`),
    `Enhanced36ShippedDataTests` (complements and Shrink re-cut, `ShippedDarkbornAndEnhancedDarkborn_AlwaysShrinkByFour_NeverByEight`
    x2), `ScreenedShippedDataTests`, `VersatileDefenseShippedDataTests`, `GdfSweep36ShippedDataTests` (interim pin).
    The 3.6.0 engine suites (`RangeConditionalDefensive/Morale`, `RangeFamily36`, the Enhanced C / Shrink cases) stay as
    the LEGACY pins - bundled books embed those shapes until #481, 3.6.0 armies for good - and say so in their headers.
  - **Verify.** Engine 4733 -> 4826 passed (1 skipped); app 4236 -> 4238; `dotnet build -p:UseSharedCompilation=false` 0
    errors; `--validate-rules` (both supplements) "OK: 401 definitions, no problems."; shipped `--rule-coverage` Total 30864
    / Dead 0; scratch import of all 90 3.6.1 snapshots (`scratchpad/479/books`, 88 books written) Total 30900 / Dead 0, and
    its books embed the 3.6.1 shapes; headless smoke exit 0 with `Game result:` and `Replay saved to:`; rule-fire lint
    (`RuleSupplementLintTests`, `BookRuleFireLintTests`, `RuleFireLintSelfTests`) green inside the suites.
  - **Traced games** (scratch books, `--book-to-army`, `--headless --trace-rules --verbose --seed 479`, exit 0 each):
    - GDF Daemons of Change vs Human Defense Force. Round 3: the Tank Company Leader moves, then charges and loses -
      "Tank Company Leader's Hold the Line at Morale_OnPreMoraleTest/Actor: condition And(Not(TokenPresent),
      MostModelsHaveThisRule) not met" / "Morale test passed (needed 4)." ("[Move: Tank Company Leader has already
      moved.]"). Round 4: it charges from within 3" without moving - "Tank Company Leader's Hold the Line at
      Morale_OnPreMoraleTest/Actor: fired -> ApplyRollModifier" / "... added +1 to Morale rolls." / "Morale test passed
      (needed 3)." ("[Move: Tank Company Leader has already attacked.]"). Also round 3: the Ascended Harbinger, charged
      before it activated - "Ascended Harbinger of Change's Changebound at Shooting_OnHitRollModifier/Subject: fired ->
      ApplyRollModifier" / "... added -1 to Hit rolls.".
    - AoF Dwarves vs Kingdom of Angels (replay events checked). Round 3: "Berserker Lord move 1.3in", then struck back -
      "Berserker Lord's Sturdy at Shooting_OnHitRollComplete/Subject: condition And(Not(TokenPresent),
      MostModelsHaveThisRule) not met". Round 4: "Berserker Lord stay put" (Position unchanged - a 0" move, #333), charges
      from within 3" and is struck back - "Berserker Lord's Sturdy at Shooting_OnHitRollComplete/Subject: fired ->
      ApplyRollModifier" / "Berserker Lord's Sturdy added +1 to Save rolls." (3.6.1: a strike-back's Defense roll counts,
      D3). Round 4: "Abbess's Angelic Blessing at Shooting_OnSaveRollComplete/Subject: fired -> IgnoreWound" / "Abbess'
      Angelic Blessing ignored wounds on a 6+.", against round 3's "... condition And(IsNotSpell, And(Not(TokenPresent),
      MostModelsHaveThisRule)) not met" after it had moved.
    - Two mirror games (Voidspace Stalkers, Daemons of Change, `--army`) also exit 0.
- 2026-11-28: Baselines before any change: engine 4733 passed / 1 skipped; app 4236; `--validate-rules` OK 401; shipped
  coverage Dead 0.

## Decisions

Reviewed by exception; the ones I am least sure of are **(flag)**.

- **D1 The gate is a plain token read.** `not(tokenPresent MovedThisRound {minCount 1})` on the bearer (Subject seat for the
  attack hooks, the tested unit at `Morale_OnPreMoraleTest`), conjoined before `mostModelsHaveThisRule` - Artillery's /
  Entrenched's shape (plan D4). Because it is a `TokenPresent`, `TokenReadership`, the #459 overlay, `RuleFireLint` (it
  seeds the token for a positive read) and the Calculator tick all see it with no new condition type.
- **D2 (flag) The -1 to hit family keeps "shooting/charging".** 3.6.1 still prints "enemy units shooting/charging them", so
  the base is `and(isShootingOrCharging, not moved, most models)` - #433's reading of "shot or charged at all" (corrected
  2026-11-28, D21: first authored as `attackedFromOver {0, 0}`, which wrongly denied the -1 to a charge whose pre-charge
  gap was 0"). A strike-back gets no -1 (the Changebound unit charged, so it has normally moved anyway); a charge from base
  contact does. Alternative: drop the qualifier (any attack).
- **D3 (flag) Guarded / Sturdy: every Defense roll while unmoved.** The 3.6.0 "when shot/charged" qualifier is gone, so the
  +1 applies to shooting, every melee attack (the charge and the strike-back), and spell hits (the spell pipeline fires
  the hit-complete hook) - pinned. Known gap, NOT fixed (pre-existing, #432 D2): Impact hits never run
  `Shooting_OnHitRollComplete`, so Guarded / Sturdy / Versatile Defense (Guard) give nothing against Impact Defense rolls,
  which the 3.6.1 text would cover. Fixing it means giving the impact pipeline the hit-complete fold; candidate small
  item if Chris wants it.
- **D4 Morale: every Morale Test while unmoved** - wound-driven, melee loss (either side), and tests a spell or rule demands
  (Mind Control, Deep Hypnosis, Spell Drain), since 3.6.1 has no qualifier. `PreMoraleTestContext` still carries the
  shot / charged distances for the 3.6.0 copies.
- **D5 Knightborn's 6+ arm needs `isNotSpell` now** (the 3.6.0 range gate excluded spells for free) and covers every
  non-spell wound the save-complete hook sees: shots, charges, strike-backs, Impact.
- **D6 (flag) Enhanced Changebound family: the exact complement, `or(not(isShootingOrCharging), tokenPresent Moved)`**
  (corrected 2026-11-28, D21; first `not(attackedFromOver {0,0})`). The
  plan sketched `and(unitHasRule X, tokenPresent MovedThisRound)`, but the base has two conjuncts, so the moved arm alone
  would leave a strike-back against an unmoved Enhanced Changebound unit at no -1, contradicting "enemies attacking them
  always get -1" and #433 D4 (strike-backs included). The complement keeps "every attack, once". For Guarded, Hive Bond and
  Darkborn (one-conjunct bases) the complement IS the moved arm.
- **D7 Enhanced Darkborn family: the moved arm of the same `{-4, 6, -2}`.** The 3.6.0 second stacked delta is gone, so
  -8"/-4" cannot occur (pinned both ways). The 6" floor is kept although the 3.6.1 Enhanced text omits "to a min. of 6"":
  it is Darkborn's own effect "from Darkborn".
- **D8 Enhanced Knightborn family: `and(isShootingOrCharging, tokenPresent Moved)`** (corrected 2026-11-28, D21; first
  authored as `attackedFromOver {0,0}`) - #433's "shooting/charging wounds" meaning kept; a moved unit's strike-back wound
  gets nothing (neither arm), an unmoved one's gets the base. A charge from base contact IS a charging wound (the {0,0}
  spelling got this wrong).
- **D9 Versatile Defense.** Helpers on the unmoved gate with no qualifier ("is attacked"); engine-authored helper texts
  "+1 to Defense rolls, as long as they haven't ..." / "Enemy units attacking it get -1 to hit rolls, as long as ...". The
  pick is still the #434 D3 interim (deploy / activation start, until the next activation) - the per-attack pick stays
  deferred pending Chris's sign-off; only the gate and the rule's text changed here.
- **D10 Texts verbatim** (3.6.1 book snapshots), "rolls ." normalised as #436 did, "activation round" kept as OPR prints it.
- **D11 (flag) "Own move" = the moving unit is the rule's bearer.** Decided structurally in `Effect.TriggeredMove`. A
  friendly unit moved by ANOTHER friendly unit's rule would not stamp; no 3.6.1 rule or spell does that today (the only
  cross-unit triggered moves are the three enemy-forced ones), so the case is unexercised.
- **D12 Stamping seams.** The reposition fold stamps after the whole fold (one stamp for move or placement shape); the
  triggered-move seam stamps after the commit; both skip deployment. A declined / zero / refused (Immobile) move never
  stamps. Threshold: any model more than 0.0001" on the table plane (the #333 epsilon; `MovementStage` keeps its
  summed-distance test).
- **D13 (flag) Disembarking does not stamp - per the ruling, but it IS the unit's move action.** `DisembarkStage` sets
  `HasMoved` and records the drop distance (the AI now also prices the passenger's shot as moving), yet the passenger keeps
  its "haven't moved" bonuses for the round. Chris listed disembarking among the non-stamping placements (plan D4), so it
  is implemented that way; if that was not meant for the unit's own disembark action, one `MovedThisRoundStamp.Stamp` in
  `DisembarkStage` flips it (embark ends the activation off-table, so it does not matter there).
- **D14 (flag) A charge from within 3" without a move path does not stamp** (#425 D4 / #333: physical movement). The traced
  GDF game shows it: the Tank Company Leader charging from within 3" without a move keeps Hold the Line. The OPR charge is a move
  action; if "activated and moved" should include any Charge, `MeleeStage` would stamp the charger.
- **D15 (flag) Own post-combat moves made in the ENEMY's activation stamp too** (Hit & Run / Harassing after being charged):
  "during their activation" would exclude them, but Chris listed the family by name. The token then holds for the rest of
  the round.
- **D16 Round boundary.** The token clears at RoundEnd (`ReconcileObjectivesStage`, after the round-end rules - so even a
  round-end own move would not carry), and nothing stamps before round 1: deployment, Scout placement and the deploy-time
  reposition / triggered move are all placement (`atDeployment`, tested), Ambush arrival and reinforcements at round
  start are placement (tested). A unit that has not activated this round therefore carries none. A `Round_OnRoundStart`
  self move would stamp, but no rule has one.
- **D17 Readership follows grants** (with a resolver; one walk, each granted name resolved once). Stamping is still not
  reading. The bare call (no resolver) is unchanged.
- **D18 The AI ranged resolver reads the move ACTION from the request** (`AttackerMoved`), the fact the hit stages read;
  it no longer infers it from the round-scoped token.
- **D19 AI scope: the overlay is honoured at every hook; behaviour tuning is #480's.** Fixed only where an existing input
  (`AttackContext.DefenderMoved`) was silently ignored. Left, named: see "Notes for #480".
- **D21 (correction) "Shooting/charging" is a fact of the attack, `isShootingOrCharging`**, not `attackedFromOver {0, 0}`
  (which is "launched from over 0 inches" and missed a charge from base contact). Applies to D2, D6 and D8: the -1 family's
  base and Enhanced arms and Enhanced Knightborn's arm. The save context now knows `IsCharging`; its
  `ChargeDistanceInches` keeps the 3.6.0 "origin > 0" reading so the legacy copies evaluate exactly as before.
- **D22 (correction) One "did this unit move" test**, `MovedThisRoundStamp.ModelMoved` (> 0.0001" on the table plane), for
  the stamp, the post-combat budget and the two "held its position" reports.
- **D23 (correction) The AI overlay reaches the range estimate only.** The charge-reach and morale `assumed` parameters have
  no caller; the planner's enemy-charge reach and our own Morale estimates still read the live token for a move candidate
  (owed to #480).
- **D20 Legacy.** `attackedFromOver` / `attackingFromOver` stay (3.6.0 armies, the bundled books until #481, the offensive
  family until #478); the 3.6.0 test shapes stay as legacy pins and a 3.6.0 JSON copy is pinned to load and evaluate.

## MovedThisRound readers and verdicts

| Reader | Changes? | Verdict |
|---|---|---|
| Artillery (catalog, -1 to shooters over 12" while unmoved) | yes: a free move now forfeits the -1 | intended by the D4 amendment. Shipped units with both: AoF Dark Elves "Dark Elf Artillery" (Harassing), AoF Deep-Sea Elves "Deep-Sea Artillery" (Wave-Step), Wolf Brothers "Wolf Artillery Gun" and Wolf Prime Brothers "Wolf Support Turret" (Wolfborn) - same four in the 3.6.1 data. Live now. |
| Entrenched (GDF supplement, HDF only) + Entrenched Buff | yes, same | intended; no shipped Entrenched unit has a free-move rule (a friendly given Entrenched by the Buff could). Live now (the definition is unchanged; the stamping is engine-side). |
| The #479 family (base + Enhanced, supplement) | new readers | after #481 for books (they embed 3.6.0 copies); catalog Ranged / Melee Shrouding (+ Auras) live now. |
| `TacticianRangedAttackResolver` (AI "did this shot follow a move?") | would have: a free move would price a held shot as moving | wrong, so FIXED (D18). |
| `TacticianPlanner` (#459: a moving candidate is priced as moved, a Hold reads the live token) | partly (corrected 2026-11-28, D23) | the incoming SHOT estimate is right (a move candidate passes `DefenderMoved: true`; after a free move the live token is present, so a Hold is priced as moved). NOT right: the enemy's charge reach against a move candidate (`EnemyFacts.ThreatReach`) and our own Morale pass chances read the live token, so a candidate that moves is still priced with our Melee Shrouding -2" / Hive Bond +1 - the `assumed` parameters exist but nothing passes them (#480). The pre-plan at activation start does not price what the free move forfeits (#480). |
| `CombatMath.DefenderAssumptions` / `AttackContext.DefenderMoved` | no (semantics) | now also reaches the range gate (D19). |
| Combat Calculator "Defender moved this round" tick (`TokenReadership`) | yes: offered for far more defenders, grant-held readers included | expected (plan); fixed for grants (D17). |
| "Moved" chip (`VisibleOnlyWhenRead`) | yes: visible on every unit carrying (or granted) a reader | expected (plan): it is the only visible reason a defensive bonus switched off. After #481 that is most Changebound / Darkborn / Hive Bond ... armies. |
| Indirect / Cumbersome / Artillery's +1 / Slayer "Hold" gates | no | they read `AfterMoving` / `HasMoved` (the move ACTION), never the token, so a free move does not make a shot a non-Hold - unchanged and consistent with OPR "when using Hold actions". |
| #434 `MovedOncePerRound:<key>` (Mind Control once per round) | no | a different token type. |
| `RetreatingStrikeMoveStage` | no | comment only (shares the epsilon). |
| `RuleFireLint` | no | seeds the token for positive reads; lint green. |

## Live now vs after #481

- **Live now** (engine / catalog): the stamping change (own free moves stamp; Artillery and Entrenched lose their -1 after
  one); catalog Ranged Shrouding and Melee Shrouding (+ their Auras, 77 shipped refs, and DAO Union's 3 bare Melee
  Shrouding units) gated on "haven't moved" with the 3.6.1 text; the "Moved" chip and the Calculator tick for grant-held
  readers; the AI fixes.
- **After #481** (every shipped `.fdgbook` embeds its own 3.6.0 copy of each supplement definition): Changebound /
  Machine-Fog / Screened / Empyrean Spirit, Guarded / Sturdy, Knightborn / Warding / Angelic Blessing, Hive Bond / Hold the
  Line / Valiant, Darkborn / Shadowborn / Shrouded / Wild Veil, Versatile Defense (+ helpers) and all their Enhanced
  complements. Until then those still play 3.6.0 (distance-gated; Enhanced Darkborn -8"/-4").

## Deferred / not done

- Impact hits get no Guarded / Sturdy +1 (D3, pre-existing pipeline gap) - not fixed, named.
- Versatile Defense's per-attack pick (#434 D3) - still the interim, pending sign-off.
- A planner-level pin for the `EnemyMaxRangeAgainstUs` shortcut fix: the scoring term it feeds is entangled with the
  two-moves-out forecast, which reads the live state, so a Score comparison could not isolate it; covered by the CombatMath
  pin (the estimate it must agree with) and by inspection. Named here rather than claimed.

## Notes for #480

(Delivered 2026-11-28 - the `assumed` parameters now have callers and a moving candidate is priced as moved; see
`WorkItems/480-opr-3-6-1-ai-calculator-parity.md` "What was wired".)

- (2026-11-28, D23) The `assumed` parameters on `TacticalAnalysis.ChargeDistanceAgainst`,
  `MovementRuleQueries.EffectiveChargeDistanceAgainst` and `TacticalAnalysis.MoralePassChance` have no production caller
  yet: wiring them (items 2 and 3 below) is #480's, and until then catalog Melee Shrouding is priced as if a moving
  candidate kept it.
- Candidate-dependent pricing the new readers need, none built here: (1) `CombatMath.EstimateMelee` has no defender-moved
  input, so the enemy's charge on a move candidate's endpoint prices our unmoved Guarded / Changebound / Knightborn bonus;
  (2) `EnemyFacts.ThreatReach` is per enemy, so our Melee Shrouding / Darkborn -2" charge debuff is priced at a move
  endpoint as if unmoved (`MovementRuleQueries.EffectiveChargeDistanceAgainst(..., assumed)` is ready); (3)
  `OwnChargedMoralePass` / `MeleeResultValue` price our own Morale Test without the moved assumption (Hive Bond family;
  `MoralePassChance(..., assumed)` is ready) - our own charge always moves us unless we are already in contact; (4)
  `AimActivationStartMove` and the Harassing post-attack aim do not price what the free move forfeits (all the family,
  Artillery included - the four shipped Artillery units with a free move are the sharpest case); (5) holding still is now
  worth a defensive bonus army-wide for these factions - bench before / after (`--search-budget iters:N`, per #474).
- The solo-rules AI takes every free move it is offered; unchanged.

## Notes for #481

- After the re-bake every book embeds the 3.6.1 shapes: `--rule-coverage` must stay Dead 0 (the scratch import already
  is), the books must carry `tokenPresent MovedThisRound` in these definitions and no `attackedFromOver {9, 6}` outside the
  offensive half (which #478 removes). `RangeConditional36ShippedDataTests` / `Enhanced36ShippedDataTests` pin the
  supplements, not the books - no re-pin needed there.
- The "Moved" chip will appear on most units of the affected armies once the books carry the readers - expected.

## Final test counts

Engine 4733 -> 4826 passed (1 skipped throughout); app 4236 -> 4238 passed.

## GUI hand-verify (owner)

Live now:

- [ ] DAO Union Hover Attack Bike (Melee Shrouding): an enemy unit's Charge reach ring against it is 2" shorter while the
  bike has not moved this round, and full length after it has moved. The bike shows a "Moved" chip once it moves.
- [ ] A unit with Ranged Shrouding Aura on its hero (e.g. AoF Change Disciples, Change Havoc Master): the shoot panel range
  band reads "20 (-4")" for a 24" gun while unmoved, 24 after it moved; the "Moved" chip shows on it.
- [ ] Wolf Brothers Wolf Artillery Gun: take the Wolfborn activation-start move - an enemy shooting it from over 12" no
  longer gets Artillery's -1 (forecast); skip the move (or decline) - the -1 is back. Same for AoF Dark Elf Artillery
  after its Harassing move.
- [ ] Combat Calculator: a defender carrying Ranged Shrouding (Aura) offers "Defender moved this round", and ticking it
  restores the full range.
- [ ] Mind Control (or Seductive Invocation) moves an enemy Artillery unit: its -1 stays (forced moves do not count).

After #481 (or with a scratch-import army):

- [ ] A Changebound unit that has not moved gives -1 to hit at any range (shooting or charging); after its own Advance it
  gives nothing; after being moved by Mind Control it still gives -1.
- [ ] Darkborn + Enhanced Darkborn never shortens a gun by 8" (moved or not).
