# Work Items

Numbered, persistent backlog of engineering tasks, roughly Jira-ticket sized. Numbers are permanent
and **never reused**, even across deletions; a split item's line stays and points at the new numbers.

- Per-item working memory: `WorkItems/NNN-slug.md`, created when work starts. Template + conventions: `WorkItems/README.md`.
- Completed / closed items: `WorkItems/Archive.md` (entries moved there verbatim).
- Number-collision log: `WorkItems/Reconciliations.md` — read before filing new numbers on a branch that has drifted from origin/master. A per-clone pre-push hook blocks duplicate numbers across this file and the archive.
- **OPR 3.6 upgrade (2026-10-29 ->):** `docs/opr-3.6-upgrade-plan.md` - the plan, ground rules for agents, and the item table. Work happens on branch `feature/opr-3.6` in both repos; items #415-#445 below are reserved for it.
- **OPR 3.6.1 hotfix (2026-11-28 ->):** `docs/opr-3.6.1-upgrade-plan.md`. Work happens on branch `feature/opr-3.6.1` in both repos; items #476-#484 below are reserved for it.
- **Replay system (2026-10-30 ->):** `docs/replay-plan.md` - record-what-happened replays (host + client), auto-saved, embedded in saves, GUI viewer + CLI tools. Work happens on branch `feature/replay` in both repos; items #449-#457 below are reserved for it.
- Cross-session priority handoff: `WorkItems/FableWindowPlan.md` — what shipped during the 2026-07 Fable window and the agreed order for what's next (top item: #169 design fork, sign-off before building).

**Keep this index lean — every work session reads it whole.** An entry is at most ~3 lines: number,
title, one-sentence scope/status, link. Running notes, commit hashes, root-cause narratives, and test
tallies belong in the item's detail file, never here — move overflow there the same day it appears.
When closing an item: write the Outcome in its detail file, tick the line, and move it to the archive.

---

## PRIORITY - owner action

- [ ] 486 — **Hand-verify the OPR 3.6.1 upgrade in the GUI (blocks the v0.4.2 tag).** Built and test-verified 2026-11-29 but never seen in the game window; start here on a fresh clone. ([WorkItems/486](WorkItems/486-opr-3-6-1-gui-hand-verify.md))

---

## OPR 3.6.1 hotfix upgrade (branch `feature/opr-3.6.1`, plan: `docs/opr-3.6.1-upgrade-plan.md`)

Numbers 476-484 are reserved for the upgrade (filed 2026-11-28). Order and decisions: plan sections 4 and 5.

