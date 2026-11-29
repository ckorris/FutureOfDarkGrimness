# 478 — OPR 3.6.1 "closest valid target" family: offensive army-wide rules, their Enhanced complements, Targeting Visor / Buccaneer rework (Brutal Gunner)

**Status**: awaiting GUI hand-verify (landed 2026-11-28, corrected the same day and again 2026-11-29; checklist at the
bottom). Owner review asked on
D2, D4, D6, D8, D11, D20 and D24 (marked **(flag)**), and on the three "Ruling consequences".
**Related**: #476 (umbrella), plan `docs/opr-3.6.1-upgrade-plan.md` (section 1.2 R1 / R5 / R7, section 3 "#478", D3), #432
(3.6.0 range-conditional family, `IHasShootChargeDistance`), #433 (Enhanced, Option B), #474 (shot memo,
`DistanceThresholdProbe`), #479 (the defensive half; its review corrections opened this session), #480 (AI / Calculator /
forecast parity - see "Owed to #480"), #481 (re-bake - makes the supplement changes reach play).
Engine `a146ec65`; superproject: the `478:` commit that carries this file. (The #479 corrections that came first: engine
`cc796276`, superproject `607a9f8`.)
**Branch**: `feature/opr-3.6.1` in both repos.

## Goal

OPR 3.6.1 replaced the offensive "when this model shoots/charges enemies over 9"/6" away" with "when this model
shoots/charges the closest valid target". Done = every rule below carries the 3.6.1 text on a new condition,
`attackingClosestValidTarget`, that reads a fact the ENGINE decides where the target is declared (plan D3: per weapon among
the targets the chooser offers, 3D base edge, ties count; the charge from the activation-start snapshot among the enemies
the unit could legally charge; per unit), carried to the hit / save hooks the way #432 carries distances; the Enhanced
complements are its negation (base and Enhanced never stack); Targeting Visor / Buccaneer get Brutal Gunner's new effect and
the Precision Marksman pair is replaced by the Brutal Gunner pair; the player can see which way it went; the estimators stay
correct by construction (an explicit, conservative input, keyed in the Tactician's shot memo).

The 3.6.1 texts (book snapshots' `specialRules`, identical across books; checked against both snapshot folders and the
deep diff):

1. Brutal, Devout, Ferocious, Lucky: "When this model shoots/charges the closest valid target, unmodified result of 6 to hit
   deal 1 extra hit (only the original hit counts as a 6 for special rules)."
2. Destroyer, Infected, Violent, Warbound: "When this model shoots/charges the closest valid target, unmodified results of 1
   to block hits from weapons deal 1 extra wound."
3. Havocbound, Piercing Warrior: "When this model shoots/charges the closest valid target, its weapons get AP(+1)."
4. Versatile Warrior, Vinci Tech, Watchborn: "When this unit is activated, pick one effect: until the end of the activation,
   when shooting/charging the closest valid target, all models with this rule in it either get AP(+1) on their weapons or get
   +1 to hit rolls." (Engine-authored helper texts: "AP(+1) when shooting/charging the closest valid target, for this
   activation." / "+1 to hit rolls when shooting/charging the closest valid target, for this activation.")
5. Brutal Gunner (new), Targeting Visor (GDF DAO Union), Buccaneer (AoF Sky-City Dwarves) - effect changed from "+1 to hit when
   shooting at enemies over 9" away": "When this model shoots the closest valid target, unmodified result of 6 to hit deal 1
   extra hit (only the original hit counts as a 6 for special rules)." Precision Marksman and Enhanced Precision Marksman are
   gone from every book.
6. Enhanced X: "If this model has {X}, the target always takes hits on unmodified hit results of 6 from {X} (instead of only
   when shooting/charging the closest valid target)." / "... enemies always take wounds on unmodified results of 1 to block
   from {X} ..." / "... it always gets AP(+1) from {X} ..." / "If this model has {X}, it always gets either AP(+1) or +1 to
   hit rolls from {X} (instead of only ...)" - 3.6.1 now names Versatile Warrior / Vinci Tech / Watchborn in their own texts
   (3.6.0 said "Versatile Attack") / Enhanced Targeting Visor, Buccaneer, Brutal Gunner: "... the target always takes hits on
   unmodified hit results of 6 from {X} (instead of only when shooting the closest valid target)."

