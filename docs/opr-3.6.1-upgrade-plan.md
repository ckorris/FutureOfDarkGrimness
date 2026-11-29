# OPR v3.6.1 hotfix upgrade plan (Grimdark Future + Age of Fantasy)

**Status:** IN PROGRESS. Planned 2026-11-28; Chris ruled on D1-D8 the same day (section 5). Umbrella item: **#476**.
**Branch:** `feature/opr-3.6.1` in BOTH repos. Nothing lands on `master` until #484 is green.
**Predecessor:** `docs/opr-3.6-upgrade-plan.md` (3.5 -> 3.6.0, items #415-#447). Its section 1 ground rules
apply here unchanged except where section 6 below says otherwise.
**Item numbers** #476-#484 are reserved on `master` (filed 2026-11-28 from `origin/master` after the D1 push).

OPR published v3.6.1 on 2026-11-26 ("v3.6.1 Hotfix is Now Available",
https://www.onepagerules.com/news/v3-6-1-hotfix-is-now-available). Army Forge serves 3.6.1 for all 90 index
entries. The core rules barely moved; the real change is the faction army-wide rules, which dropped the
3.6.0 "over 9"/6" away" condition.

---

## 1. What changed (facts, from the 2026-11-28 intake)

Sources, all local and off-repo (copyrighted, never commit):
`~/Projects/GDF Armies/Rules 3.6.1/` (four PDFs + text, common-rules JSON, `census-3.6.0-vs-3.6.1-books.md`,
`deep-diff-3.6.0-vs-3.6.1-books.md` + `deep-diff-books.py`), and the snapshots
`~/Projects/GDF Armies/opr-json-snapshots-3.6.1/` and `~/Projects/GDF Armies/Age of Fantasy/opr-json-snapshots-3.6.1/`.
Baseline = the 2026-10-30 re-fetch the shipped books were baked from.

### 1.1 Core rules

| # | Rule | 3.6.0 | 3.6.1 | Item |
|---|------|-------|-------|------|
| H1 | Immobile (GDF + AoF, the only common-rules API change) | "May only use Hold actions." | "May not move or be moved, and may only use Hold actions." | #477 |
| H2 | Sergeant (AoF core PDF, not in patch notes) | "gets AP(+1) when attacking" | "gets AP(+1) on its weapons when attacking" | #477 (text only) |
| H3 | Beginner's Guide: markers paragraph, melee-loser rewording, typos | - | "All measurements are made from/to the centre of markers" | none: the engine already measures objective centre to base edge (`ReconcileObjectivesStage.cs:158`) and already compares wounds taken (#419) |

No change found in terrain, force organisation, or casting. Advanced Rules, Tournament Packs, Firefight and
Skirmish changes are out of scope, as in 3.6.0.

### 1.2 Faction rules (77 changed definitions, 345 book x rule instances, 81 books)

| # | Family | Rules | 3.6.0 condition | 3.6.1 condition | Item |
|---|--------|-------|-----------------|-----------------|------|
| R1 | Offensive | Brutal, Devout, Ferocious, Lucky; Destroyer, Infected, Violent, Warbound; Havocbound, Piercing Warrior; Versatile Warrior, Vinci Tech, Watchborn | "shoots/charges enemies over 9"/6" away" | "shoots/charges the closest valid target" | #478 |
| R2 | Defensive | Changebound, Empyrean Spirit, Machine-Fog, Screened; Guarded, Sturdy; Angelic Blessing, Knightborn, Warding; Versatile Defense | "shot/charged from over 9"/6" away" | "as long as they haven't activated and moved during their activation this round" | #479 |
| R3 | Morale | Hive Bond, Hold the Line, Valiant | same as R2 | same as R2 | #479 |
| R4 | Range debuff | Darkborn, Shadowborn, Shrouded, Wild Veil, Melee Shrouding, Ranged Shrouding | unconditional | gains the R2 "haven't moved" condition | #479 |
| R5 | Enhanced variants of R1-R3 | 25 definitions | "always (instead of only ... over 9"/6" away)" | "always (instead of only ... closest valid target / haven't moved)" | #478, #479 |
| R6 | Enhanced Darkborn / Shadowborn / Shrouded / Wild Veil | effect changed | -8"/-4" (a second stacked delta) | always -4"/-2" (a complement of the new moved gate) | #479 |
| R7 | Targeting Visor (GDF DAO Union), Buccaneer (AoF Sky-City Dwarves) + Enhanced | effect changed | +1 to hit when shooting over 9" | extra hit on unmodified 6 when shooting the closest valid target; alias target Precision Marksman -> new Brutal Gunner | #478 |
| R8 | Fragment, Obliterate, Reap | threshold | re-roll successful Defense 5-6; Fragment gates on Defense 5+ to 6+ | re-roll 4-6; Fragment gates on Defense 4+ to 6+ | #477 |
| R9 | Renames (text unchanged) | Anti-Cover, Anti-Regen, Anti-Cover Aura, Anti-Cover when Shooting, Anti-Cover when Shooting Aura | - | Ignores Cover, Ignores Regeneration, Ignores Cover Aura, Ignores Cover when Shooting, Ignores Cover when Shooting Aura | #477 |
| R10 | Wording only | Versatile Expert, Unpredictable / Fighter / Shooter ("AP(+1) on their weapons"), Mind Control ("Each unit may only...") | - | description parity | #477 |

Upstream slip to tolerate: Changebound, Empyrean Spirit, Machine-Fog and Screened say "during their
activation round" where the siblings say "during their activation this round". Same meaning.

### 1.3 Books

- Roster unchanged: 48 GDF + 40 AoF real books, no renames, no uid changes. All 88 changed.
- Points: 448 unit base costs (78 books, mostly -5/-10) and 1,946 option prices.
- Units: 4 new AoF heroes (Human Empire: Zashya, Ivranik; Vampiric Undead: Vlasmyir, Duke Razvran). No
  removals, renames, or Quality/Defense changes. Six artillery units gain Slow. Three base sizes changed.
- Weapons: 42 units in 21 books have different default weapons (mostly default/option swaps: Long Rifle ->
  Carbine, Sniper Rifle -> Sniper Carbine variants, Prime tank Gatling -> Light Laser, etc.); new weapon names
  need effect-set keywords. 4 options added, 4 removed, 1 section added, 2 removed.
- Spells: 3 text changes, no threshold changes. Deep Hypnosis and Seductive Invocation are wording only.
  **Combat Possession (AoF Shadow Stalkers) is no longer truncated**, so the corpus goes 527 -> 528 spells and
  the #439 known-defect entry plus the Forge notice about it must go.
- Upstream data glitch: 22 books embed a wrong `Blast` record ("all models within 4" are also hit"). Not a
  rules change (weapons and the common rules still use the real Blast). **No exposure:** `OprBookImporter`
  never reads a book's `specialRules` array; rule text comes from the catalog and supplements.

---

## 2. What does not need to change (verified in code)

- **Share-link import** already accepts any 3.6.x (`OprListImporter.SupportedVersionPrefix = "3.6"`).
- **Importer shape**: no schema change that matters (`creator` -> `designedByOpr` is not read).
- **Save / army notices** compare major.minor only (`OprRulesVersion.MajorMinorOf`), so 3.6.0 saves and
  armies load and raise no notice. Whether that silence is right for armies is D6.
- **Replays** carry no rules stamp; a different release build already warns via the build stamp. (Corrected by #483 /
  #484: replay snapshots are save texts and DO carry `RulesVersion`, so `--verify` failed on a pre-bump replay; #484
  made the verifier rebuild under the recorded stamp.)
- **Objectives**: already centre-to-base-edge.

---

## 3. Work items

Model: O = Opus (engine rule work), S = Sonnet (mechanical, data, docs). One implementation agent at a time
in the shared tree; see section 6 for how they are run and checked.

| # | Title | Depends on | Model | Status |
|---|-------|------------|-------|-----------|
| 476 | Umbrella: this plan, branch, number reservation, master merges, release | - | - | open |
| 477 | Small batch: Immobile "may not be moved"; Fragment / Obliterate / Reap 4-6; the five Ignores Cover / Regeneration renames; description parity (R10, Sergeant) | - | O | landed 2026-11-28, awaiting GUI hand-verify (supplement changes reach play with #481) |
| 479 | "Haven't moved" family: R2, R3, R4, their Enhanced complements, Enhanced Darkborn rework (R6) | - | O | landed 2026-11-28, awaiting GUI hand-verify (supplement changes reach play with #481; catalog Shrouding and the free-move stamping are live) |
| 478 | "Closest valid target" family: R1, R7, their Enhanced complements; new Brutal Gunner pair, Precision Marksman pair deleted | 479 (same files) | O | landed 2026-11-28, awaiting GUI hand-verify (supplement changes reach play with #481; the engine mechanism is live; AI / Calculator inputs owed to #480) |
| 480 | Tactician / Strategist / Combat Calculator / GUI forecast parity for both new conditions; bench | 478, 479 | O | landed 2026-11-28, review corrections 2026-11-29 (readers per attack kind, strike-backs at a moved charger, approach forecast, per-model charge reach; re-benched on the 3.6.1 data); awaiting GUI hand-verify |
| 481 | Re-bake all 88 books from the 3.6.1 snapshots; spells; effect-set keywords for new weapons; re-pin shipped-data tests | 477-479 | S | landed 2026-11-29, awaiting GUI hand-verify (88 books, 528 spells, Dead 0; live section-shapes pass not run) |
| 482 | Derived data: Random Army catalog, FdgLab pool, scenarios; `--reforge` version match | 481 | S | landed 2026-11-29 (40 lists recompiled from their own picks by id, 5 units repaired, 0 nearest fits; 5 lists out of bracket listed for Chris, not re-fitted; 28/28 scenarios + 6 saves; D6 notice built, switches on with #483; owner review: D2, D3, D5, D6, D7 + design fork) |
| 483 | Version + docs: `CurrentStamp`, `RULES_VERSION` x2, app version, release notes, CLAUDE.md / EngineNotes / ResolverGuide citations | 481 | S | done 2026-11-29 (stamp 3.6.1, RULES_VERSION x2 + agreement test, app 0.4.2, release notes, D6 notice live; finding: `--replay --verify` fails on pre-bump replays, stamp only - fixed in #484) |
| 484 | Final verification and the GUI hand-verify list | all | O | verified 2026-11-29 (suites, build, Dead 0, 88 books 3.6.1, 300+ headless games and their replays `--verify` PASS; replay `--verify` on pre-bump replays fixed; release notes corrected); awaiting the owner's GUI hand-verify, share-link import and decisions - `WorkItems/484-opr-3-6-1-verification.md` |

### #477 small batch

- **Immobile.** Catalog entry `CoreRuleCatalog.cs:2238` gates action choice only. No forced-move path checks
  it today: defender pile-in (`PileInStage`), consolidation (`ConsolidateStage`), every triggered move through
  `GameOperationServices.MoveUnit` (Mind Control, Deep Hypnosis, Seductive Invocation, Harassing / Hit & Run /
  Guerrilla), activation-start and end-of-activation repositions (`RepositionPlacement`). Scope: D5.
- **Fragment / Obliterate / Reap.** Data change in `GdfRuleSupplement.json` (`minDefense` 5 -> 4, reroll
  `minValue` 5 -> 4). Existing tests `Fragment_VersusDefense4_*` and `Fragment_OnlyRerollsSuccessfulFives`
  invert.
- **Renames.** Five definitions in `GdfRuleSupplement.json`. Zero non-test code literals. Old names are
  deleted, not aliased (3.6.0 armies embed their own copies).
- **Tests:** `ImmobileRuleIntegrationTests` (new or extended: Mind Control target, charged Immobile defender
  does not pile in, no consolidation), `WeaponRules36SaveRuleIntegrationTests`, `WeaponRules36ShippedDataTests`,
  `CoreRuleDescriptions36Tests` (Immobile text).

### #479 "haven't moved" family

- **Mechanism (D4):** replace `attackedFromOver{9,6}` with `not(tokenPresent MovedThisRound)`,
  the exact shape Artillery (#425) and Entrenched already use. Because it is a `TokenPresent` read, the
  Tactician's assumed-token overlay (#459), `TokenReadership` and the Combat Calculator's "Defender moved this
  round" tick pick the 20-odd rules up with no new code.
- **New stamps (D4 amendment):** `MovedThisRound` is also written by the unit's own free moves
  (`ActivationStartStage` -> `RepositionPlacement`, `ReconcileEndOfActivationStage`, and own triggered moves in
  `GameOperationServices.MoveUnit`), never by an enemy-forced move.
- **Enhanced complements** become `and(unitHasRule X, tokenPresent MovedThisRound, ...)`. Enhanced Knightborn
  / Warding / Angelic Blessing keep their `attackedFromOver{0,0}` "shot or charged at all" arm.
- **Range debuffs** (supplement Darkborn / Shadowborn / Shrouded / Wild Veil, catalog Ranged / Melee
  Shrouding) gain the gate; the four Enhanced copies change from a second stacked delta to the moved-arm
  complement, so -8"/-4" can no longer occur.
- **Tests:** `RangeConditional36RuleIntegrationTests` re-cut per shape (hit -1, Defense +1, wound ignore,
  morale +1, range debuff) for moved / not moved / moved-by-a-spell (must NOT lose the rule) / Enhanced
  always-on; `Enhanced36ShippedDataTests`; `RangeConditional36ShippedDataTests` with the 3.6.1 text;
  `MovedTokenVisibilityTests` (the token now becomes visible on far more units - expected).

### #478 "closest valid target" family

- **Why it is the hard one:** no rule context carries table state or other units, so "closest" cannot be
  computed at the hit / save hook. The only existing closest logic is Instinctive's target gating
  (`ChooseRangedAttackStage.ApplyClosestTargetGating`, :406).
- **Mechanism (D3):** decide the fact where the target is declared and carry it to the hooks
  the way #432 carries distances: a new capability beside `IHasShootChargeDistance` on the same four
  contexts, fed from combat metadata, read by one new condition kind `attackingClosestValidTarget`.
- **Tests:** new `ClosestTarget361RuleIntegrationTests` mirroring the #432 suite: closest / not closest /
  tie / a nearer enemy that is out of range or out of line of sight does not count / charge measured before
  the move / Aircraft and embarked units / Enhanced "always" complement / Targeting Visor now deals extra
  hits; `RuleFireLint` seeds; `Enhanced36ShippedDataTests.TheFamily_IsExactlyThe36Inventory` (112 names:
  minus Enhanced Precision Marksman, plus Enhanced Brutal Gunner, so the count holds but the names move).
- The old kinds `attackingFromOver` / `attackedFromOver` stay in the engine: 3.6.0 `.fdgarmy` files embed
  them (same policy as #440).

### #480 AI, calculator, GUI

- CombatMath, the Calculator and the GUI forecast all run real `Condition` objects, so #479 is free. #478
  needs: an `IsClosestTarget` input on `AttackContext`, added to the Tactician `ShotKey` memo
  (`TacticianPlanner.cs:102`) or the memo returns wrong cached volleys; the planner computing it from
  positions for each candidate; a "closest target" tick in the Combat Calculator offered only when an
  attacker rule reads it (the `OffersDefenderMoved` pattern); the shooting forecast and target picker showing
  which target is the closest.
- AI behaviour shifts both ways: attackers now prefer the nearest target, and holding still is worth a
  defensive bonus. Bench before and after with `--search-budget iters:N` (never a clock budget at dop > 1,
  per #474).

### #481 re-bake

- `scripts/bake-books.sh`: default snapshot folders -> the 3.6.1 ones. Books stamp `OPR v3.6.1` on their own
  (the stamp comes from the snapshot's `versionString`).
- Acceptance: `--rule-coverage FdgRaylib/Assets/Books` Dead 0; `--validate-rules` on both supplements;
  `--book-to-army` over all 88; 528 spells; byte-reproducible with `OFFLINE=1`.
- Re-pins (each new number checked against the snapshots with a census script, never copied from the failure;
  books and re-pins in one commit, per #438 D10): `ArmyForge36Tests` (stamp :71, Replace census :579, Combat
  Possession text :626), `BookSpellCorpusPinTests` (527 -> 528, `KnownSourceDefects` emptied),
  `ArmyForgeScreenTests` points, the nine count-pinned `*ShippedDataTests`, `ForgeCrossSectionReplace`,
  `PerModelTough` / `PerModelImpact` / `PerModelSection`.
- App: delete the "Combat Possession: text missing in OPR's 3.6.0 data" line (`ArmyForgeScreen.cs:883`).
- New-weapon effect-set keywords (`WeaponEffectAssigner`) for the renamed and new weapons; base sizes via
  `--retrofit-bases`.

### #482 derived data

- `ArmyReforge.cs:116` requires an exact version match to recompile a list from its own selections. Against
  3.6.1 books every curated list (32 in `armies/`, 8 in `FdgLab/armies/`) would fall to nearest-fit and lose
  its hand curation. Scope per D7.
- Then `--reforge armies FdgLab/armies`, `--retrofit-editable ... --dry-run`, `--headless --army` per list,
  all 28 scenarios `--all-ai`, and the six `.fdgsave` siblings rebuilt with `--make-scenario`.
- Points moved under every list, so some will sit outside their bracket; those are listed for Chris rather
  than silently re-fitted.

### #483 version and docs

- `OprRulesVersion.CurrentStamp` -> `OPR v3.6.1`; `RULES_VERSION` -> `OPR_3_6_1` in `scripts/build-dist.sh`
  and `.github/workflows/release.yml`; `LegacySaveNoticeTests` :41 / :53.
- New test: `RULES_VERSION` in both files equals `CurrentStamp` (nothing enforces the three-way agreement
  today).
- `Directory.Build.props` per D8; `docs/release-notes-v<next>.md`; CLAUDE.md examples; "Core Rules v3.6.0"
  citations in `docs/EngineNotes.md` and `docs/ResolverGuide.md` only where the cited text changed.
- **README.md is not touched.** It mentions only "3.6", which stays true.

### #484 verification

Exit criteria: engine and app suites green; clean `dotnet build`; headless smoke; Dead 0; all 88 books stamp
3.6.1; a fresh 3.6.1 Army Forge share link imports; one recorded game passes `--replay ... --verify`; bench
recorded; all items closed; then the GUI hand-verify list for Chris (closest-target bonus on and off, a
defender losing its bonus after moving, Immobile versus Mind Control, the Calculator ticks, the four new
heroes in the Forge, Combat Possession castable).

---

## 4. Order

```
476 (branch + numbers)  ->  477  ->  479  ->  478  ->  480  ->  481  ->  482  ->  483  ->  484
```

477, 479 and 478 all edit the two supplement JSON files and the same test-shape files, so they run in
sequence, not in parallel. 479 goes before 478 because it is the cheap one and removes half of the
`attackedFromOver` uses first. From 477 onward the acceptance metric is a scratch import of all 90 snapshots
into a folder outside the repo plus `--rule-coverage` on it (the #431 recipe), so rule work is proven
against 3.6.1 data before the shipped books are re-baked in 481.

---

## 5. Decisions (ruled by Chris 2026-11-28)

Chris accepted the recommendation for D1-D3 and D5-D8, and amended D4. The per-item D decisions agents make
while building are a separate set, reviewed by exception as in 3.6.0.

- **D1 Push local master first - DONE.** Engine `43a21d2c` and superproject `b0ea325` pushed 2026-11-28;
  #476-#484 filed from `origin/master` afterwards.
- **D2 Branch - `feature/opr-3.6.1` in both repos**, merged to master only when #484 is green.
- **D3 "Closest valid target" (#478) - as recommended.**
  - Shooting: the target is the closest enemy unit among those this weapon can legally fire at (in range and
    line of sight), measured unit to unit with the same 3D base-edge measure the hit stages use. Ties count
    as closest.
  - Charging: closest among the enemies the unit could legally charge, measured **before** the charge move
    from the activation-start snapshot.
  - Evaluated per unit, not per model.
- **D4 "Haven't activated and moved" (#479) - recommendation AMENDED.** Read the existing `MovedThisRound`
  token (stamped by the unit's own Advance / Rush / Charge move and by Teleport). Chris: "I'd make free extra
  moves also count as moving." So the unit's own free moves now stamp it too: activation-start moves and
  repositions (Bounding, Dash, Nimble, Wolfborn, Rapid Blink, Wave-Step), end-of-activation repositions, and
  the unit's own triggered moves (Harassing, Hit & Run, Guerrilla). Moves an ENEMY forces (Mind Control, Deep
  Hypnosis, Seductive Invocation), defender pile-in, consolidation, disembarking and arrival placement still
  do not. Consequence to record in #479: Artillery and Entrenched read the same token, so a free move now
  costs them their unmoved bonus as well.
- **D5 Immobile "may not be moved" (#477) - as recommended.** An Immobile unit ignores forced moves, does not
  pile in when charged and does not consolidate. Placement (deployment, Ambush arrival, spawning,
  disembarking, transport spillout) is unchanged.
- **D6 3.6.0 armies in a 3.6.1 game - amber notice.** The existing army notice extends to a patch-level
  mismatch ("built on OPR 3.6.0; re-forge to update"), non-blocking. Built in #482.
- **D7 `--reforge` (#482) - as recommended.** Recompile from a list's own selections when major.minor
  matches and every selection still resolves; nearest-fit per list only when one does not; every list that
  leaves its points bracket is reported to Chris, not auto-fitted.
- **D8 App version - 0.4.2**, title "... v0.4.2 (OPR 3.6.1)".

---

## 6. How the agents are run

- The orchestrating session files items, briefs one implementation agent at a time, and never lets two
  agents edit the tree at once. Read-only agents (review, census, coverage) may run alongside.
- Every brief names: the item file, the exact OPR before/after text from section 1, the code anchors, the
  branch check (`git branch --show-current` in both repos), and the rule that agents commit but never push,
  never `git add -A` (Chris has uncommitted work in `WindowMode.cs` and `WorkItems/310-*`, plus untracked
  saves and armies), and never touch README.md.
- After each hand-back the orchestrator itself re-runs: engine suite, app suite, `dotnet build`,
  `--validate-rules` with both supplement paths, `--rule-coverage` (shipped and scratch), headless smoke.
  Long unattended builds use `-p:UseSharedCompilation=false` (the 2026-10-31 VBCSCompiler hang).
- Each engine item (#477-#480) then gets an independent review agent that is handed the diff and the OPR
  texts, not the implementer's summary, and is asked to find where behaviour and text disagree.
- Pushes are engine first, then superproject, by the orchestrator only. Agent decisions are recorded as a D
  set in each item file for Chris to review by exception, as in 3.6.0.