- [ ] 476 — OPR 3.6.1 umbrella: plan, branch policy, number reservation, master merges, release as v0.4.2. ([WorkItems/476](WorkItems/476-opr-3-6-1-umbrella.md))
- [ ] 477 — 3.6.1 small batch: Immobile "may not move or be moved", Fragment / Obliterate / Reap re-roll 4-6, the five Ignores Cover / Regeneration renames, description parity. Landed; awaiting GUI hand-verify. ([WorkItems/477](WorkItems/477-opr-3-6-1-small-batch.md))
- [ ] 478 — 3.6.1 "closest valid target": the offensive army-wide family and its Enhanced variants; Targeting Visor / Buccaneer rework (Brutal Gunner). Landed; awaiting GUI hand-verify (supplement changes reach play with #481; AI / Calculator parity is #480). ([WorkItems/478](WorkItems/478-opr-3-6-1-closest-valid-target.md))
- [ ] 479 — 3.6.1 "haven't activated and moved": the defensive, morale and range-debuff families and their Enhanced variants; free moves now count as moving. Landed; awaiting GUI hand-verify (supplement changes reach play with #481). ([WorkItems/479](WorkItems/479-opr-3-6-1-not-moved-family.md))
- [ ] 480 — 3.6.1 AI, Combat Calculator and GUI parity for both new conditions, with a bench. Landed, review-corrected 2026-11-29; awaiting GUI hand-verify (owner flags D2/D4/D9/D12/D19/D20 + a design fork). ([WorkItems/480](WorkItems/480-opr-3-6-1-ai-calculator-parity.md))
- [ ] 481 — Re-bake all 88 books from the 3.6.1 snapshots: spells (528), new-weapon effect keywords, shipped-data re-pins. Landed; awaiting GUI hand-verify. ([WorkItems/481](WorkItems/481-opr-3-6-1-rebake-books.md))
- [ ] 482 — 3.6.1 derived data: `--reforge` on major.minor, Random Army catalog, FdgLab pool, scenarios; amber notice for 3.6.0 armies. Landed; 5 lists out of bracket await Chris, plus owner flags and a design fork. ([WorkItems/482](WorkItems/482-opr-3-6-1-derived-data.md))
- [ ] 483 — 3.6.1 version and docs: `CurrentStamp`, `RULES_VERSION` x2 plus a test tying them together, app 0.4.2, release notes, D6 notice live. Landed; the replay `--verify` finding was fixed in #484. ([WorkItems/483](WorkItems/483-opr-3-6-1-version-docs.md))
- [ ] 484 — 3.6.1 final verification and the GUI hand-verify list. Verified 2026-11-29; awaiting the owner's GUI hand-verify, share-link import and decisions. ([WorkItems/484](WorkItems/484-opr-3-6-1-verification.md))
- [ ] 485 — After a Counter / Unwieldy role swap the post-melee 1" disengage moved the charged unit, not the charger (pre-existing; found in the #477 review). Fixed; one GUI glance left. ([WorkItems/485](WorkItems/485-role-swap-disengage-wrong-unit.md))

---

## OPR 3.6 upgrade (branch `feature/opr-3.6`, plan: `docs/opr-3.6-upgrade-plan.md`)

Numbers 415-447 are reserved for the upgrade. Released as v0.4.0 on 2026-11-02 (tag pushed, CI release live). The
[x] lines below stay until their remaining GUI glances (#445 section 9) are done or waived. Phase order: plan section 4.

- [x] 417 — Melee ranges 3.6: 3" strike range (4" vertical kept, Q4); pile-in/consolidate already 3"/1". Done 2026-10-29; GUI hand-verify pending (charge line/count, 1"-3" optional-charge band). ([WorkItems/417](WorkItems/417-melee-range-3-inches.md))
- [x] 418 — Fatigue 3.6: fatigued hits on unmodified 6 do not trigger "on a 6" special rules. Done 2026-10-29; dice-panel GUI hand-verify pending. ([WorkItems/418](WorkItems/418-fatigue-no-special-sixes.md))
- [x] 420 — Dangerous terrain 3.6: roll as many dice as wounds needed to destroy the unit. Done 2026-10-29; "or that activate in it" built by #446 (D5 resolved). ([WorkItems/420](WorkItems/420-dangerous-terrain-dice.md))
- [x] 421 — Hero 3.6: Tough(9+) heroes lend Quality for morale within 6"; both lends gated on the hero not being Shaken. Done 2026-10-30; owner review asked on D3, D4. ([WorkItems/421](WorkItems/421-hero-morale-aura-3-6.md))
- [x] 422 — Impact/Counter/Brace 3.6: Fatigue gate on all three; Counter = strike-first only; new core Brace(X) (+ Counter/Brace in Melee grants); Counter-Attack dropped. Done 2026-10-29; GUI hand-verify pending, owner: D1/D4; D8 resolved by #447. ([WorkItems/422](WorkItems/422-impact-counter-brace.md))
- [x] 423 — Parry(X): new melee hit-ignore step (X dice per Parry model, 6+ ignores a hit, worst group first, one pool per attack) as a group-naming dice beat, no UI. ([WorkItems/423](WorkItems/423-parry.md))
  Done 2026-10-30; awaiting GUI hand-verify; owner review asked on D2, D3.
- [x] 424 — Assault weapons: one weapon counts as both ranged and melee (3500+ references) across engine, importer, Forge, resolvers, AI, calculator. ([WorkItems/424](WorkItems/424-assault-weapons.md))
  Done 2026-10-30 (capability-operation seam + B1); GUI hand-verify after the #438 re-bake; owner review asked on D2, D3.
- [x] 425 — Cumbersome (new core); Artillery most-models/unmoved; Indirect = Hold-only LoS bypass, no move penalty; Quick Throw. Done 2026-10-30; owner review asked on D1, D3, D4, D5; GUI hand-verify pending. ([WorkItems/425](WorkItems/425-cumbersome-artillery-indirect.md))
- [x] 426 — Deployment distances 3.6: Scout 9"/9", Vanguard and Fanatic 9" from non-Vanguard enemies, Reinforcement edges, Ambush objective lockout check. Done 2026-10-30; owner review asked on D1-D6. ([WorkItems/426](WorkItems/426-deployment-distances-3-6.md))
- [x] 429 — Casting 3.6: LoS moves from Caster into each spell, +1 casting modifiers, once per activation, boosters within 18" without LoS, Spell Drain. Done 2026-10-30; owner review asked on D2/D6. ([WorkItems/429](WorkItems/429-casting-3-6.md))
- [x] 430 — Force org 3.6: 1 unit/200pts, 1 model-or-Tough/20pts, AoF levels (375/750/1500), Unique Hero once per army. Done 2026-10-30; owner review asked on D1-D4/D6. ([WorkItems/430](WorkItems/430-force-org-3-6.md))
- [x] 433 — "Enhanced X" family (112 names replacing the Boost family) as Option B deltas on untouched bases. ([WorkItems/433](WorkItems/433-enhanced-rule-family.md))
  Done 2026-10-30; all-90 scratch import Enhanced 0 dead; owner review asked on D4, D5.
- [x] 434 — GDF supplement sweep to 3.6: remaining reworded definitions, new unit/aura/buff rules, weapon-scoped grants, Voidspace Stalkers. ([WorkItems/434](WorkItems/434-gdf-supplement-3-6.md))
  Done 2026-10-30; Enhanced family -> #433; owner review asked on D2, D3, D4, D7, D12, D13.
- [x] 440 — Regenerate derived data (Random Army catalog, scenarios, fixtures, built-in test army) and prove legacy 3.5 `.fdgarmy` files still load (Q5 notice). ([WorkItems/440](WorkItems/440-regenerate-derived-data-3-6.md))
- [x] 442 — Tactician AI + Combat Calculator parity with 3.6 (3" melee, Assault threat, Parry/Brace, Cumbersome, Indirect). ([WorkItems/442](WorkItems/442-ai-and-calculator-parity-3-6.md))
  Done 2026-10-30; Assault / Parry / Enhanced halves -> #424 / #423 / #433; owner review asked on D7, D9.
- [ ] 443 — Terrain 3.6: build Dense (forests block LoS through, not into/out); Unstable optional after it; Steep and Climbable out of scope (no elevation in this game). Scoped by Chris 2026-11-02, not started. ([WorkItems/443](WorkItems/443-terrain-3-6.md))
- [x] 446 — Dangerous terrain: a unit that activates in Dangerous terrain takes the test first thing in its activation; one test per activation on either trigger. Done 2026-10-30; owner review asked on D1, D2, D3, D4. ([WorkItems/446](WorkItems/446-activate-in-dangerous-terrain.md))
- [x] 447 — Impact(X) is per model: X dice per living model carrying it that is in melee reach of the target (a joined hero's own Impact adds when in reach), Brace subtracts from the total. Done 2026-10-30; D1 ruled by Chris and rebuilt 2026-11-01; owner review open on D3. ([WorkItems/447](WorkItems/447-impact-per-model.md))

---

## Replay system (branch `feature/replay`, plan: `docs/replay-plan.md`)


## Movement

- [ ] 395 — **HIGH PRIORITY (Chris, 2026-09-04):** Random Army is a silent no-op for humans AND bots outside a dist build - the catalog scans an `armies/` folder beside the executable that build trees (VS F5, `dotnet run`) never get. Fix the path + say so in the lobby. ([WorkItems/395](WorkItems/395-random-army-silent-outside-dist.md))
- [~] 366 — Snake (#256 S4) piled every rank that overran the arc onto one route point, so a big unit ended
  with its own models stacked and its front rank dragged backwards; no validator forbade a same-unit
  end-overlap. Snake re-shaped, `ValidateNoSelfOverlap` added, snake value gate raised. Implemented +
  tested; awaiting in-game confirmation. ([WorkItems/366](WorkItems/366-snake-stacks-models.md))

- [~] 390 — The #206 forced-charge obligation only gated Pass: a unit in the standoff band could Shoot instead, and the shot's HasAttacked then unlocked Pass - the owed charge evaporated. Shoot now grays (with reason) whenever the band binds AND a charge is available; Cast/Move/abilities stay. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/390](WorkItems/390-forced-charge-gates-shoot.md))

- [~] 334 — The 1" forced-charge band was invisible while moving: ending inside it is legal (#206) but costs the unit its Pass, which only showed up a stage later. Engine predicate extracted to `ForcedChargeUtilities` (gate + preview share it); GUI draws the band around reachable enemies, tints the ghost and warns in the panel; CLI prints the same. Implemented + tested + GUI hand-verified 2026-08-04. ([WorkItems/334](WorkItems/334-forced-charge-proximity-preview.md))

- [~] 339 — A charged unit that strikes back and kills the charger got no consolidation: `ConsolidateStage` keyed off the attacking seat, so a dead attacker skipped the stage and the unit that won the melee never moved. The survivor of a wipeout now consolidates 3" from either seat (prompted out of turn). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/339](WorkItems/339-strike-back-survivor-consolidates.md))

- [~] 312 — "Charge offered but won't allow" + partial one-at-a-time moves (2026-07-31 game): ValidateChargeReach + end-state validators now true base-to-base at end facing; enemy-pin click removed; click hit-test follows planned ghost poses. Implemented + tested; awaiting GUI hand-verify + networked re-test. Was #310 pre-reconciliation-36. ([WorkItems/312](WorkItems/312-charge-wont-allow-and-swallowed-clicks.md))

- [~] 291 — Models could move partially off the table: the movement validator had no bounds rule at all (the GUI only constrained a model's CENTRE, so big vehicle bases overhung). Footprint-exact "not worsened" rule in all four validators + shared preview clamp. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/291](WorkItems/291-models-may-not-move-off-table.md))

- [~] 159 — `DefinePathStage` cohesion crash: residual isolated (CLI/AI HOLD-EXACT submitting an already-broken unit's positions) and fixed 2026-07-18 via lenient movement coherency (mirrors the ConsolidateStage fix), 90/90 clean; GUI human-movement Done-gate facet explicitly deferred + awaiting GUI hand-verify. ([WorkItems/159](WorkItems/159-definepath-cohesion-crash.md))
- [ ] 209 — Weapon-choice option order is nondeterministic (ConcurrentDictionary keyed by Weapon identity): multi-weapon units swing/fire in random order, breaking #193 same-seed replay and benchmark hash reproducibility; fix candidate awaiting sign-off. ([WorkItems/209](WorkItems/209-weapon-choice-order-nondeterminism.md))
- [ ] 210 — Residual bench nondeterminism at --dop > 1 (scattered per-game flips under CPU contention; serial runs exact after #209). Needs the #198 tracer wired into bench to isolate. ([WorkItems/210](WorkItems/210-dop-concurrency-nondeterminism.md))
- [~] 214 — Reposition placements (Teleport, Fanatic, reposition-at-activation) drew no reach circle: the bound rides `MaxDistanceFromStartInches`, which nothing rendered. Per-model rings added 2026-07-23; awaiting GUI hand-verify. ([WorkItems/214](WorkItems/214-teleport-range-circle.md))
- [~] 269 — Teleport/reposition placement rejected most of its own #214 reach ring: the unit's own not-yet-moved models were scanned as obstacles, and per-click 1in cohesion in list order pinned every model after the first to a band around model 1. Own models excluded; cohesion moved to a "not worsened" Done gate (deployment keeps the incremental check). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/269](WorkItems/269-reposition-placement-too-restrictive.md))
- [ ] 216 — Tactician solo-fallback: repair pass landed via #264 slice 4 (was stale here) and is now pinned at resolver level for the friendly-stacking arm (2026-08-05); the DE/RL mirror-drift attribution is the one remaining open facet. ([WorkItems/216](WorkItems/216-tactician-solo-fallback-on-stacked-plans.md))
- [~] 263 — Off-table (Ambush reserve) units were chargeable at the origin (round-1 charge on undeployed Shifters): melee family now gated at the AreUnitsInMeleeRange chokepoint + standoff filter + off-table wound diagnostic; implemented + tested, awaiting GUI hand-verify. ([WorkItems/263](WorkItems/263-off-table-units-chargeable.md))
- [~] 277 — Formation cycling in Group mode (Ctrl+Wheel: line/5x2/4-3-3..., index 0 = current shape) for deploy/teleport/movement/consolidation, layout math consolidated into engine FormationLibrary; implemented + tested, awaiting GUI hand-verify. ([WorkItems/277](WorkItems/277-formation-cycling.md))
- [~] 468 — Movement: the orange charge-only band (charge > Rush) now labels itself on hover and refuses a click unless the unit would have a model within 3" of an enemy; new "Stay within Rush" checkbox / hold Ctrl. Awaiting GUI hand-verify. ([WorkItems/468](WorkItems/468-charge-only-band-clickable.md))
- [~] 471 — Teleport 3.6 split (3" Advance/Charge, 6" Rush): past 3" the activation is a Rush (no shoot/charge), and it may not end where the unit would have to charge; placement shows both rings, band tints, a Shift limit and the warning. Built 2026-11-13; awaiting GUI hand-verify. ([WorkItems/471](WorkItems/471-teleport-advance-rush-split.md))
- [~] 472 — Teleport placement drew the vacated bases solid under the new spots, so models looked stacked (Chris's R4 Shifters). Old spots now draw as faint outlines until Done (`IVacatingModelSource`); awaiting GUI hand-verify. ([WorkItems/472](WorkItems/472-teleport-placement-looks-stacked.md))
- [~] 282 — Rotating mid-path (Wheel/R) re-oriented already-committed waypoints (single scalar offset applied to the whole path): PathTemplate now captures the offset per waypoint at placement, so rotation only shapes the next ghost; implemented + tested, awaiting GUI hand-verify. ([WorkItems/282](WorkItems/282-rotation-only-affects-ghost.md))
- [~] 283 — Consolidation group rotation was preview-only (facing offsets silently dropped at Done AND ConsolidateStage never applied entry facings): executed via a new rotate-in-place derivation on #282's per-step offsets; implemented + tested, awaiting GUI hand-verify. ([WorkItems/283](WorkItems/283-consolidation-rotation-executes.md))
- [~] 333 — Done with models still on the start line now asks first (names them, roster ordinals), and a unit that travelled 0" no longer stamps MovedThisRound (Skip all used to). Implemented + tested, CLI hand-driven; awaiting GUI hand-verify of the popup. ([WorkItems/333](WorkItems/333-confirm-unmoved-models-on-done.md))
- [~] 295 — Single-model moves switch models by clicking the model (hover-highlighted) instead of Space, which frees Space to join Enter as the universal Confirm key across all resolvers; bindings + advertised text centralised in `ResolverKeybinds`. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/295](WorkItems/295-click-to-select-model-space-confirms.md))

- [ ] 284 — Deploy overlap (YellowDeployedOverGreen): commit-time guard SHIPPED (warn + auto-repair at all 5 mandatory-placement seams); root cause still open (occupants invisible/uncommitted at deploy time - stale-engine race suspected; watch for the WARNING log line). Was #282 pre-reconciliation-27. ([WorkItems/284](WorkItems/284-deploy-overlap-invisible-occupants.md))

## Shooting & cover

- [~] 470 — Removed Spotter markers / Tag tokens now cover the unit's whole attack on that target: one prompt per attack (`MarkerSpendLedger` on the action context), every weapon folds it. Awaiting GUI hand-verify; Holy Rage one-shot check deferred. ([WorkItems/470](WorkItems/470-spent-markers-cover-whole-attack.md))
- [~] 385 — Dead models swayed the cover roll and kept occluded shots alive (stages iterated raw bindings; the preview filtered alive). Cover majority and the unit-sees-unit gate are now single shared engine functions (`CoverMajority`, `ShotEligibility.UnitSeesUnit`) used by preview + resolution alike. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/385](WorkItems/385-dead-models-cover-occlusion.md))

- [~] 201 — Shooting *out of* cover grants the defender cover: fixed 2026-07-21 via lobby-toggled proximity house rules (default on: 2" exit w/ both-hugging amendment + 6" shared cover), previews kept truthful; implemented + tested on `201-cover-proximity`, awaiting GUI hand-verify. ([WorkItems/201](WorkItems/201-cover-attacker-side.md))
- [~] 276 — Attack animation truthfulness: occluded/out-of-range carriers no longer roll dice (engine bug) nor draw beams; split Takedown shots fire one beam each, rotating snipers. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/276](WorkItems/276-attack-animation-truthfulness.md))

- [~] 308 — 2026-07-31 playthrough findings: Blast's model cap is per hit and stacks (was capping the volley total, deleting save dice); "Moved" token hidden unless a rule reads it; Back restored for shooting + deployment placement; target carries across weapons. Shaken-defender morale-dice report parked pending a repro save. ([WorkItems/308](WorkItems/308-playthrough-findings-2026-07-31.md))
- [~] 325 — Pre-roll shooting forecast: effective Hit/Save + beat-identical modifier tags computed read-only engine-side, on target rows / details pane / canvas hover badge; weapon rule blob now rehydrates on deserialization (rules readable client-side). Rows/details/badge hand-verified by owner; networked re-check pending. Was #323 pre-reconciliation-43. ([WorkItems/325](WorkItems/325-shooting-forecast-ui.md))
- [~] 345 — The volley's real size beside the #325 forecast ("Attacks: 7 of 10"): the #276 trim's own eligible-copy count stamped onto `AttackForecast`, on details pane / target row / canvas badge / CLI, silent when nothing is held back. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/345](WorkItems/345-attacks-actually-firing.md))


## Model bases & geometry

- [~] 149 — Configurable model base size + shapes (per-unit circle/rect via the `IBaseShape` seam): core landed; remaining facets in the detail file. The deferred hard-path geometry became #150 (awaiting verification below). ([WorkItems/149](WorkItems/149-base-shapes.md))
- [~] 225 — Base shape/size audit: two importer defects, both FIXED 2026-07-19 — rectangle axis swap (OPR writes length-first) and the 28mm default on 102 vehicles/titans (now estimated from Hero + Tough, with an import warning). Corpus clean; awaiting GUI hand-verify. ([WorkItems/225](WorkItems/225-army-list-base-shape-audit.md))

## Special rules — framework

- [~] 391 — Harassing family fixes (found by #381's survey): the CHARGER now gets the post-melee move too (text is role-neutral; was charged-unit-only, charger first when both offer), and a Shaken unit is refused at the PostCombatMoveGate chokepoint (no Active Special Rules while Shaken). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/391](WorkItems/391-harassing-charger-and-shaken.md))
- [~] 382 — A joined hero's creation-time aura never fired (the join relocates it onto the hero model, which `UnitCreationRules` never walked), leaving all "X Aura" grants inert on combined units — the reported Robot Legions Reanimation failure. Fixed + tested; awaiting GUI hand-verify. ([WorkItems/382](WorkItems/382-joined-hero-aura-inert.md))
- [~] 370 — Ability actions in the Choose Action menu were listed as a bare rule name ("Courage Buff") with no descriptor text, so a bonus action never explained itself. `AbilityOffer` now carries its `SpecialRuleDefinition` and the menu passes each offer's `Description` through as `OptionDescriptions`, which both front ends already render. Implemented + tested + CLI-verified on the Blessed Sisters Procession Altar; awaiting GUI hand-verify. ([WorkItems/370](WorkItems/370-ability-action-descriptions.md))

- [~] 369 — Follow-on to #370: an ability description names the rule it CONFERS ("...which gains Courage...") and that name was plain prose. `EffectRuleReferences` derives the referenced names from the effect (not a text scan), and a new `OptionDescriptionRules` map gives them the #292/#336 treatment - underlined in place with a hover (GUI), indented line (CLI). Implemented + tested + CLI-verified; awaiting GUI hand-verify. ([WorkItems/369](WorkItems/369-description-rule-hovers.md))

- [~] 314 — Takedown granted line-of-sight AND cover bypass (snipers shot through Blocking terrain) from a wrong row in the #042 checklist; the rule text grants neither. Both hooks removed, and its real "resolved before other weapons" ordering clause implemented on #028's gate. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/314](WorkItems/314-takedown-facet-correction.md)) Was #311, then #313, pre-reconciliation-38.

- [~] 290 — Advance-and-shoot gate re-derived the allowance AFTER `ExecuteMoveStage` spent the one-shot movement grant that paid for the move (Inspiring Bots -> Rapid Advance on a Slow unit: advanced 8", then couldn't shoot); the allowance is now recorded with the distance. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/290](WorkItems/290-move-shoot-allowance-consumed-grant.md))

- [~] 042 — Special rules architecture (data-driven Condition x Effect over named hooks + token state). Phases 1-8 largely shipped; remaining: attack/reactivate primitives, then morale/casting invocability. ([WorkItems/042](WorkItems/042-special-rules-architecture.md) + `WorkItems/042-implementation-checklist.txt`)
- [ ] 302 — Dynamic stage transitions: a "jump to stage X with a pre-built context" hook, for reactions/interrupts. Raised by #197 P19 and deliberately NOT used there (that was a data problem, not a sequence one); unscoped placeholder for a design pass. ([WorkItems/302](WorkItems/302-dynamic-stage-transitions.md))
- [ ] 303 — Instinctive should fire even when a joined hero lacks it, but `AllModelsHaveThisRule` excludes a joined hero from the host's static rules, so one non-carrier switches the rule off for the whole unit. Needs a per-rule answer, not a blanket flip: 43 supplement rules + 25 core-catalog entries gate this way. ([WorkItems/303](WorkItems/303-joined-hero-all-models-gate.md))
- [ ] 304 — Army Forge: warn at the hero "Joins unit" control when the join renders host-unit rules inert (the #303 mechanic, invisible at list-building time today). Wording depends on how #303 lands. ([WorkItems/304](WorkItems/304-forge-hero-join-negation-warning.md))
- [ ] 087 — Custom special-rule authoring + standalone rules files (author new rules as data in the builder; import/export rule sets independent of armies). Builds on #059. ([WorkItems/087](WorkItems/087-custom-rule-authoring.md))
- [~] 100 — Special-rule engine primitives umbrella: Part 1 + cross-unit pre-attack targeting done; open: dormant hooks, RangeModifier/Strider, Part-2/3 primitives (deferred-debuff, dice-pool, markers). Corpus reference is off-repo (`../GDF Armies/`, do not commit). ([WorkItems/100](WorkItems/100-special-rule-primitive-gaps.md))
- [~] 267 — Unit-wide abilities were offered on `Condition.Always`, so a joined hero's Teleport teleported the whole squad; Teleport/Vanguard/Fanatic/Martial Prowess + the four supplement reposition rules now gate on `AllModelsHaveThisRule`, enforced by a new `RuleValidator.ValidateAuthoring` (kept out of the load gate so old army files still open). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/267](WorkItems/267-all-models-gate-unit-wide-abilities.md))
- [ ] 104 — Single-unit `Evaluate` doesn't consume `NextTrigger` grants — correct today; build the opt-in when a rule needs it. ([WorkItems/104](WorkItems/104-single-unit-evaluate-grant-consume.md))

The OPR 3.6.0 core special rules are implemented (the 3.6 upgrade, #415-#447; the 3.5.1 set was verified 2026-06-30, archive #029-#032/#051).
Corpus coverage is complete too: shipped `--rule-coverage FdgRaylib/Assets/Books` reports **Dead 0** on the 88 OPR 3.6.0 books (#438), built on the 3.5 data-only half (#196, closed 2026-07-22) and engine-primitive half (#197, closed 2026-07-31 — see `WorkItems/Archive.md` for the slice-by-slice history and the vocabulary each one added).

## Casting

- [~] 034 — Spell content: targeting primitives Part 1 complete; remaining: conferred-rule implementations (coordinate with #100) and per-faction spell JSON (copyrighted — authored locally, never committed; partially generated). ([WorkItems/034](WorkItems/034-spell-content.md))
- [~] 234 — Cast gated on `HasAttacked` (shooting or melee closes the casting window; moving does not), per Caster(X) "Once per activation, before attacking" (Core Rules v3.6.0). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/234](WorkItems/234-cast-after-charge-legality.md))
- [~] 249 — Caster's "only one try per spell" now enforced via a per-activation attempted-spell set (recorded with the cost, so a failed cast burns the try); casting different spells in one activation stays legal. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/249](WorkItems/249-one-try-per-spell.md))
- [~] 244 — Caster self-boost: own tokens for +1/each in a new dedicated spell picker (`ChooseSpellRequest`, one-panel GUI with useful-cap-gated boost stepper). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/244](WorkItems/244-caster-self-boost.md))
- [~] 293 — A resolved spell announces what its effect DID (one `Notice` banner naming the effect + affected units). Implemented + tested for every effect path incl. damage (hit count + type); awaiting GUI hand-verify. ([WorkItems/293](WorkItems/293-spell-effect-banner.md))
- [~] 348 — "Assist animation plays from casters that didn't spend" investigated: the beat is correct (pinned by a new only-one-of-three-spends test); the solid prompt line per eligible caster was what read that way, now dashed + "deciding" label. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/348](WorkItems/348-cast-assist-animation-sources.md))

## Army Forge

- [ ] 410 — Decide which other one-model item rules (Shielded, Caster, Fear, Vengeance...) belong to the model; route those through #407's grants. ([WorkItems/410](WorkItems/410-per-model-item-rules.md))
- [~] 383 — OPR "Any model may replace/take ..." sections imported as pick-one-per-option checkboxes; they are per-model counted steppers (section total = model count), so e.g. 3 Hive Warriors couldn't take 3x Ravager Gun. Importer classifier + `PerModelBudget` + 22 bundled sections re-stamped; fixed + tested, awaiting GUI hand-verify. ([WorkItems/383](WorkItems/383-per-model-any-upgrade-sections.md))
- [~] 218 — "Replace All" charged per model instead of flat. Convention confirmed from a real share list and fixed 2026-07-19 (Havoc list reconciles 1120 both ways; 200 priced All options were overcharging). Open: `Affects.Any` pricing unverified (1185 options ride on it) + GUI hand-verify. ([WorkItems/218](WorkItems/218-army-forge-replace-all-cost.md))
- [ ] 220 — Version control for Army Forge lists (undo/revision history); mechanism not yet decided, surface the design fork first. ([WorkItems/220](WorkItems/220-army-forge-list-version-control.md))
- [~] 236 — Freeform builder silently stripped a Forge army's embedded book/selections on save; now gated behind an explicit "Save detached" confirm. Implemented + tested; modal awaits GUI hand-verify. ([WorkItems/236](WorkItems/236-freeform-save-strips-forge-block.md))
- [~] 241 — Army Forge share-link importer: paste an army-forge.onepagerules.com share link -> preview -> .fdgarmy (engine `OprListImporter` + Forge-screen UI + `--import-army`); gates on OPR version 3.6.x (#437). Points model corrected 2026-07-19 (per-unit `cost` is BASE, total comes from `listPoints` - imports were light); GUI modal still awaits hand-verify. ([WorkItems/241](WorkItems/241-army-forge-share-import.md))
- [ ] 242 — Import campaign/narrative list features (XP, traits, campaign mode) that #241's importer warns about and drops. ([WorkItems/242](WorkItems/242-campaign-import-features.md))
- [~] 356 — "Save As" on a share-link import wrote a plain file that could never be reopened in the Forge, even though the reconstruction was already in hand; it now embeds the editable session. Reopening measures the two halves against each other and warns before adopting when they differ (owner: warn-then-adopt). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/356](WorkItems/356-save-as-carries-editable-session.md))
- [~] 261 — Import mispriced 39% of upgrades (flat generic cost read in preference to OPR's per-unit `costs[]`) and never matched quantity-prefixed replace targets ("2x Rapid Shard Cannon"), which also greyed the swap out as "none to replace". Both fixed, 47 books re-priced; awaits GUI hand-verify. ([WorkItems/261](WorkItems/261-opr-per-unit-costs-and-quantity-targets.md))
- [~] 307 — A load the Forge rejects (any plain, non-Forge `.fdgarmy`) mutated nothing but a greyed-out hint, so the next Save wrote the untouched startup default over whatever path the user picked. Rejection is now a modal naming what Save would write, the status line is colour-typed, and Save confirms when the list is empty or unchanged since a failed load (fingerprint-based). Silent missing-file/null/malformed-JSON returns fixed too (the last one crashed the renderer). Implemented + tested; awaiting GUI hand-verify. Reopening plain armies in the Forge deferred - ruling needed. ([WorkItems/307](WorkItems/307-forge-failed-load-saves-default.md))
- [ ] 354 — A saved `.fdgarmy` freezes its book's rule definitions, so a rule implemented later (Heavy Impact, Vengeance, 7 more locally) resolves to nothing and loads as "not implemented". Load now gap-fills from the bundled book; the drop message distinguishes an outdated list from a genuinely unimplemented name. ([WorkItems/354](WorkItems/354-army-rule-definitions-rot.md))
- [ ] 355 — Impact-family rules were unreachable on 138 units: every APC/tank/speeder has Impact and no melee weapon, and the charge gate refused a weaponless unit. Charging now asks whether anything fires at `Melee_OnChargeContact` (Actor seat), and a contact-but-unarmed melee resolves through strike-back instead of skipping it. ([WorkItems/355](WorkItems/355-impact-only-charges.md))
- [~] 259 — Special rules in the Forge are underlined and explain themselves on hover (all four rule-bearing surfaces), reading `SpecialRuleDefinition.Description` via a per-book glossary. Implemented + suite green; awaits GUI hand-verify. ([WorkItems/259](WorkItems/259-army-forge-rule-tooltips.md))

## Victory & scoring

- [~] 257 — Team-based victory scoring: teammates pool objectives, unique top team wins, banner names every winning player ("Alpha and Bravo win!"); `GameResult.WinnerPlayers` added, 1v1 results byte-identical. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/257](WorkItems/257-team-victory-scoring.md))