Checked and unchanged in 3.6.1 (still "over 9"" in the 3.6.1 data, so NOT part of this family): catalog Stealth, Relentless,
Artillery; supplement Piercing Marksman (+ Aura), Entrenched. Every Aura / Buff wrapper of the family (Versatile Warrior Aura
/ Buff, Enhanced X Aura) prints the same text as 3.6.0. No "Enhanced Brutal Gunner Aura" exists in the data. Instinctive's text
("must immediately attack the closest valid target and gets +1 to hit rolls for that attack") is not in the deep diff's
changed list.

## Mechanism as built

- **The fact.** `IHasShootChargeTarget` (Rules/Foundation, the #479 follow-up's capability) gained `IsClosestValidTarget`,
  provided by the hit-modifier, hit-complete and save-complete contexts (new trailing record parameter `ClosestValidTarget`,
  exposed as `ClosestValidTarget && IsShootingOrCharging`, so a stray flag can never make a strike-back or a spell read as a
  closest-target shot). Not on `PreMoraleTestContext` (no morale rule reads it). New condition
  `Condition.AttackingClosestValidTarget` (JSON `attackingClosestValidTarget`), seat-agnostic, registered beside
  `attackingFromOver`; the validator, the lint, the JSON round-trip and the condition walkers (EnhancedRuleGate, TokenReadership,
  the descriptors - all default on unknown leaves) needed nothing beyond the lint's new context variants.
- **Shooting** (`FDG.Stages.ClosestValidTarget.MarkShootingRows`): after `ChooseRangedAttackStage.ApplyTargetGating`, per weapon
  profile, the closest of the rows that are OFFERED (no unselectable reason and at least one model with range and sight) -
  unit to unit, closest living models, `MinDistanceBetweenUnits(..., includeVertical: true)`, ties within
  `TieToleranceInches = 0.001"` - is stamped on the row itself (`WeaponTargetStats.IsClosestValidTarget`). When the player or
  AI picks a row, the stage reads that row's mark from its OWN option list (`IsChosenRowClosest`, never from the reply) and
  queues it with the attack (`SetAttackWeaponAtTarget(..., isClosestValidTarget)`; the pending tuple carries it through the
  Takedown one-copy split and the #276 trim); `ConsumeAttackIntoContext` puts it on `CombatMetadata.IsClosestValidTarget`;
  `DetermineHitRollStage`, `RollToHitStage` and `AssignWoundsStage` pass it to their contexts. The chooser's mark and the rule's
  fact are therefore one value. `ShootingForecast.Attach` now runs after the marks and prices them per row.
- **Charging** (`ClosestValidTarget.IsClosestChargeTarget`, called by `CombatActionContext` once per defender for the charger's
  swings): the defender is the closest valid target when no OTHER enemy the unit could legally charge stood nearer (by more than
  the tolerance) in `UnitActionContext`'s activation-start snapshot - see D2. Bloodthirsty follow-up batches keep the mark.
- **Visibility.** `ConditionReadership.ClosestTargetReaders` (Rules/Dispatch; TokenReadership's walk generalised to any leaf,
  any polarity, through grants) names the attacker's rules that read the fact - since 2026-11-29 for the attack kind
  asked (D27: a shooting-only Gunner is no reader of a charge). When there is one: the log says, at aim time,
  "Carbine at Havoc Destroyer Champion: the closest valid target (read by Targeting Visor)." / "Carbine at Battle Suit Elite:
  not the closest valid target - Grunt Leader is nearer (read by Ferocious).", and at the charge "Havoc Destroyer Champion
  charges the closest valid target, Grunt Leader (read by Havocbound)." / "Cultist Champion charges Grunt Leader, not the
  closest valid target - Tactical Grunts was nearer when the activation began (read by Havocbound)."; the request carries
  `ChooseRangedAttackRequest.ClosestTargetReaders`; the CLI row adds ", closest valid target (Ferocious)", the GUI row ",
  closest" and a Details line ("Closest valid target for this weapon (...)" / "Not the closest ..."). The dice beats' chips are
  unchanged (the rule's name appears when it applies) and `--trace-rules` shows "condition AttackingClosestValidTarget not met".
- **Estimators.** `CombatMath.AttackContext.IsClosestTarget` (default false, documented), threaded to the three contexts;
  `EstimateMelee(..., chargeIsClosestTarget = false)`; `TacticianPlanner.ShotKey` includes it; the AI ranged resolver passes the
  row's mark.
- **Data.** Both supplements: every `attackingFromOver {9, 6}` (24 GDF, 8 AoF) became `attackingClosestValidTarget` with the
  3.6.1 texts; Targeting Visor, Buccaneer and their Enhanced copies re-authored to the Brutal Gunner shape; Precision Marksman /
  Enhanced Precision Marksman replaced in place by Brutal Gunner / Enhanced Brutal Gunner (GDF file). Edited as text spans
  (tool: `scratchpad/478/tools/rewrite_supplements.py`), nothing else re-serialised.

## Notes

- 2026-11-29: **Second review round (findings 1 and 4 of the #480 review are this item's; landed with the #480
  corrections - engine `2b42f5e4` and the superproject `480:` commit, see the #480 file).**
  - (1) **Shooting-only rules were named as charge readers** (real, confirmed by failing tests first). Brutal Gunner,
    Targeting Visor and Buccaneer (`and(not(isMelee), attackingClosestValidTarget, ...)`) and their Enhanced
    complements (`not(and(not(isMelee), closest))`, always true in melee) were named by
    `ConditionReadership.ClosestTargetReaders`, which ignored the attack kind, so a Gunner-only charger got marks on the
    defender chooser, "(read by Brutal Gunner)" in the charge log, "- closest" in the charge preview and the Calculator's
    tick in the melee pane - for a rule that cannot apply. Fixed: `ClosestTargetReaders(unit, resolver, melee)` (required
    argument) folds the kind into each condition (`ConditionReadership.UnderKind`: `isMelee` -> the kind, `isCharging` ->
    false on a shot, constant propagation through and / or / not) and names a rule only when the closest-target leaf
    survives - general, not a shape match. The charge sites (`ChooseMeleeDefenderStage`, `MovementStage`'s charge
    preview, `CombatActionContext`'s charge line) pass melee, `ChooseRangedAttackStage` passes ranged (so a melee-only
    reader is not named on a shot - none ships), the Calculator its pane's kind; the AI's work gate
    (`ClosestTargetEstimate.Reads`) asks for either. D27 below. Tests (real stages): a Gunner-only, a Gunner + Enhanced
    Gunner and a Gunner + Brutal charger through `ChooseMeleeDefenderStage` (nothing / nothing / "Brutal" alone, with the
    marks and the log line); the same through `MovementStage`'s charge preview; a shooter with a melee-only reader through
    `ChooseRangedAttackStage`; the Calculator's tick per pane; `UnderKind` and the readership per kind as units; app: the
    RE-BAKED DAO Union / Sky-City Dwarves books' own Targeting Visor / Buccaneer pairs read the fact for a shot and not
    for a charge. Negative control: the stage call sites asking for either kind fail all seven real-stage cases. Traced:
    DAO Union (scratch 3.6.1 army) vs Orc Marauders, seeds 1-6, exit 0, replays PASS: shots still log "(read by
    Targeting Visor)"; the DAO charges' defender prompts carry no mark and log no charge line.
  - (4) **Doc vs code** (real): D25 and the `Readers` comment said the Combat Calculator asks with
    `includeUnpickedOptions: true`; it asks what applies now by design (#480 D13) and no production caller passes true.
    Corrected the comment, D25 and the test message rather than deleting the parameter (it is a tested capability a
    future pick input needs; deleting it is the cleaner diff only until that input is built) - D28.
- 2026-11-28: **Corrections after an independent review** (done at the start of #480; engine and superproject commits
  `478:` that carry this note). Each finding was checked in the code first; all were real.
  - (0a) **The charge's reach was computed AFTER the move.** `IsClosestChargeTarget` built a fresh
    `MovementActionContext` when the first swing was consumed, i.e. after `ExecuteMoveStage` had spent the move's one-shot
    (NextTrigger) grants (Fast / Quick / Shock Speed Effect / Rapid Advance ...), and read only the unit scalar. Charge 12"
    + a one-shot +4": real reach 19"; a rival 16" away was dropped as "not chargeable" and a defender 17" away judged
    closest. Fixed the #290 way: `MovementStage` records the charge budget the move was declared with
    (`IUnitActionContext.ChargeBudgetAtMove`, a new `ChargeBudget` record: unit scalar + each living model's own, from the
    move context) and the judgement reads it (the live budget only when the unit has not moved, so nothing was spent);
    `UnitActionContext` also snapshots each own model's distance to each enemy at activation start, so "could have
    charged" is asked per model on its own budget (a joined Fast hero) - D2 corrected below. Failing first through the
    real `MovementStage` + `ChooseMeleeDefenderStage` (`ClosestTarget361CorrectionTests.Charge_AOneShotFastGrant_*`, the
    per-model `Charge_AJoinedFastHero_*`); negative controls by hand (recording switched off, per-model budget read as
    the unit scalar) fail them.
  - (0b) **The shooting extra attack carried no mark.** `ResolveRangedExtraAttackStage` (Takedown Shot: "when this model
    shoots ... against the target") runs between the weapon / target choice and `FireStage`; its metadata now carries the
    chosen row's mark (`ICombatActionContext.IsQueuedShotAtClosestValidTarget`). Melee windows unchanged (D11). D24.
  - (0c) **Test gaps closed** (`ClosestTarget361CorrectionTests`, 17, all through real stages): `StrikeBackStage` itself
    (plain vs Enhanced), a real Counter swap through `DetermineStrikeOrderStage` then `StrikeBackStage`, One At A Time
    re-marking after the nearest unit dies, the split-fire limit / Quick Shot / Instinctive / resolve-first gates deciding
    the valid set, `TacticianRangedAttackResolver` choosing by the row mark through the real stage. The tautological
    `TargetingVisor_No361PlusOneToHit_AnExtraHitInstead` (its twin was authored without the +1) is deleted in favour of
    an app test that runs the SHIPPED Targeting Visor and Buccaneer through the evaluator
    (`ShippedTargetingVisorAndBuccaneer_NoPlusOneOverNine_ExtraHitAtTheClosest`). The "off the table" case now uses the
    real `InReserve` / `EmbarkedIn` tokens (two cases; negative control: dropping the on-table check fails both). The
    shot-memo pin (`TheTacticianShotMemo_KeysOnTheClosestTargetInput`, reflection only) is replaced in #480, where the
    planner first passes a non-default value - a test that would fail on a stale memo needs that (#480 file).
  - (0d) **Nits.** `ConditionReadership` now names only what can apply: an Enhanced rule whose base the unit does not hold
    is inert and unnamed; an unpicked Versatile option is unnamed until the pick's RuleGrant token exists
    (`includeUnpickedOptions` asks for what a pick COULD make relevant - the Calculator's question). The GUI Details line
    speaks of closeness only for an OFFERED row (`GuiChooseRangedAttackResolver.ClosestTargetDetailLine`; a Deadly-locked
    / spent-Limited / split-fire-limited row is not judged at all). The charge line is logged when the defender is chosen
    (`ChooseMeleeDefenderStage` -> `ICombatActionContext.DecideChargeAtClosestValidTarget`, cached, so every swing reads
    the same answer), before the Impact hits.
  - (0e) Three ruling consequences recorded below for the owner, behaviour unchanged.
  - **This file was wrong twice** (0d): the 2026-11-28 "Landed" note said all 41 tests run "through the real stages" - the
    charge and strike-back cases built `CombatActionContext` by hand (they still do; the new suite adds the real-stage
    ones); and D16 "nothing new is serialized" is true for SAVES only - the request DTO gained two wire / replay fields
    (`ChooseRangedAttackRequest.ClosestTargetReaders`, `WeaponTargetStats.IsClosestValidTarget`), optional, so old
    replays deserialize. Both corrected in place below.
  - Verify: engine 4897 -> 4915 passed (1 skipped), app 4244 -> 4247; see the #480 file for the full run.
- 2026-11-28: **Landed** (engine `a146ec65`; superproject commit with this file).
  - **Tests.** Engine: new `ClosestTarget361RuleIntegrationTests` (41, through the real `ChooseRangedAttackStage` /
    `UnitActionContext` snapshot / `CombatActionContext` / hit and save stages - corrected 2026-11-28: the charge and
    strike-back cases build `CombatActionContext` by hand and move the charger by setting positions; the real-stage
    charge, strike-back and Counter cases are in `ClosestTarget361CorrectionTests`: each shape closest vs farther, a tie, a nearer
    enemy out of range after Ranged Shrouding, one out of line of sight behind a wall, two weapons (rifle vs Indirect mortar)
    judged on their own valid sets, charging closest vs farther measured pre-move, a nearer Aircraft, a nearer enemy out of
    charge reach through Melee Shrouding and its control, a nearer enemy off the table, a defender missing from the snapshot, a
    strike-back, a spell, Enhanced always-and-once for every shape, Enhanced inert alone, Brutal Gunner shooting-only and its
    Enhanced in melee, Targeting Visor without its old +1, Declare First keeping each declaration's mark, the request's readers
    and marks, the log lines); `ClosestTarget361AiSeamTests` (5: the default, Brutal priced only when told, Enhanced priced at
    the default, the melee input, `ShotKey` keyed on it); `ShootChargeTarget361ConditionTests` +6 (contexts, the strike-back /
    spell guard, JSON, validator, readership through an aura); `RuleFireLintSelfTests.ClosestTargetFamily_LintsClean`. Shapes:
    `ClosestTarget361Definitions`; the 3.6.0 offensive shapes in `RangeConditional36Definitions` / `Enhanced36Definitions` are
    now marked LEGACY and their suites (`RangeConditionalOffensiveRuleIntegrationTests`, the Enhanced C cases) keep pinning that
    3.6.0 copies load and evaluate. App: `RangeConditional36ShippedDataTests` (offensive half re-cut to 3.6.1, the Gunner trio,
    helper texts, Precision Marksman gone, shipped Brutal + Enhanced Brutal through the evaluator, a 3.6.0 Brutal JSON copy still
    evaluating on 9"), `Enhanced36ShippedDataTests` (offensive complements and Gunner trio re-cut; the 112 inventory holds with
    Enhanced Brutal Gunner in and Enhanced Precision Marksman out), `GdfSweep36ShippedDataTests` / `AofSweep36ShippedDataTests`
    (Targeting Visor / Buccaneer texts, the twin is now Brutal Gunner), `RuleGlossaryTests` (its "text never names the base"
    premise is now a 3.6.0 copy: 3.6.1's Enhanced Watchborn names Watchborn).
  - **Negative controls run by hand** (each reverted): the stage queueing `true` for every shot fails the nine farther /
    second-weapon / Declare First cases; ignoring charge reach fails the Melee Shrouding case; the lint's closest variants
    switched off fail `ClosestTargetFamily_LintsClean`.
  - **Verify.** Engine 4842 -> 4897 passed (1 skipped); app 4238 -> 4244; `dotnet build -p:UseSharedCompilation=false` 0
    errors; `--validate-rules` (both supplements) "OK: 401 definitions, no problems." - unchanged, because the Precision
    Marksman pair was replaced one for one by the Brutal Gunner pair (-2 +2); shipped `--rule-coverage` Total 30864 / Dead 0;
    scratch import of all 90 3.6.1 snapshots (`scratchpad/478/books`, 88 books) Total 30900 / Dead 0, its DAO Union and
    Sky-City Dwarves books embed the Gunner-shaped Targeting Visor / Buccaneer; headless smoke exit 0 with `Game result:` and
    `Replay saved to:`, its replay `--verify` PASS. One full engine run hit a 2-minute timeout in
    `NetworkedGame_TheClientsRecording_MatchesTheHosts` (it passes alone in 1 s, twice, and the next full run was green) -
    a pre-existing timing flake, not this change.
  - **Traced games** (scratch books, `--book-to-army`, `--headless --trace-rules --verbose`, exit 0 each; replays verified
    PASS): GDF Orc Marauders vs Human Defense Force (seed 478): "Burst Carbine at Storm Leader: the closest valid target (read
    by Ferocious)." -> "Ultra Veteran Leader's Ferocious at Shooting_OnHitRollComplete/Actor: fired -> InsertExtraHits" /
    "... added 1 extra hit."; the CLI rows read "... (1 models, 1 shooters in range, closest valid target (Ferocious))". GDF DAO
    Union vs Havoc Brothers (seed 478): "Havoc Destroyer Champion charges the closest valid target, Grunt Leader (read by
    Havocbound)." -> "Havocbound ... fired -> ApplyRollModifier" / "added -1 to Save rolls."; "Cultist Champion charges Grunt
    Leader, not the closest valid target - Tactical Grunts was nearer when the activation began (read by Havocbound)." ->
    "Cultist Champion's Havocbound at Shooting_OnHitRollComplete/Actor: condition AttackingClosestValidTarget not met". AoF
    Ogres vs Sky-City Dwarves (seed 478): "Sky-Rifle at Tribe Master: the closest valid target (read by Buccaneer)." ->
    "Gunners's Buccaneer ... fired -> InsertExtraHits"; "Tribe Master charges the closest valid target, Balloon Master (read by
    Destroyer)." -> "Destroyer at Shooting_OnSaveRollComplete/Actor: fired -> InsertExtraWounds". DAO Union vs Orc Marauders,
    seeds 1-6, exit 0: shots at farther targets logged, e.g. "Carbine at Battle Suit Elite: not the closest valid target -
    Grunt Leader is nearer (read by Ferocious)." -> "Veteran Leader's Ferocious ... condition And(AttackingClosestValidTarget,
    UnmodifiedRollEquals) not met"; "Carbine at Ultra Veteran Leader: not the closest valid target - Veteran Leader is nearer
    (read by Targeting Visor)."
- 2026-11-28: Baselines before #478 (after the #479 corrections): engine 4842 passed / 1 skipped; app 4238; `--validate-rules`
  OK 401; shipped coverage Dead 0; scratch Dead 0.

## Decisions

Reviewed by exception; the ones I am least sure of are **(flag)**.

- **D1 The fact is decided by the engine where the target is declared, and carried.** One capability for both per-attack
  targeting facts (`IHasShootChargeTarget`: #479's `IsShootingOrCharging` and this `IsClosestValidTarget`), one condition kind,
  `attackingClosestValidTarget`. It reads a boolean, not a distance, so `DistanceThresholdProbe` has nothing to note - the memo
  keys on it instead (D17).
- **D2 (flag) "Could legally charge", judged before the move** (corrected 2026-11-28, 0a): an enemy that is in the
  activation-start snapshot (an opponent alive when the activation began, measured from the transport for an embarked
  charger), still alive and on the table (by its tokens: reserve / embarked / off-table), not an Aircraft ("can't be
  charged"), and within reach of SOME model of the charger: that model's activation-start distance to the enemy is at most
  its own charge budget AS DECLARED FOR THE MOVE (`IUnitActionContext.ChargeBudgetAtMove`, recorded by `MovementStage` from
  the move context before `ExecuteMoveStage` spends one-shot grants; the live budget when the unit has not moved) less the
  enemy's charge-range debuffs (`MovementRuleQueries.EffectiveChargeDistanceAgainst`: Melee Shrouding, Darkborn), plus the
  3" melee range a charge must end in. (First built as the UNIT scalar budget recomputed after the move - too short after
  a one-shot movement grant, and blind to a joined Fast hero.) An embarked charger has no per-model distances, so the unit
  distance and its largest model budget stand in. Line of sight is not asked (OPR charges do not need it); impassable
  terrain on the way is not modelled (a nearer enemy behind a wall still counts). The actual defender always counts.
- **D3 Shooting's valid set is exactly what the chooser offers, per weapon,** after every gate: range after range rules, line
  of sight per model, the split-fire target limit, Limited spent, resolve-first (Deadly / Takedown must fire first), the Quick
  Shot mark, Instinctive. A weapon that is locked out right now has no closest target right now; when it is later offered it is
  judged then. Guaranteed equal to the chooser because the mark is written on the offered rows and read back from them.
- **D4 (flag) Tolerance and Instinctive.** Ties within 0.001" count as closest - the tolerance Instinctive's gating already used,
  now one shared constant (`ClosestValidTarget.TieToleranceInches`; Instinctive's value is unchanged). Instinctive itself still
  measures in 2D (and, for melee, live after the move) and across all weapons at once; NOT changed (the brief: do not silently
  change Instinctive). Under compulsion its gate runs first, so the offered set is already its closest target(s), which the
  closest-target mark then confirms; a 2D/3D disagreement (vertical gaps) could only make the two pick different "closest"
  units on stacked terrain.
- **D5 Unit to unit, 3D base edge** (`MinDistanceBetweenUnits(..., includeVertical: true)`), although eligibility is per model:
  "closest valid target" is a unit-level judgement per the ruling (per unit, not per model).
- **D6 (flag) A defender missing from the snapshot** (a unit spawned mid-activation) is not judged closest - conservative, and
  logged ("... which was not on the table when the activation began - not the closest valid target"). Alternative: judge it by
  the live distance.
- **D7 Enhanced "always" = `not(attackingClosestValidTarget)`** (+ `isNotSpell` where the 3.6.0 complement had it): every non-spell
  attack the base misses - a farther shot or charge, a strike-back, an ability's hits. Mirrors 3.6.0's `not(attackingFromOver)`
  arms (#433 D4) and #479 D6's "every attack, once". Base and Enhanced are disjoint, so they never stack (pinned per shape).
- **D8 (flag) Enhanced Brutal Gunner / Targeting Visor / Buccaneer cover melee too:** the complement of the base's WHOLE
  "shooting and closest", i.e. `not(and(not(isMelee), closest))` + `isNotSpell` - #433 D5's reading of the same template
  ("always" removes the whole condition). Alternative: `and(not(isMelee), not(closest))` (farther shots only), one condition
  change; the melee case is pinned (`BrutalGunner_IsShootingOnly_ItsEnhancedAlsoCoversMelee`).
- **D9 Embarked charger:** inherited from #097 / #432 D1 - the snapshot is measured from the transport.
- **D10 Split fire and Declare First:** each weapon is judged on its own valid set at the moment it is aimed; under Declare First
  a declaration keeps the mark it was aimed with even if the nearer unit is destroyed before it resolves (OPR: targets are
  declared, then resolved).
- **D11 (flag) What is not "shoots/charges":** strike-backs; a charge after a Counter role swap (the charger's swings are no
  longer charging - pre-existing #432 behaviour); Impact and Ravage hits (synthetic melee, not charging - pre-existing #432 D2);
  ability hits (Breath Attack, Surprise Attack, strafing, Crossing Strike, the melee `ResolveExtraAttackStage` windows - the
  shooting window carries the chosen row's mark since correction 0b, D24) - all carry no mark, so the
  base never applies and the Enhanced arm does; spell damage - neither. Ability hits keep counting as "shooting" for
  `isShootingOrCharging`, as they did for #432's distances.
- **D12 Bloodthirsty follow-up batches keep the parent swing's mark** (same attack, same target).
- **D13 Data placement:** the Brutal Gunner pair replaces the Precision Marksman pair in place in `GdfRuleSupplement.json` (an
  AoF book reads it too, so Sky-City Dwarves resolves Brutal Gunner); Targeting Visor / Buccaneer keep their own definitions
  (the books name them; OPR's alias metadata is not needed). Count unchanged (401). Deleted, not aliased.
- **D14 Texts verbatim 3.6.1**; helper texts engine-authored on the same pattern; Enhanced pick texts now name the rule.
- **D15 Visibility:** a log line at aim time and at the charge, only for a unit with a reader rule; the request names the readers;
  both choosers mark the closest row per weapon (cheap - the row model already had per-row facts); the forecast prices the mark.
  Canvas-level highlighting is left to #480.
- **D16 Storage and resume:** the mark lives in memory (the request rows, the pending-attack queue, the metadata); nothing new
  is serialized in a SAVE (corrected 2026-11-28: the request DTO did gain two optional wire / replay fields,
  `ChooseRangedAttackRequest.ClosestTargetReaders` and `WeaponTargetStats.IsClosestValidTarget`). A save taken between target choice and resolution resumes from the start of that activation (#052), which
  re-offers the choice and re-decides the mark from the restored board; replays record the request (with its marks) and the
  reply, and `--verify` rebuilds state from deltas, so it is unaffected. No replay format bump: old request JSON simply lacks
  the new fields (they default).
- **D17 Estimators:** `AttackContext.IsClosestTarget` defaults to false - the bonus is never assumed, the convention of
  `ChargeOriginInches = 0` and the terrain-less save estimate. It is part of `ShotKey`. The AI ranged resolver passes the row's
  mark (the stage's own decision for that row - correct by construction). Everything else passes the default (#480).
- **D18 The forecast now runs after the gating pipeline** (it never read `UnselectableReason`), so it can price the mark.
- **D19 Legacy kept:** `attackingFromOver` / `attackedFromOver` stay in the engine; the 3.6.0 offensive shapes stay as legacy
  pins; a 3.6.0 JSON copy of Brutal is pinned to load and evaluate on 9" and to ignore the closest-target fact.
- **D20 (flag) Instinctive + a closest-target rule:** a compelled unit's offered rows are only its (2D) closest target, so every
  weapon that can reach it fires at "the closest valid target" and gets the bonus; a weapon that cannot reach it holds fire.
  (Instinctive's own "+1 to hit rolls for that attack" is already in its supplement definition and unchanged in 3.6.1.) The
  flag is the 2D-vs-3D question of D4: on stacked terrain Instinctive and this mark could name different "closest" units, and
  then the compelled shot would not get the closest-target bonus.

- **D24 (flag) (correction 0b) The shooting extra attack carries the chosen row's mark.** Takedown Shot ("when this model
  shoots ... it may make one attack ... against the target") is a shot at the target the player just chose, so it is
  "this model shoots the closest valid target" exactly when that row was. Read from the queued shot aimed at the defender
  (the next to fire, else the latest), not re-measured: the synthetic profile has no range, so it has no valid set of its
  own. The melee windows (Takedown Strike for the charger and the striker-back) keep D11 - an ability's hits, no mark, so
  the Enhanced arm applies. Alternative: no mark for any ability attack (D11 as first written).
- **D25 (correction 0d) "Read by ..." names only rules that can apply now.** An inert Enhanced rule (its base absent) and
  an unpicked Versatile option are left out of the log, the request and the CLI / GUI rows; a pick is named once made.
  (Corrected 2026-11-29: this said `includeUnpickedOptions` was for the Calculator. It is not - the Calculator asks what
  applies now, #480 D13; no production caller passes true. The parameter is kept for a future pick input, D28.)
- **D26 (correction 0d) The charge's verdict is decided and logged when the defender is chosen**, not at the first swing,
  so the log line precedes the Impact hits; still one value per defender (cached), so every swing - and the defender
  chooser's mark (#480) - reads the same answer.

- **D27 (2026-11-29, #480 review finding 1) "Read by ..." is asked per attack kind.** A rule is a reader of a charge only
  if its condition still depends on the fact once `isMelee` is known true, of a shot once it is known false (and
  `isCharging` false). Folded by constant propagation, so any shape works (a nested `and`, an `or`, the Enhanced
  complement's `not(and(...))`), not only the Gunner's top-level `and`. Every leaf other than `isMelee` / `isCharging`
  stays opaque (conservative: such a rule is still named). Alternative: a special-cased match on
  `and(not(isMelee), ...)` - cheaper to read, blind to the Enhanced complement's shape.
- **D28 (2026-11-29, finding 4) `includeUnpickedOptions` kept, its comment corrected** (see D25). Alternative: delete the
  parameter and its test (no production caller) - smaller code, but a future "what could a pick make relevant" input
  (a Calculator Versatile pick) would have to rebuild the option walk.

## Ruling consequences for the owner to confirm

Recorded 2026-11-28 (correction 0e); behaviour NOT changed - each follows from a ruling already made.

1. **Teleport / activation-start free moves.** For a charge, both "nearer" and "within reach" are measured from the
   activation-start snapshot (plan D3: "measured before the charge move from the activation-start snapshot"). A unit that
   Teleports or makes a free activation-start move (Bounding, Wolfborn ...) before charging is therefore judged from where
   it STARTED: a rival near the start point can beat a defender adjacent to the landing point, and an enemy the unit could
   only reach from the landing point does not count as chargeable. The alternative is to re-snapshot after a
   reposition (then "before the charge move" means "before the charge's own move", not "at activation start").
2. **"Valid" = what the chooser offers.** A Rushed unit with a Quick Shot permission may shoot only the marked enemy, and a
   unit at the split-fire limit only the units it already shot - so that enemy becomes "the closest valid target" (and
   gets Brutal / Havocbound ...) even with nearer enemies on the table. Pinned
   (`AQuickShotMarkedFarEnemy_IsTheClosestValidTarget_ForARushedUnit`,
   `TheSplitFireLimit_MakesTheNearestEngagedUnit_TheClosestValidTarget`). The alternative reading ("closest enemy the
   weapon could shoot ignoring action restrictions") would deny the bonus in both cases.
3. **A Countered / Unwieldy-swapped charger loses the base bonus for good.** The role swap clears the charging flag
   (pre-existing, see #485 D3), so the charger's swings come through the strike-back path and never count as "charging the
   closest valid target"; its Enhanced arm ("always") applies instead. Pinned
   (`CounterSwap_TheCharger_LosesTheClosestTargetBonus`). The alternative keeps the charge's verdict on the charger's
   swings after a swap.

## Live now vs after #481

- **Live now:** the engine mechanism (conditions, marks, log lines, estimator input) and the #479 corrections' epsilon. No
  shipped army changes behaviour: no catalog rule reads the new condition, and every shipped `.fdgbook` embeds its own 3.6.0
  copy of every supplement definition (`attackingFromOver {9, 6}`, Targeting Visor's +1 over 9"), so shipped units have no reader
  - the choosers show no "closest" and no closest-target line is logged for them. Armies built from a 3.6.1 import (the scratch
  books, a fresh Army Forge share link compiled against the new supplements) get all of it now.
- **After #481:** every offensive family rule, its Enhanced complements, Targeting Visor / Buccaneer / Brutal Gunner in play.

## Owed to #480 (exact list)

(Delivered 2026-11-28 - see `WorkItems/480-opr-3-6-1-ai-calculator-parity.md`; the GUI items as labels, richer canvas display left
as that file's Design fork.)

1. `TacticianPlanner`: compute `IsClosestTarget` per candidate - for our shots from each endpoint (which enemy each weapon would
   have as its closest valid target there, i.e. the stage's offered-row rule run on hypothetical positions) and for the enemy's
   incoming shots and charges at that endpoint (whether we would be THEIR closest valid target) - and pass it into every
   `AttackContext` (`ShotEstimate`, the incoming estimate in `Score`, `TacticalAnalysis.ExpectedShootingAt`). `ShotKey` already
   keys on it.
2. Melee: pass `chargeIsClosestTarget` to `CombatMath.EstimateMelee` from `MeleeSelfVs` (our charge, from the activation-start
   distances the planner already snapshots in `_chargeOrigins`) and `MeleeEnemyVs`; the melee interval memo
   `_meleeEnemyVsSelf` is keyed by enemy only, so it must gain the flag in its key the moment a non-constant value is passed.
3. The other estimator callers that pass the default today: `TacticianActivationResolver` (:274 / :288 / :297),
   `TacticianAbilityEffectResolver` (:130 - the Versatile pick's value depends on it), `TacticianPlaceObjectsResolver`
   (:246 / :310), `DeploymentMatchup` (:73), `TacticalAnalysis` (:376), and the AI's melee defender pick.
4. Combat Calculator: a "Target is the closest valid target" tick, offered only when an attacker rule reads it
   (`ConditionReadership.ClosestTargetReaders`, the `OffersDefenderMoved` pattern), feeding
   `CombatMetadata(isClosestValidTarget)`; until then the Calculator shows the base rules as not applying (and the Enhanced
   arms as applying).
5. GUI: richer display - the closest target highlighted on the canvas / in the movement overlay's charge preview, a tooltip
   explaining the rule; the row mark and the Details line are in already (D15).
6. Bench before / after (`--search-budget iters:N`, per #474): attackers now prefer the nearest target.

## Notes for #481

- After the re-bake every book embeds the 3.6.1 shapes: `--rule-coverage` must stay Dead 0 (the scratch import is); no book
  should still carry `attackingFromOver` (grep the baked books), and no book should name Precision Marksman. DAO Union and
  Sky-City Dwarves embed the Gunner-shaped Targeting Visor / Buccaneer (+ Enhanced); Brutal Gunner itself is defined by the
  two books but carried by no unit in the 3.6.1 data (so it is not embedded - expected).
- `RangeConditional36ShippedDataTests` / `Enhanced36ShippedDataTests` pin the supplements, not the books - no re-pin there.

## Deferred / not done

- Everything in "Owed to #480" (by the brief).
- Impact / Ravage hits are still not "charging" (#432 D2, pre-existing): a Brutal unit's Impact hits never count as charging
  the closest valid target. Named, not changed.
- Impassable terrain between the charger and a nearer enemy does not exclude it from the charge's valid set (D2).
- No dedicated CLI-resolver test (the CLI resolvers write to the console and have no test harness); the CLI mark is shown in
  the traced games' logs above.

## Final test counts

Engine 4826 (start) -> 4842 (#479 corrections) -> 4897 passed (1 skipped throughout); app 4238 -> 4238 -> 4244 passed.

## GUI hand-verify (owner)

With a 3.6.1 scratch-import army (e.g. `scratchpad/478/armies/OrcMarauders.fdgarmy`, `DAOUnion.fdgarmy`,
`HavocBrothers.fdgarmy`; shipped books get none of this until #481):

- [ ] Shoot panel (Orc Marauders, Ferocious): the nearest offered target of each weapon reads ", closest" on its row; Details
  reads "Closest valid target for this weapon (Ferocious)" there and "Not the closest valid target ..." on the others; firing
  logs the matching line.
- [ ] A nearer enemy behind a wall (no line of sight): the farther visible one is the one marked closest.
- [ ] Havoc Brothers (Havocbound): the row forecast's save number is one worse for the target on the closest row only.
- [ ] DAO Union (Targeting Visor): no "+1" hit chip at 12" any more; an unmodified 6 at the closest target shows the extra hit.
- [ ] Charge a farther enemy with a Ferocious unit: the log names the nearer one and no extra hits are scored; charge the nearest
  and they are.
- [ ] A unit with no closest-target rule shows no "closest" text anywhere.
- [ ] (2026-11-29) A DAO Union unit whose only closest-target rule is Targeting Visor (shipped 3.6.1 book): its SHOOT
  panel marks the closest row; CHARGING with it shows no ", closest" on the defender picker, no "Charging the closest
  valid target" line on the confirm card, no "- closest" in the movement overlay and no "(read by Targeting Visor)"
  charge line in the log.
- [ ] (Networked) the marks show on the client's shoot panel too.