## Transport

- [~] 406 — Deploy a unit inside a friendly transport that is in Ambush or not yet deployed; cargo travels with it and stays out of play until the transport arrives. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/406](WorkItems/406-embark-into-reserve-or-undeployed-transport.md))
- [~] 335 — Deploying into a transport was reachable only by pressing Back: `SelectionRequest.CancelLabel` lets the stage name its exit, so the button reads "Deploy Normally" (and the CLI, which had no cancel path at all, lists it as `[0]`). The AI now never embarks at all (owner's call - no drop-off plan), at both the deploy prompt and the action menu. Implemented + tested + headless-verified; awaiting GUI hand-verify. ([WorkItems/335](WorkItems/335-deploy-normally-button.md))

- [~] 315 — Duplicate-named units in transports were indistinguishable in the activation picker: engine label suffix "Warriors (in Rhino)" + GUI hover rings the transport (distinct style) + canvas-hover on a transport emphasises its occupants' rows (#286 two-way rule). ([WorkItems/315](WorkItems/315-embarked-activation-disambiguation.md))

- [~] 097 — Disembark/embark full movement: owner ruled the 6" exit leash IS the move (RAW), so disembark keeps the circle but now records the real distance (Slow units can't hop 6" and shoot) and charge-out is pinned; embark became move-first-then-board from 1" contact, with a greyed "move up first" menu hint. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/097](WorkItems/097-transport-full-movement.md))

## AI agent (Tactician)

Master plan: `docs/ai-agent-plan.md` (heuristics -> MCTS -> learned value net; gates, invariants, vocabulary).

- [ ] 497 — Verify the 31 new bot army lists before they ship: verified 2026-12-25 (load, points, rules, spells clean; 4k Battle Brothers mid-table), awaiting Chris's review. ([WorkItems/497](WorkItems/497-verify-new-bot-army-lists.md))
- [ ] 498 — Swift ignores Slow: implemented 2026-12-25 (data only, books re-baked, 7 lists reforged), awaiting Chris's review. ([WorkItems/498](WorkItems/498-swift-ignores-slow.md))
- [ ] 499 — Primal / Royal Warrior family: a 6 to hit earns a follow-up attack (was an automatic hit): implemented 2026-12-25, awaiting Chris's review. ([WorkItems/499](WorkItems/499-extra-attack-on-six.md))
- [ ] 496 — Remove the old-bot measurement switch (`UctOptions.Legacy`, `bench --old-bot`) once the patch notes are written. ([WorkItems/496](WorkItems/496-remove-old-bot-measurement-switch.md))
- [ ] 495 — "Mastermind" bot: a planning layer above the Strategist (timing, coordination, commitment; triggers); design fork first. ([WorkItems/495](WorkItems/495-mastermind-bot-planning-layer.md))
- [ ] 494 — Cast-assist prompt does not show a human what is already committed to the roll (the bot now reads it). ([WorkItems/494](WorkItems/494-cast-assist-prompt-shows-running-modifier.md))
- [ ] 501 — AI game setup: side choice takes the first zone offered, deployment ignores cover and firing lanes, terrain and objective placement ignore the bot's own army; seven facets, facets 1-3 built and benched: side choice kept (measured gain), cover and hiding shooters are off in play (no gain), lane choice kept (neutral); terrain facet closed; facet 4 and the rest of 6 open. ([WorkItems/501](WorkItems/501-ai-setup-side-choice-deployment-terrain.md))
- [ ] 500 — AI casts one-shot buffs and debuffs instead of damage spells: attack buffs / debuffs now priced by the damage they add or prevent; on branch `500-spell-buff-pricing`, defensive and morale buffs still flat-priced. ([WorkItems/500](WorkItems/500-ai-one-shot-buffs-outbid-damage-spells.md))
- [ ] 493 — AI gun units rush forward or ram instead of shooting; valuation, not exploration; two saved positions. ([WorkItems/493](WorkItems/493-ai-gun-units-rush-or-ram-instead-of-shooting.md))
- [ ] 492 — AI is not offered a charge on an enemy 2.2" away beside impassable terrain; traced, repro save. ([WorkItems/492](WorkItems/492-ai-charge-not-offered-beside-impassable-terrain.md))
- [ ] 489 — A boxed-in unit was offered no move toward the objectives in front of it: cause fixed (mixed-base formations); a 6" Contest and one crowded rush remain. ([WorkItems/489](WorkItems/489-ai-boxed-in-unit-gets-no-objective-candidates.md))
- [ ] 487 — Search edge values (and under load a few visit counts) differ between two PROCESSES on the same seed at `iters:N`, though one process reproduces exactly; cause untraced. Found in Phase D. ([WorkItems/487](WorkItems/487-search-values-differ-between-processes.md))
- [ ] 475 — The AI never uses Teleport (no candidate, no placement resolver: it plays a Teleport unit as if the rule were blank), and Dash, Hit & Run and the Hero morale aura are likewise unbuilt (#474 phase 3 left them; no lab-pool army carries them). Needs armies that field them and Chris's games to judge. ([WorkItems/474](WorkItems/474-strategist-3-6-retune.md) notes 2026-11-12/13)
- [~] 191 — Tactician AI agent umbrella: B (MCTS) gate MET 2026-09-06 (step 10 v5: 70.1% vs A at the shipping budget, every panel cell >= 50, 1k-4k + 2v2; P4 contest macro + marker terms shipped on engine b36cfca, slice 72.9 vs 71.9 flat, Orks 26 -> 44); L1 merge awaits Chris's verbatim games; step 11 C replan DONE 2026-09-06 (3 sign-offs pending: schema v3, drop generator item, plain-C# MLP), step 12 next per `docs/tactician-bc-campaign.md` on branch `tactician-bc`. ([WorkItems/191](WorkItems/191-tactician-agent.md))
- [~] 264 — Tactician unit behind large impassible terrain rushes sideways/backwards round 1: all 8 causes fixed and merged to master, 11 pins green (`TacticianWalledUnitTests`); issue 1's melee half folded in 2026-07-25. Open: 8b hysteresis (owner's call, deferred) + GUI eyeball check. ([WorkItems/264](WorkItems/264-tactician-walled-unit-lateral-retreat.md))
- [~] 296 — Tactician crowded-game drift (#264's friendly-congestion + team-game sibling): 2v2 scoring is team-BLIND (teammate priced as enemy everywhere but deployment/spells), screen credit pays behind the ward, no front-first activation order, markers undervalued vs safety. All four fix slices landed + observation-verified; pool bench in progress. ([WorkItems/296](WorkItems/296-tactician-crowded-game-drift.md))
- [~] 297 — Objectives held per SIDE (Chris's call): allied players guarding one marker no longer contest it to neutral; `ITeamExtensions.ReconcileObjectiveOwner` is the one authority for reconcile + AI projection, 1v1 bit-identical. Backend done; UI treatment (team-colored markers/scoreboard) awaiting Chris's pick. ([WorkItems/297](WorkItems/297-team-owned-objectives.md))
- [ ] 360 — Move-penalty shooters (Indirect/Mobile Artillery): retaliation never prices the Mobile Artillery unmoved-token forfeit; forced approaches should overshoot for range slack + objective coverage. Filed with fix sketches. Was #357 pre-reconciliation-55. ([WorkItems/360](WorkItems/360-artillery-move-economics.md))
- [~] 362 — Move/placement input fixes: click on the selected model places (small moves for big bases), placement rotation gates split (wheel=mouse, R=keyboard), group mode faces the unit along ONE heading, Tab cycling added to single-mode consolidation. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/362](WorkItems/362-move-placement-input-fixes.md))
- [ ] 389 — Walled-in rear shooter (WarriorSistersMovedLaterally save) activates on a PHANTOM kill urgency, then slides laterally. Option 1 shipped (Chris's pick): urgency kill term grounded in standing room + the planner's #363/#384 sight gate; save re-measures 1.00->0.19 with the pick flipping front-first. Pool-gate A/B pending; options 2/3 held for re-observation. ([WorkItems/389](WorkItems/389-rear-shooter-phantom-urgency-lateral-slide.md))
- [ ] 364 — Melee threat is straight-line: `MeleeThreatReach` prices a charge through Impassible terrain that the real charge has to walk around, so the AI over-fears melee behind hard cover. Path-side sibling of #363, split out of it. ([WorkItems/364](WorkItems/364-melee-threat-through-impassible.md))

## Networking & infrastructure

Internet-play readiness pass (QF1-10) landed 2026-07-08 — password gate, keepalive/NoDelay, single-buffer
frames, targeted PlayerID assignment, greeting-timeout eviction, post-launch join gate, client host-loss
detection, host-IP display, DNS host entry. (Detail was in `NetworkingHandoff-2026-07-08.md`, deleted
from the tree 2026-08-12 - recover it from git history if needed.) Remainders below.

- [~] 187 — Disconnect recovery: a dropped connection now ends with its own `EGameOutcome.Disconnect`, and the host auto-writes `Saves/recovery-<utc>.fdgsave` (newest 5) named on the game-over card; rejoin covered by the suite's first real-socket tests (saved-PlayerID adoption, distinct slots). Implemented + tested; awaiting the two-machine hand-verify in the detail file. ([WorkItems/187](WorkItems/187-disconnect-recovery.md))
- [~] 188 — Multi-remote-client support: live-test 3+ players / 2+ remote clients. Shared multi-client loopback fixture + 12 lobby tests landed 2026-08-08 (identity/QF5 pin, roster order, teams); in-game routing (#088), N-client log de-dup and the #076 drop path are testable on it but uncovered, and the live multi-machine verify is still open. ([WorkItems/188](WorkItems/188-multi-remote-client.md))
- [~] 189 — Broadcast gating (roster-only) DONE + tested; configurable listen/connect port DONE (both modals, `NetworkProtocol.DefaultPort`, browser auto-fills from listing). Engine `46f387d`; awaiting GUI hand-verify of the port fields. ([WorkItems/189](WorkItems/189-broadcast-gating-configurable-port.md))
- [~] 190 — Networked clients never received mid-game token updates: host-side `TokenChangeBroadcaster` re-Sets the owning UnitData/ModelData on any token add/count-change/removal (Option A, rides the existing update path). Implemented + tested 2026-07-26; awaiting GUI/live hand-verify. ([WorkItems/190](WorkItems/190-networked-token-sync.md))
- [~] 271 — Server browser: $0-tier master list server (Cloudflare Worker registry, TTL heartbeats) + "List publicly" host checkbox + browser-first join UI. P1-P3 + deploy + UPnP auto-forward done 2026-07-23; remaining: lobby status surface, GUI hand-verify, live 2-machine + real-router UPnP test. ([WorkItems/271](WorkItems/271-server-browser.md))
- [ ] 058 — (low) Migrate message/save serialization off Newtonsoft onto System.Text.Json; pure consolidation. ([WorkItems/058](WorkItems/058-stj-migration.md))
- [ ] 057 — (low) Make state-machine contexts store-backed/serializable so #052's `GameProgressData` mirror can be deleted; deferred for risk.
- [ ] 054 — (low) Client-initiated save: host produces the `.fdgsave` on the client's behalf. Follow-up to #052.

## Client / renderer

- [ ] 469 — Teal weapon-range ring draws raw weapon range, no range rules (Highborn +4", a hero aura's Enhanced Highborn +4"); the green fire lines use the engine's effective range, so the two disagree. ([WorkItems/469](WorkItems/469-range-ring-ignores-range-rules.md))
- [~] 405 - Lobby could add local players and bots but never drop one, and the four add buttons
  said nothing about what each gets you. Per-row Remove (engine owns the policy; host's own row,
  connected clients, resumed/launched lobbies excluded) + tooltips. Implemented + tested;
  **awaiting GUI hand-verify**. ([WorkItems/405](WorkItems/405-lobby-remove-player-and-button-tooltips.md))
- [~] 397 - Combat Calculator: new main-menu screen pitting unit A against unit B (Shooting/Melee tabs), each side built Forge-style (upgrades, combined squads, joined hero) from a bundled book or a loaded .fdgarmy. Expected hits/wounds come from running the REAL stage chain in a throwaway sandbox, never a mirror; every bundled unit probed. Bell curve + strike-back explicitly deferred. Implemented + tested; **awaiting GUI hand-verify**. ([WorkItems/397](WorkItems/397-combat-calculator.md))
- [ ] 398 - Combat Calculator visual/usability pass: headline block in LargeFont, one pipeline row per weapon with shared chips and the #292 rule underline, situation bar beside the results, wrapped upgrade lines, per-column unit tabs, banded distance track, font-derived chrome. Also fixed the Forge abort its round-3 wrapping introduced. ([WorkItems/398](WorkItems/398-combat-calculator-ux.md))
- [~] 393 - Large 3-point terrain pieces: the heavy tier was seven pieces, so games placed one of each. Ten palette-only templates added (9-11.5" long side, all four filter types), auto layout untouched. Implemented + tested; **awaiting GUI hand-verify**. ([WorkItems/393](WorkItems/393-large-terrain-pieces.md))
- [~] 394 - Terrain picker type filter: All / Impassible / Cover / Difficult / Dangerous buttons above the piece list, filtering as a pure view (pool indices untouched). CLI picker deferred. Implemented + tested; **awaiting GUI hand-verify** (the ImGui row is not unit-testable). ([WorkItems/394](WorkItems/394-terrain-picker-type-filter.md))

- [~] 386 — Dice panels froze mid-tumble while wounds resolved audibly (seen while screen-recording): #327's hover-freeze captured a parked/stale cursor as the stack grew to meet it, and froze the engine-paced part. Hover now freezes the linger only + `IsCursorOnScreen` gate. Implemented + tested; awaiting user re-record. ([WorkItems/386](WorkItems/386-dice-stack-hover-freeze-desync.md))
- [~] 344 — Options slider for how long dice-roll popups stay up (1/3x .. 2x, default 1x): scales the panel's LINGER only, never the engine-paced tumble. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/344](WorkItems/344-dice-popup-duration-option.md))
- [~] 346 — Terrain placement panel said "Right-click or Esc to switch template" (Esc opens the menu, #248), so the only way-out hint named the wrong key; now Backspace/right-click, in a visible colour, both placement steps, plus footprint/height/rules-effect lines for the piece being placed. Implemented; awaiting GUI hand-verify. ([WorkItems/346](WorkItems/346-terrain-placement-hints.md))
- [~] 347 — Health bars gained casualty ticks: a hairline at every model-loss boundary (Tough-aware, none for one-model units), so "how many more hits before a body drops" reads off the bar. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/347](WorkItems/347-health-bar-casualty-ticks.md))
- [~] 343 — Deployment undo at action granularity (`PlacementHistory`: group drop / drag-edit / Restart reverse as one gesture each) + app-wide scheme pinned: right-click = undo, Backspace = back, never undo (movement/consolidation Backspace-undo removed); Auto-place button deleted (AI/CLI auto-place separate, untouched). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/343](WorkItems/343-deployment-action-undo.md))
- [~] 337 — A Shaken unit looked like any other in the activation picker: engine appends `(Shaken - recovers)` to the option label (CLI too), GUI draws it amber, underlined, hover-explained. Implemented + tested + headless-verified; awaiting GUI hand-verify. **Open:** the "moved into contact, never asked to charge" report it was filed beside is NOT explained by this (owner ruled out Shaken) — gate proven base-to-base + pinned, two candidates left, needs a log. ([WorkItems/337](WorkItems/337-shaken-badge-in-activation-picker.md))
- [~] 338 — Centered Notice banners ran 900ms (under 400ms at full alpha) - unreadable, and too brief for two to ever coexist, so #327's stack was unreachable in play. Now 2400ms; engine pause unchanged (still a 300ms lead-in). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/338](WorkItems/338-notice-banners-too-brief.md))
- [~] 336 — Melee weapon rules read like shooting's: engine sends them structured (`OptionRules`), the buttons underline the names in place with hover text, and a hover-fed details strip replaces the block of prose under every button (#298). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/336](WorkItems/336-melee-rules-match-shooting.md))
- [~] 322 — "Waiting on" line in the status HUD: second smaller top-center line listing non-local players' outstanding tasks (dim prefix + player-colored name + task), replacing the removed Outstanding Tasks window; engine exposes `LocalPlayerIDs`. Implemented + tested; awaiting networked GUI hand-verify. ([WorkItems/322](WorkItems/322-waiting-on-hud-line.md))
- [~] 310 — Per-user config file (`~/.config/fdg/config.json`, `%APPDATA%\FDG` on Windows, `FDG_CONFIG_DIR` overrides): remembers the player name (default `Newbie`, replacing "Mr. Host"/"Mrs. Client") and the last hosted game's dialog + lobby settings; the battlefield stays randomized. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/310](WorkItems/310-user-config-file.md))
- [~] 162 — Tactical overlay: opportunity fields + per-model instruments (instruments call real rules, never the field texture). P0 scaffolding done; P1-P7 remain. Threat frontiers were removed by #247 (the discs still feed movement snap). Design doc: `docs/tactical-overlay-plan.md`. ([WorkItems/162](WorkItems/162-tactical-overlay.md))
- [ ] 161 — Resolver UI consistency pass: stat/highlight parity, right-click undo on deploy, shared canvas-selector base (also absorbs the `GuiModelSelectionResolver` alive-filter gap), dialog chrome. Findings + canonical click scheme in the detail file. ([WorkItems/161](WorkItems/161-resolver-consistency.md))
- [~] 056 — Presentation beat stream: architecture shipped and live on master; remaining animation polish + a hands-on pass. ([WorkItems/056](WorkItems/056-presentation-beat-stream.md))
- [~] 268 — Terrain palette split from the auto layout (which fed both, so appending would have made every generated map denser): 18 new templates, mostly small impassible objects, plus an optional `TerrainPieceEntry.Name` so a 30-row picker reads. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/268](WorkItems/268-terrain-palette-expansion.md))
- [ ] 374 - Tactician over-commits under Declare First: its score reads live wounds, so with no dice
  between declarations every weapon sees an undamaged target and the whole arsenal piles onto one unit.
  Split from #371; the request already carries the declarations. ([WorkItems/374](WorkItems/374-tactician-declare-first-overkill.md))

- [ ] 373 - Bolt Action turn style: random activation order weighted by activations remaining. Declared in
  `ETurnStyle` and synced/saved, but no rules code reads it; the lobby dropdown was removed 2026-08-11
  pending a real implementation. ([WorkItems/373](WorkItems/373-bolt-action-turn-style.md))
- [ ] 049 — Multi-pool terrain selection: lobby picker for which `TerrainLayoutFile` feeds AutoFromLayout / Alternating. Spun off #002.
- [~] 301 — "Alternating: Points" terrain mode: pieces cost 1-3 points, each turn spends a per-turn allowance from a pre-dealt personal total (20/3 two players = 11/9), first-piece debt allowed but never while repaying; old mode relabeled "Alternating: One Per". Implemented + tested; awaiting GUI hand-verify. Was 299 pre-reconciliation-32. ([WorkItems/301](WorkItems/301-alternating-points-terrain.md))
- [~] 055 — Special-rule attribution in resolvers: (a) movement overlay + (b) shooting resolver done; remaining (c): markers on units carrying relevant defensive/relational rules (e.g. a Stealth tag at the source).
- [~] 221 — Lobby color picker: 8-color RTS-style dropdown per player row, picks synced through the lobby protocol (engine `ColorIndex` + protocol v3), no stealing of defaults or picks. Awaiting GUI hand-verification (incl. a live two-machine check). ([WorkItems/221](WorkItems/221-lobby-color-picker.md))
- [ ] 222 — Tie dice rolls (`RollOffBeat`) take too long; tune beat/overlay pacing. ([WorkItems/222](WorkItems/222-dice-roll-speed.md))
- [~] 223 — Deploy/activate unit picker: hovering a valid option raises a full-spec stat tooltip (shared `UnitStatBlockRenderer`). Implemented; awaiting build + GUI hand-verification. ([WorkItems/223](WorkItems/223-deploy-option-tooltip.md))
- [ ] 224 — (exploratory, unconfirmed) Persistent "selected unit" inspector panel: stat detail, charge/shoot threat radius, hover-to-explain special rules. ([WorkItems/224](WorkItems/224-persistent-unit-inspector-panel.md))
- [~] 227 — Hero indicator: white dark-outlined star on the hero model's base + hover-tooltip tag with the hero's own Q/D. Implemented + tested; awaiting GUI hand-verification. ([WorkItems/227](WorkItems/227-hero-visual-indicator.md))
- [~] 342 — A joined hero was anonymous: its name died at the merge (`HeroAttachment` never captured it, `ModelData` has none), so no display could print it. Name + points now ride the attachment; tooltip tag, tooltip model header, and both army-list modes name the hero. Implemented + tested; awaiting GUI hand-verify. Log lines naming only the host unit deferred. ([WorkItems/342](WorkItems/342-name-joined-heroes.md))
- [ ] 228 — Terrain texture shifts when zooming (texture likely sampled in screen space, not table space). ([WorkItems/228](WorkItems/228-terrain-texture-zoom-shift.md))
- [ ] 229 — (exploratory) Bottom in-game menu should maybe be its own panel; confirm which strip + intent before building. ([WorkItems/229](WorkItems/229-bottom-menu-own-panel.md))
- [~] 230 — #162's ghost-anchored opportunity field (LoS + cover aware, GPU) extended to placement via a new `IGhostFieldSource` opt-in, so deploy/ambush/disembark/teleport show what the spot would reach; `V` toggles. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/230](WorkItems/230-placement-weapon-range-rings.md))
- [ ] 231 — Remove the LoS blocking-line visual from shooting (confusing when a valid target stands in front of the blocker). ([WorkItems/231](WorkItems/231-remove-los-blocking-lines.md))
- [~] 247 — Range/threat overlay UI: slice 1 built 2026-07-26 — `FieldAnchorPlan` collapses the anchor decision to one contest (hover > pin/ghosts > placement, exactly one field), hover anchors on any unit, `V` is the global toggle, rebuilds signature-cached; the `GhostAnchoredField` mode and the red threat frontiers (F, Q5 option a) both retired. Legend still open; awaiting GUI hand-verify. ([WorkItems/247](WorkItems/247-range-overlay-ui.md))
- [~] 233 — Add a dice-roll beat for casting: `CastSpellStage` presents a "Roll to Cast" `DiceRolledBeat` with the shifted threshold. Implemented + tested (with #244); awaiting GUI hand-verify. ([WorkItems/233](WorkItems/233-cast-roll-beat.md))
- [~] 237 — Single-option pick shortcuts: shooting pre-selects a sole fireable target, sole-defender charge shows a one-click confirm card (keeps #202's Back), Enter = Auto-assign All. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/237](WorkItems/237-single-option-pick-shortcuts.md))
- [~] 238 — Attack animation now plays WHILE the to-hit dice tumble (AttackBeat is a zero-lead-in held beat) + gunshot/melee sound per volley instead of once. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/238](WorkItems/238-attack-dice-overlap-volley-sound.md))
- [~] 239 — Weapon effect sets: 13 ranged / 10 melee themed visual+sound styles baked into books/armies as explicit keys (faction defaults + global fallback), truthful hit/miss impacts + impact sounds. Implemented + tested; awaiting GUI hand-verify (checklist in detail file). ([WorkItems/239](WorkItems/239-weapon-effect-sets.md))
- [~] 245 — Dice roll panel redesign: bottom caption strip, target badge, overlap ghost-fade; v2 roll-offs join + toolbar vertical; v3 glance metadata (category stripe/word, who-vs-who context, modifier + proc chips, stretched beats — engine + app). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/245](WorkItems/245-dice-caption-strip.md))
- [~] 327 — Dice panels outlive their beats and stack (oldest anchored at the bottom, newest on top, dimmed by depth, hover to freeze) instead of the next roll evicting the last; attacks animate on a concurrent list. Roll pacing deliberately unchanged. Implemented + tested; awaiting GUI hand-verify (checklist in detail file). Was #322, then #325 - see reconciliation 45. ([WorkItems/327](WorkItems/327-dice-stack-non-blocking.md))
- [~] 328 — Token reads crashed the renderer mid-draw (`Collection was modified` out of `TokenChipRenderer`): `TokenContainer` handed out its live list / a lazy view, so the render thread enumerated while a rule mutated. Locked reads + snapshots, contract pinned on `ITokenContainer`. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/326](WorkItems/328-token-container-render-thread-race.md))
- [~] 246 — In-game escape menu (Esc): Save/Load/Options/quit-to-menu/quit; bottom-left toolbar collapsed to one Menu button, Field GPU/CPU button deleted. Implemented (S1-S3) 2026-07-18; awaiting GUI hand-verify. ([WorkItems/246](WorkItems/246-escape-menu.md))
- [~] 248 — Resolver keyboard hotkeys (fixed action letters, list numbers/arrows/Enter) + engine back-out of a pristine activation (extends #202, absorbs part of #161). Implemented + tested 2026-07-19; awaiting GUI hand-verify. ([WorkItems/248](WorkItems/248-resolver-hotkeys-and-backout.md))
- [~] 250 — Per-model visuals now follow the base shape: 4 raw-circle draws (spotlight halo, shooting target rings, ghost threat ring, cast-assist) + 4 dropped-facing call sites, plus a new `DrawOutlineRaylib`. Implemented 2026-07-19; awaiting GUI hand-verify. ([WorkItems/250](WorkItems/250-per-model-visuals-follow-base-shape.md))
- [~] 251 — Ruler overlay measured rectangular bases as circles (inscribed radius): edge reading and snapping now use the engine's facing-aware shape geometry; nose-to-nose bikes were reading ~0.98in too far. Implemented 2026-07-19; awaiting GUI hand-verify. ([WorkItems/251](WorkItems/251-ruler-shape-aware-measurement.md))
- [ ] 252 — Anchored field texture ignores the #201 cover proximity rules (tint over-paints cover; pips/aim lines already truthful): needs per-piece polar cover intervals, target-anchored mode first; approach + estimate in the detail file. ([WorkItems/252](WorkItems/252-field-cover-proximity-truthfulness.md))
- [~] 278 — 2026-07-25 playtest fixes: spillout dice batched into one row; all-saved volley morale pinned (already fixed by #254, real-path regression added); Harassing strike-back move verified rules-legal (no change); Toast banner on Shaken recovery (both paths). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/278](WorkItems/278-playtest-fixes-2026-07-25.md))- [~] 266 — Console word-wrap (the `HorizontalScrollbar` flag was widening the wrap rect to the content, so `TextWrapped` never bit) + resolver/console split moved from 50% to 60% of screen height, which widened every docked resolver at once. Implemented; awaiting GUI hand-verify. ([WorkItems/266](WorkItems/266-console-wrap-and-panel-height.md))
- [ ] 253 — New movement visual: colored area showing where ending your move earns the cover bonus vs a pinned enemy (#201-aware, samples `VoidsCover`); attacker-side "shoot over this wall" sibling facet awaiting owner call. ([WorkItems/253](WorkItems/253-cover-bonus-placement-visual.md))
- [ ] 285 — Self-contained file dialogs: TinyDialogs silently no-ops on Linux without zenity (Arch/i3 user report); plan an in-app ImGui picker (fallback vs primary = open design fork), all call sites behind one seam. Dist README pacman line shipped as stopgap. ([WorkItems/285](WorkItems/285-self-contained-file-dialogs.md))
- [~] 286 — Assign Wounds: hovering a model on the table now rings it and highlights (+ scrolls to) its dialog row; only the row -> model direction worked before. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/286](WorkItems/286-assign-wounds-canvas-hover.md))
- [~] 287 — Fractional wounds display rounded to hundredths everywhere via a shared `WoundFormat` (hover tooltip printed `8.666667`; Assign Wounds' `F0` hid the `.4` of a 3.4 pool). Implemented + tested; awaiting GUI hand-verify. ([WorkItems/287](WorkItems/287-fractional-wound-display.md))
- [~] 288 — Late-deploy (Ambush) panel: the 118px unit-stat scroll box now fills the panel (footer costed first) and carries the hover-tooltip treatment incl. rule descriptions. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/288](WorkItems/288-late-deploy-stat-panel.md))
- [~] 289 — Decisive rolls (morale, cast, objective D3, Storm, token shed) render as real dice in probabilistic mode instead of an expected-value bar: `DiceRolledBeat.FromDecisive`. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/289](WorkItems/289-decisive-rolls-render-as-dice.md))
- [~] 292 — Shoot panel weapon rows show special rules as underlined, individually hoverable names (new in-game `RuleHoverText`) + a Rules block with descriptions in the Details pane. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/292](WorkItems/292-weapon-select-rule-hovers.md))
- [~] 298 — Resolver option buttons were hardcoded 28-32px while the font is `18f * uiScale`: row height (and every pixel step sitting next to text) now derives from the line height, shared via `ResolverPanelLayout.OptionRowHeight`. Melee weapon menu also gained its rules' descriptions as option subtext. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/298](WorkItems/298-resolver-option-button-height.md))

## 2026-06-10 audit follow-ups

From `Audit-6-10-2026.md`, with `Audit-6-10-2026-Followup-2026-07-06.md` as the status diff. Both were
deleted from the tree 2026-08-12; recover them from git history if a follow-up needs the detail.

- [ ] 062 — Store hygiene: name-keyed type map, single non-generic `DataBinding<>` converter, free-list `Create`. (The rename-fragility *risk* is already closed by #070; this is internal cleanup.)
- [~] 065 — Networking tests: concurrent-send interleaving, wider lobby protocol coverage. (Stale claim corrected 2026-08-08: real-TCP tests DO exist — `FdgHostConnectionLimitTests` (#266) and `ResumeRejoinNetworkTests` (#187) — and the shared multi-client loopback fixture landed via #188.)
- [ ] 066 — AI resolver legality tests: ~9 of 14 resolvers still uncovered; one legality test per resolver + `AiUnitClassifier` scoring pin.
- [ ] 068 — Split engine tests into their own project (NUnit/Moq/Test SDK currently compile into the shipping engine assembly).
- [ ] 160 — Audit the STJ rule-attachment blob for type-rename fragility (sibling of #070; spot-checked rename-safe via `kind` tags, needs an exhaustive pass).
- [ ] 080 — GameModel cleanup: duplicate `OutstandingTaskLister` construction; remove or promote `FDGServer.TEST_SINGLE_TURN`.

## 2026-07-06 special-rules audit follow-ups

From `SpecialRulesAudit.md` (15 fixes already landed; plan detail, file paths, and approach live in its section 5).

- [~] 168 — Rule-load diagnostics surfaced in the UI: aggregated "N rules ... not implemented" in the game log at launch (buffered `RuleLoadWarnings`, GUI modes) + live army-builder pane lines on a store-free `ArmyRuleAudit` parity-pinned to the launch path. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/168](WorkItems/168-rule-load-diagnostics-ui.md))
- [~] 164 — `DealHits.WithRules` resolver seam so Blast(3) multiplies pre-attack/Strafing hits (Breath Attack residual). Shared `SyntheticHitResolution` fold + dispatch-time rule resolution landed 2026-07-19 (also fixed Strafing dropping the effect's AP); awaiting GUI hand-verify. ([WorkItems/164](WorkItems/164-dealhits-withrules-seam.md))
- [ ] 165 — Dangerous-terrain deaths don't reach `UnitDestructionNotifier`: widen `ApplyDangerousTerrainEffects` to carry the moving unit; also decide/record rout kill-attribution.
- [ ] 166 — Test-suite upgrades umbrella: fire-lint DONE 2026-07-08 (`RuleFireLint` over catalog + supplement); remaining: `RuleInteractionTests`, `SaveLoadRoundTrip` helper, probabilistic-dice variants, wire-crossing request, real Tough ordering test. [Notes](WorkItems/166-test-suite-upgrades.md)
- [~] 167 — Human-testing workflow tools umbrella: scenario compiler (`--make-scenario`), lobby-skip `--scenario` launch, and seeded dice DONE 2026-07-08; remaining: `--gen-ledger` manual-test ledger, OPR import reconciliation report. ([WorkItems/167](WorkItems/167-human-testing-tools.md))

## 2026-07-07 audit follow-ups

From `Audit-2026-07-06-New-Subsystems.md` (13 smaller findings were fixed in that pass; its §8 was the
full bug log). Deleted from the tree 2026-08-12 - recover from git history if needed.

- [ ] 184 — Counter strike sequencing: engine's whole-unit role swap vs RAW per-weapon interleave (counter weapons first, charger, then the rest); exact for homogeneous units, over-grants for mixed/hero-joined ones. Deferred by design from #183. [Notes](WorkItems/184-counter-strike-sequencing.md)
- [ ] 171 — Army Forge: enforce `UpgradeSection.MinPicks` (importer sets it for OPR "exactly" selects; validator errors on under-pick). Dormant today. Relates #156.
- [ ] 172 — Army Forge: combined-unit asymmetric rule values (`Tough(3)` + `Tough(6)`) both survive the merge and only the first is read — needs a ruling (max / warn / forbid). Relates #156/#107.
- [ ] 173 — Caster: port the `RequiredToken`/`RequiredRule` checks from `PreAttackTargeting` into `SpellTargeting`. Dormant today. Relates #033/#034.
- [ ] 174 — Caster: `SingleModel` + `MaxCount > 1` misattributes every target's wounds to one model — validate at army load or re-pick per target. Relates #034.
- [~] 175 — Fear vs Fearless joined-hero gating asymmetry: **rulebook check DONE 2026-07-22 — asymmetry is correct** (v3.5.1: Fearless says "where all models have this rule", Fear(X) is per-model; 3.6 made Fearless "most models", #428). The adjacent gap it found — a joined hero's Fear never fired, the melee-winner dispatch passed no models — is fixed 2026-08-02 + tested; awaiting GUI hand-verify. ([WorkItems/175](WorkItems/175-fear-fearless-hero-gating.md))
- [ ] 176 — `UnitCreationRules.cs` missing `OperationExecutor.Execute`: needs async conversion of `FDGServer.BuildContextAndLaunch`'s chain. Harmless until a creation-time rule uses imperative ops.
- [ ] 177 — `AssignWoundsResults` residual cleanup: float `==` in `IsFinishedAssigning`, misused `ArgumentOutOfRangeException` ctor, documented wound-split exploit window. Relates #023/#024.
- [ ] 178 — (low) Save version migration hook (`IGameSaveMigrator`): deliberate deferral until a version bump is real; filed so it isn't forgotten. Relates #070/#160.
- [ ] 181 — `RuleValidator` rejects definitions referencing `Condition`/`Effect` members that don't override their throwing base — defensive (the stub list is currently empty); complements #166's lint.

---

## Age of Fantasy

Same core ruleset as GDF; 40 faction books. Verified rules/spells reference doc lives outside the repo (`GDF Armies/Age of Fantasy/`, local only). Appraisal 2026-08-22: ~94% of 852 rule instances resolve via existing behavior modulo renames; all 240 spells fit existing spell-effect patterns.

- [~] 381 — AoF Retreating Strike: owner-ruled 2026-08-31 (chosen moves only, Harassing fires first, move-back excluded, Shaken blocks) and implemented same day - Movement_OnMoveResolved lit, def is pure data, census 0 dead both corpora. Awaiting GUI hand-verify (checklist in detail file). ([WorkItems/381](WorkItems/381-retreating-strike.md))
- [ ] 378 — AoF armies in the Army Forge: implemented (40 books bundled, GameSystem field, system filter combo; the lobby mixed-system warning was replaced by #402's Army Source setting) - awaiting GUI hand-verify. ([WorkItems/378](WorkItems/378-aof-army-forge-books.md))
- [~] 379 — AoF weapon animations + sounds: 12 effect sets shipped (Arrow form for arrows/bolts/javelins/ballistae, sling/breath/arcane styles, 5 melee incl. cross-system great-weapon-smash, toxic-rend, bombing-run) + 24 synthesized cues + assigner gap fixes. Implemented + tested; awaiting GUI hand-verify. ([WorkItems/379](WorkItems/379-aof-weapon-effects-av.md))

---

## Awaiting verification

Implemented, merged, suite green — held open only until confirmed by hand in the running app.
Tick and move to the archive once verified. The detail files carry the full ledgers.

- [~] 458 — A rejected player reply no longer ends the game: move/consolidation Done gates call the engine validator, the engine re-asks then holds instead of throwing, and placement gains an engine-placer Auto-place so a no-legal-spot placement can't hang (Discord "Breaks cohesion" Game Over, v0.3.0). Verify: the GUI checks in the detail file. ([WorkItems/458](WorkItems/458-invalid-reply-game-over.md))
- [~] 326 — Single-model moves show a roster of the unit's models with each one's distance travelled: pick by row click, Up/Down, Tab/Shift+Tab, or the table click #295 left as the only way in (which a playtester never found). Space stays Confirm. Consolidation gets the same roster as slice 2. Verify: the six GUI checks in the detail file. ([WorkItems/326](WorkItems/326-single-model-move-roster.md))
- [~] 324 — A single-target "Replace all X" now leaves the copies that specialist swaps below it were bought for (5 pistols, trade 1, then replace-all -> 4 rifles + the 1), and "-es" plural targets match ("Bashes" -> the "Bash" weapon, which was silently free). Multi-target all-swaps (88 corpus pairs) deferred pending the aggregate weapon-model question. Verify: DAO Union Tactical Grunts - take "Replace all Pulse Rifles" then "Replace one Pulse Rifle -> Plasma Rifle"; expect 4 carbines + 1 plasma at 150 pts. ([WorkItems/324](WorkItems/324-all-swap-yields-and-plurals.md))
- [~] 323 — Replace upgrades starved by a later section: a Replace whose targets another section grants (Titan Lords "Replace any Heavy Hammer" above the shield swap that buys the second hammer) now banks the shortfall and settles it after every section applies, so both hammers swap and an OPR import keeps both. Verify: in the Forge, trade a War Errant Mini-Titan's Titan Shield for a Heavy Hammer, then swap BOTH hammers (385 pts, no hammer left). ([WorkItems/323](WorkItems/323-starved-replace-upgrade.md))
- [~] 202 — 2026-07-09 playtest fixes (Esc no longer quits; Fast/Very Fast reach Rush+Charge; ranged morale once per defender after shooting; Move/Charge/Disembark back-out; Ambush reserve is unit state, not an origin position). Verify: the six checks in the detail file. ([WorkItems/202](WorkItems/202-playtest-fixes-2026-07-09.md))
- [~] 003 — Force-org validation warnings. Verify: build an over-points / 3+ hero / 4+ same-unit army — amber warnings appear; save + launch never blocked. ([WorkItems/003](WorkItems/003-force-org-validation.md))
- [~] 108 — AI deploy coherent block packing. Verify: AI deploys tight square-ish grids, no stranded or scattered models. ([WorkItems/108](WorkItems/108-ai-deploy-cohesion.md))
- [~] 150 — Base-shape geometry everywhere (unified collision, swept paths, LoS, pile-in, previews). Verify: play a rect-base/aircraft army — placement, movement clamps, LoS, pile-in respect the true oriented shape. ([WorkItems/150](WorkItems/150-base-shape-bounding-radius-remnants.md))
- [~] 157 — Takedown per-shot target picks. Verify: fire HEF Snipers (3+ Sniper Rifles) — one canvas pick per shot, spreadable across models. ([WorkItems/157](WorkItems/157-takedown-per-shot-picks.md))
- [~] 158 — Dead models in shooting chooser + stale rings. Verify: shoot a unit that has taken casualties — no rings/aim lines on corpses, living-only counts. ([WorkItems/158](WorkItems/158-shooting-target-dead-models.md))
- [~] 035 — Transport(X) core. Verify: deploy-time embark, mid-game embark/disembark, destruction spillout. ([WorkItems/035](WorkItems/035-transport.md))
- [~] 096 — Transport visuals. Verify: cyan `Carrying X/Y` badge + hover cargo breakdown; spillout beats (wreck banner, Shaken banners, dangerous-terrain d6). ([WorkItems/096](WorkItems/096-transport-visuals.md))
- [~] 052 — Save/load a game in progress. Verify (with #095): save mid-game -> load -> lobby re-crew -> resume; state intact. ([WorkItems/052](WorkItems/052-save-load.md))
- [~] 095 — Special rules re-attached on save/load resume; army-level residual (granted supplement rules + spell lists) fixed 2026-07-23. Verify: in the same #052 session, rules still fire and a Caster still has spells after resume. ([WorkItems/095](WorkItems/095-rules-not-rehydrated-on-resume.md))
- [~] 156 — Army Forge catalog builder. Verify: remaining hand-verify rounds (all core facets landed). ([WorkItems/156](WorkItems/156-army-forge-builder.md))
- [~] 106 — Army builder authoring UX. Verify: read-only stat block, per-unit Duplicate, auto-unfold of new units/weapons/spells. ([WorkItems/106](WorkItems/106-army-builder-ux.md))
- [~] 053 — Sound cues on the beat stream. Verify: hear the placeholder tone per beat; real `.wav`s drop into `FdgRaylib/Assets/Sounds/` by filename. ([WorkItems/053](WorkItems/053-sound.md))
- [~] 294 — Movement footsteps replace the single `move` beep: a quiet footfall repeats across the glide, denser (sub-linearly) for bigger units and pitched/paced down by Tough(X), carried on a new `UnitMovedBeat.Toughness`. Verify: the six listening checks in the detail file. ([WorkItems/294](WorkItems/294-movement-footstep-cue.md))
- [~] 299 — Batched wounds (dangerous terrain, transport spillout, self-destruct) now land one at a time with their death/flinch beat, so no casualty vanishes or pops back to die; terrain deaths resolve after the move at the destination, and one that wipes a unit out takes the destruction seam (cargo spills, marks clear). Verify: the four GUI checks in the detail file. ([WorkItems/299](WorkItems/299-casualty-beats-for-batched-wounds.md))
