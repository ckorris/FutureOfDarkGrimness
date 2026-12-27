# 484 - OPR 3.6.1 final verification, the GUI hand-verify list, the owner's decisions

**Status**: verified 2026-11-29 - awaiting the owner's GUI hand-verify (checklist below), the fresh share-link import, and
the decisions list. Items #476-#485 stay open until then; nothing is archived.
**Related**: #476 (umbrella), #477-#483, #485, plan `docs/opr-3.6.1-upgrade-plan.md` ("#484 verification"),
`docs/release-notes-v0.4.2.md`.
**Branch**: `feature/opr-3.6.1`, both repos. Started from superproject `d90a638`, engine `529f48e8`.

## Goal

Prove the 3.6.1 branch is mergeable: build, both suites, the rule tools, every shipped book and list, every scenario and a
broad AI-vs-AI sweep on the real 3.6.1 data with every replay verified; confirm each 3.6.1 rule family actually fires from
shipped data; fix the one known defect (replay `--verify` on a pre-bump replay); fact-check the release notes; and hand the
owner one hand-verify checklist, one decisions list and a merge checklist.

## Notes (newest first)

- 2026-11-29: **Done, everything below.** Engine `95eb5109` (verifier fix + tests), superproject commit `484:` (pointer,
  app test, release notes, plan, index, this file, the #483 note). Scratch for every run below:
  `/tmp/claude-1000/-home-chris-Projects-fdg-raylib/087cc56b-b7b6-4160-9d11-14a8d4104556/scratchpad/484/` (may be cleared
  by a reboot; nothing in it is needed to merge). No replay, save or scratch file was written into the repo; the owner's
  19 files (modified `WindowMode.cs`, `WorkItems/310-*`, every untracked file) checksum identical before and after.

## Part A - `--replay --verify` on a replay recorded before the stamp bump (orchestrator's decision; FLAG for the owner)

- **Reproduced** on three real 0.4.1-dev replays from earlier scratch runs whose snapshots say `OPR v3.6.0` (one recorded by
  the `fb2d16d` / engine `eaf1cfc6` build itself, the #482 smoke): before the fix every snapshot after the first failed
  "differs from snapshot N-1 plus the deltas after it (the entries agree; the save text does not)" (#483's record).
- **Failing tests first** (`ReplayVerifierTests`): `ARecordingFromAnOlderRulesStamp_Verifies_WithANote` (failed: 1
  failure) and `AStampThatChangesBetweenSnapshots_WithoutAResume_StillFails` (failed: the old code rebuilt with the
  current stamp, so it missed a mid-session stamp change). Controls: `ARecordingFromAnOlderRulesStamp_StillCatchesACorrupted
  Update` and `TheRecordedStamp_IsReadFromTheSaveText_AndWrittenBackAsIs`.
- **Fix (preferred option)**: the rebuilt snapshot keeps the stamp the recording carries. `GameSaveSerializer.SaveWithStamp`
  (internal; `Save` is now a one-line call of it with `CurrentStamp`, so nothing else changes) and `RulesVersionIn(json)`
  (reads the top-level stamp without materialising the entries). `ReplayVerifier` rebuilds snapshot N under the stamp of
  snapshot N-1 and adds ONE note when a recorded stamp is older than this build's: `Recorded on OPR v3.6.0; verified under
  OPR v3.6.1 (the snapshots are rebuilt with the recorded stamp).` No other comparison is weakened: the text comparison is
  still byte-exact, and a stamp that changes between two snapshots of one session (no resume between) still fails.
- **Real replays now**: all three PASS (4 snapshots each, 0 failures, 1 note). On them `--dump` (1158 lines), `--events`
  (2155), `--stats` (57) exit 0 with no exception; `--at 30 --make-save` cuts a save (stamped `OPR v3.6.1`) that resumes
  with `--scenario --all-ai` to `Game result:`, and the resumed replay (3.6.0 snapshots, then a Resumed marker, then 3.6.1
  ones) verifies PASS.
- **GUI replay viewer load path** (tests only, no window): new app test
  `ReplayViewerTests.Session_OpensAReplayRecordedUnderAnOlderRulesStamp` - the example game restamped `OPR v3.6.0` (what the
  0.4.1 build wrote) lists in `ReplayCatalog` with no error, opens through `ReplaySession.Load`, seeks, autoplays Instant
  to "Game over", `Error` stays null, and verifies with the note. A one-off (deleted) app test ran the same path on the
  three real 0.4.1 replays: browser rows clean, seek to the middle, Instant to the end, no error (148 / 108 / 123 steps).
- Release notes "Replays" bullet updated; dated note in `WorkItems/483-*.md`.

## Part B - results (exact numbers)

| # | Check | Result |
|---|---|---|
| 1 | `dotnet build-server shutdown; dotnet build --no-incremental -p:UseSharedCompilation=false` | 0 errors, 210 warnings (master 209). **One new warning** since master: `TacticianPlanner.cs(2005,80) CS8600` (`out MeleeEstimate cached` in `MeleeApproachEstimate`, #480; the same shape as the two pre-existing CS8600 at :1894 / :1989). Not fixed - it is under `Ai/` (bench rule) and harmless. |
| 2 | Engine suite, 4 full runs | 4974 / 1 skipped (start, run 1); 4978 / 1 (run 2, Part A tests); **4979 passed / 1 skipped** twice on the final tree (+4 verifier, +1 wire test). No failure, no flake (the known `NetworkedGame_TheClientsRecording_MatchesTheHosts` timeout did not recur). |
| 2 | App suite, 4 full runs | 4288 (start), 4289 (run 2), **4289 passed** twice on the final tree (+1 viewer test). |
| 3 | `--validate-rules` both supplements | `OK: 401 definitions, no problems.` (master the same) |
| 3 | `--rule-coverage FdgRaylib/Assets/Books` | Total references **30900**, **Dead 0** (master, built from a scratch export: 30864 / Dead 0). The report prints only Total and Dead with a per-failure-class breakdown of the dead; that breakdown is empty on both, so there are no Unimplemented / partial categories to compare. |
| 4 | Books | 88 `.fdgbook`, all `OPR v3.6.1` (48 grimdark-future, 40 age-of-fantasy). No `Anti-Cover`, `Anti-Regen`, `Precision Marksman`, `attackingFromOver`, `attackedFromOver` in any book or either supplement. No character above U+007F in any book or supplement (raw or `\u` escaped). Added lines in `.cs` on the branch (both repos): non-ASCII only in 3 comments (exempt); no `\u` escapes in string literals. |
| 5 | Headless smoke | `printf "2\n2\n" \| --headless` exit 0, `Game result: outcome=Tie ... rounds=4`, `Replay saved to:`, `--verify` PASS (4 snapshots, 381 deltas, 0 failures). |
| 5 | Every tracked list (`armies/` 32 + `FdgLab/armies/` 8) | 40/40 `--headless --army` exit 0 with `Game result:`; again 40/40 with `--trace-rules --ai-profile tactician`. |
| 5 | Scenarios | 28/28 tracked `Scenarios/*.json` and 6/6 tracked `.fdgsave` with `--all-ai`: exit 0, `Game result:`, no scenario error. |
| 5 | AI-vs-AI sweep | 46 scratch armies, one per book (26 GDF + 20 AoF, each the book's family carriers first, 9 with an upgrade's rule or weapon promoted into the base kit to field option-only rules), 92 scenario games `--all-ai --trace-rules` (46 Tactician, 46 solo-rules, Realistic seeded dice) + 46 full-flow games (CLI EOF side vs the Tactician, deployment included, traced) + 40 curated list-vs-list games `--all-ai --trace-rules` (Tactician / solo-rules alternating) + 2 Strategist games (one game per process, default budget, 2m35s each). **All exit 0 with `Game result:`.** |
| 5 | Logs (all 293 sweep games) | 0 lines matching exception, Unimplemented, unknown rule, NaN, warning, "Scenario error", "dropped", "Error". |
| 5 | `--verify` | **333 of 333 replays PASS, 0 failures** (213 sweep 1, 80 sweep 2, 38 constructed / round-trip, 2 Strategist), plus the 3 real 0.4.1 replays (Part A). |
| 6 | Mid-game save round-trip on 3.6.1 | 3 replays (Tactician AI game, list-vs-list game, CLI full-flow game) cut `--at 40 --make-save`, resumed `--scenario --all-ai`: 3/3 to `Game result:`, their replays PASS. |
| 6 | Networked tests | `ClientReplayRecordingTests` (host + client over loopback and real sockets, `NetworkedGame_TheClientsRecording_MatchesTheHosts`) green 4x - but their armies carry no 3.6.1 reader, so the new request fields are not populated there. The new fields were covered only by JSON round trips under the STORE settings; the wire uses `WireJsonSettings` (allowlist binder). **Added** `ClosestTarget361CorrectionTests.TheNewRequestFields_CrossTheWireSettings` (the defender request's `ClosestValidTargets` / readers and the move request's `ClosestChargeTargets` / readers under the wire settings) - passes, a pin, not a bug. A real two-process networked game with reader armies is in the hand-verify list. |
| 7 | Version axes | `Directory.Build.props` `<Version>0.4.2`; `RULES_VERSION` `OPR_3_6_1` in `scripts/build-dist.sh` (:40) and `.github/workflows/release.yml` (:23); `OprRulesVersion.CurrentStamp = "OPR v3.6.1"`; `RulesVersionAgreementTests` 3/3. No build-dist run, no tag. |
| 8 | Bench | Not re-run: nothing under `FutureOfDarkGrimness/Ai/` changed in #484 (the #480 2026-11-29 bench is the last AI change's). |
| 9 | Release notes | Every claim checked; four corrections (below). |
| 10 | Records | 476 in-progress, 477 `(open)` Outcome, 478-480 "awaiting GUI hand-verify", 481-483 "done, awaiting owner review", 485 done with Outcome: every item has an Outcome or an explicit open status. `WorkItemsList.md` 476-485 one line each. Plan: section 2's "Replays carry no rules stamp" corrected in place; #483 row marked fixed; #484 row filled. |
| 11 | Hygiene | `git diff master...HEAD`: superproject 191 files (88 books + 2 supplements, 32 + 8 lists, 6 scenario saves, tests, app code, docs, item files, scripts), engine 112 (all `.cs`). No snapshot JSON, PDF, census / deep-diff file, replay, scratch file or owner file committed. Attribution grep over `master..HEAD` bodies: empty in both repos (17 commits each before #484). |
| 11 | Merge into `origin/master` | `git fetch origin`: `origin/master` = local master in both (superproject `8c32c04`, engine `43a21d2c`) and is an ANCESTOR of the branch head in both, so the merge is a fast-forward; `git merge-tree --write-tree origin/master HEAD` exits 0 in both (no conflicts). |

### Rule families seen firing (traced sweep games unless marked; counts are trace evaluations)

| Family | Evidence |
|---|---|
| Closest valid target, offensive (R1) | Aim / charge log lines from shipped books: closest **and** withheld for Ferocious, Havocbound, Devout, Destroyer, Infected, Warbound, Lucky, Vinci Tech, Watchborn, Versatile Warrior (e.g. 43 "the closest valid target (read by Ferocious)" shots, 42 Ferocious charges at the closest, 18 "not the closest ... (read by Ferocious)", 47 "charges X, not the closest valid target - Y was nearer when the activation began"). Trace: Ferocious fired 66 / not met 235, Havocbound 133 / 126, Warbound 47 / 47, Devout 34 / 186, Destroyer 40 / 55, Infected 26 / 30, Lucky 6 / 38, Vinci Tech 44 / 3, Watchborn 20 / 5, Versatile Warrior 8 / 4. Not carried by any shipped unit (so never seen): Brutal, Violent, Piercing Warrior. |
| Enhanced complements | Fired and not met, the base not met on the same attack: Enhanced Ferocious 6 / 22 (e.g. "Ferocious ... condition And(AttackingClosestValidTarget, UnmodifiedRollEquals) not met" then "Enhanced Ferocious ... fired -> InsertExtraHits"), Enhanced Havocbound 13 / 12, Enhanced Destroyer 9 / 4, Enhanced Targeting Visor 3 / 16, Enhanced Changebound 5 / 2, Enhanced Sturdy 10 / 9 (base "And(Not(TokenPresent), MostModelsHaveThisRule) not met" then Enhanced fired), Enhanced Knightborn 2 / 2, Enhanced Hive Bond 1 / 2, Enhanced Hold the Line 8 / 6. |
| Brutal Gunner shape (R7) | Targeting Visor 28 / 146 (DAO Union), Buccaneer 7 / 46 (Sky-City Dwarves): "... the closest valid target (read by Targeting Visor)." then "Targeting Visor added 1 extra hit". Brutal Gunner itself is defined but carried by no 3.6.1 unit. |
| Haven't moved, defensive / morale (R2, R3) | Kept while unmoved and lost after a move: Sturdy 164 / 176, Changebound 68 / 108, Knightborn 75 / 293, Angelic Blessing 23 / 63, Machine-Fog 11 / 46, Empyrean Spirit 7 / 23, Versatile Defense 16 / 8, Hive Bond 38 / 40, Hold the Line 43 / 48. Not carried by a fielded unit: Guarded, Screened (upgrade-only), Warding, Valiant. |
| Lost after a FREE move (D4) | Dark Elf Artillery (AoF Dark Elves) held and shot, then "Harassing moved up to 3"", then an enemy Deep-Sea Artillery shooting it: the shooter's own Artillery (over 12") fired while the target's "Artillery ... Subject: condition And(MostModelsHaveThisRule, And(Not(TokenPresent), DistanceGreaterThan)) not met" (games ai-059 / ai-060). Wolf Artillery Gun / Deep-Sea Artillery took Wolfborn / Wave-Step moves 13 / 16 times. |
| Range debuffs (R4) | Never visible in a trace (`Shooting_OnRangeCheck` is a query, not a traced hook) - **constructed scenario**: a 24" Battle Rifle squad 22" from shipped Dark Battle Brothers (Darkborn): unmoved, "Shoot (No enemies in range or line of sight.)"; with `MovedThisRound` on the target, Shoot is offered. |
| Immobile (H1) | Not reached in the sweep (no AI targets a pod with a forced move; no pod was charged) - **constructed scenarios** with the shipped Battle Brothers Drop Pod: charged, 8/8 seeds log "Drop Pod is Immobile (may not move or be moved) - it does not pile in."; Deep Hypnosis cast through the CLI, seeds 5 and 8 "Drop Pod failed Deep Hypnosis's morale test." then "Drop Pod is Immobile (may not move or be moved) - it is not moved.". The capability query fired 3597 times in 18 sweep games. |
| Fragment / Obliterate / Reap 4-6 (R8) | Sweep: Fragment 14 / 31, Obliterate 44 / 0, Reap 4 / 9. Threshold proven by a **constructed scenario** (Probabilistic dice): Ripper Gun (Fragment) at a Defense 4+ squad, 3 hits, 1.5 saved before the re-roll, 2.25 wounds after it - 25% saved, the 3.6.1 4-6 re-roll (5-6 would leave 2.0); at Defense 3+ "TargetMostModelsDefenseInRange not met" (no re-roll). |
| Combat Possession | Great Screecher (shipped Shadow Stalkers) "cast Combat Possession: rolled 5, needed 4+", "grants Combat Possession Effect to Great Screecher and Scourges"; the Scourges' next move offered "Advance (<= 8.0")" (6" + 2"), then "grant is spent". |
| New heroes | Zashya, Ivranik, Vlasmyir, Duke Razvran fielded and activated in 6 games each. |

## Findings (ranked)

1. **Medium - FIXED (Part A).** `--replay --verify` failed on every replay recorded before the stamp bump. See Part A.
2. **Medium - FIXED (release notes, 4 corrections below).** Three factual errors a player would notice: "the bot" (DerpBot is
   unchanged), "keeping their loadouts" (ten units now carry new default weapons), the Ore-Scanner as a default weapon; plus
   the outdated `--verify` sentence.
3. **Low - test gap closed.** No test put the new request fields through the wire settings (the client's allowlist
   binder); added a pin (passes).
4. **Low - NOT fixed.** New compiler warning CS8600, `FutureOfDarkGrimness/Ai/Tactician/TacticianPlanner.cs:2005`
   (`out MeleeEstimate cached` -> `out MeleeEstimate? cached`), from #480. Under `Ai/`, so left for the next AI change to
   avoid a bench-rule touch; no behaviour.
5. **Low, pre-existing (also on master) - NOT fixed.** A spell's morale test that is passed logs twice: "Drop Pod passed Deep
   Hypnosis's morale test - no effect." (`CastSpellStage.cs:412`) and "Deep Hypnosis: Drop Pod passed the morale test - no
   effect." (the summary from `SpellText.cs:71`). Suggested fix: drop the per-target line at `CastSpellStage.cs:412` when
   the summary will name the target. Cosmetic.
6. **Info.** Range-modifier rules (`Shooting_OnRangeCheck`) never appear in `--trace-rules`, so a Darkborn / Shrouding
   question cannot be answered from a trace. Worth a trace line in `RangeRuleQueries` some day; not filed.
7. **Info.** Brutal, Violent, Piercing Warrior, Warding, Valiant, Shrouded, Ranged Shrouding, Brutal Gunner and Nimble are
   defined in the supplements but carried by no unit of the 3.6.1 books (Guarded, Screened, Melee Shrouding, Entrenched and
   Versatile Defense only through upgrades). Tests pin their shapes; play cannot show them.
8. **Info.** The plan's #484 exit criterion "all items closed" cannot be met by an agent: the items stay open for the GUI
   hand-verify. "A fresh 3.6.1 Army Forge share link imports" needs an external request - left to the owner.

## Release-notes corrections (`docs/release-notes-v0.4.2.md`)

1. Army Books: "Some default weapons changed (for example DAO Union Tactical Grunts now carry Carbines, and the Spectrum
   Scanner is now the Ore-Scanner)" -> the Ore-Scanner is a renamed Dwarf Guilds UPGRADE (Ignores Cover when Shooting
   Aura), not a default weapon: now "... carry Carbines), and some upgrades were renamed (for example the Dwarf Guilds
   Spectrum Scanner is now the Ore-Scanner)". (Tactical Grunts is a DAO Union unit: checked.)
2. Army Books: "recompiled ..., keeping their loadouts. A few of them now sit a little outside their usual points bracket"
   -> "keeping their upgrade picks. Units whose default weapon changed now carry the new default. ... three lists are now
   over their points limit (the 2k and 3k High Elf Fleets lists by 5 and 20 points, the 3k DAO Union list by 90), so they
   cannot launch at that limit until they are trimmed." (#482 D5: ten units took a new default; three catalog lists are
   over and `LaunchGate` blocks them; the two under-floor lists are FdgLab-only.) The owner had the lists trimmed
   (2026-11-29, decision 2): the bullet now says three were trimmed to stay inside their limit, naming them.
3. AI: "The bot understands the new rules" -> "The Tactician and Strategist bots ... DerpBot plays as before." (#480 D18:
   the solo-rules bot, DerpBot in the lobby, is never modified.)
4. Older files: the Replays bullet now says `--verify` passes on a pre-3.6.1 replay and notes the older stamp (Part A).

Checked and true as written: the release date; all four family name lists against the plan's R1-R4 and the supplements; the
closest-target definitions (weapon's legal targets, pre-move charge, ties); the UI bullets (#478 / #480); the free-move list
(every name is a supplement / catalog reposition or own triggered move; Nimble and Dash exist, Nimble on no shipped unit);
Artillery and Entrenched read the same token; the non-stamping moves (`MovedThisRound361StampTests`); Immobile; Fragment's
4+ to 6+ gate; the renames; Targeting Visor (DAO Union) and Buccaneer (Sky-City Dwarves); 448 / 1,946 (#481 census); the
four heroes and their books; the six Slow artillery units (diffed against master's books); 528 spells; the notice text
(`LegacyArmyNotice.cs:62`) and its three surfaces; the save notice; the archive names; `v0.4.1` exists for the changelog link.

## GUI hand-verify checklist (owner, one sitting)

Every shipped book now carries the 3.6.1 rules, so no scratch import is needed: build armies in the Army Forge from the
bundled books (the factions named), or use the catalog lists. Optional aids from this run (scratch, may be gone):
`.../scratchpad/484/sweep/armies/*.fdgarmy` (one 4-unit army per book) and `.../scratchpad/484/cons/s-*.json` (the
constructed scenarios: `--scenario <file>`).

**Army Forge**
- [ ] Import a FRESH 3.6.1 share link from Army Forge (any list): it imports with no error and the list's stamp / status says
  OPR v3.6.1, no amber line. (#484; the only external check)
- [ ] AoF Human Empire lists Zashya (45) and Ivranik (65); AoF Vampiric Undead lists Vlasmyir (55) and Duke Razvran (75);
  all four on round 25mm bases. (#481)
- [ ] AoF Shadow Stalkers lists six spells, Combat Possession among them, and no yellow "text missing" line. (#481)
- [ ] DAO Union Tactical Grunts: default Carbine, "Replace all Carbines" offers Long Rifle, 100 pts base. (#481)
- [ ] Dwarf Guilds: the upgrade reads "Ore-Scanner" (no "Spectrum Scanner"); Artillery Gun shows Slow (also Alien Hives
  Invasion Artillery Spore, AoF Dwarf / Halfling / Havoc Dwarf Artillery, Ossified Crawler Catapult). (#481)
- [ ] Hover Enhanced Watchborn / Enhanced Vinci Tech: the text names its own base and there is no "Base rule:" line. (#481)
- [ ] Rule hover / glossary: Immobile reads "May not move or be moved, and may only use Hold actions."; Unpredictable
  (Fighter / Shooter) "... AP(+1) on their weapons ..."; Ignores Cover / Ignores Regeneration (no Anti-Cover); the 3.6.1
  Versatile Expert, Mind Control and AoF Sergeant ("AP(+1) on its weapons when attacking") texts. (#477)
- [ ] Open `armies/GDF/3k - DAO Union.fdgarmy`: Stealth Suits show "Replace any Fusion Carbine: Shredder Rifle" x2 with Recon
  Locator and Thrusters; Tactical Grunts carry Carbines; total 3000 (trimmed: one Hover Tank on the Twin Homing AT-Missile
  Array, the Heavy Battle Suit on Dual Missile Salvos without Suit-Hull Plasma Rifles). (#482)
- [ ] Open `armies/GDF/1k - Alien Hives.fdgarmy`: Hive Lord shows the "2x Claws, Great Smashing Club" pick plus the Great
  Slashing Blade swap; 355 pts with the amber 35% warning. (#482)
- [ ] Open one of your untracked 3.6.0 lists (e.g. `armies/_DeleteMeHeroesTest.fdgarmy`): the amber status line reads "Army
  '...' was built on OPR v3.6.0; it keeps the army rules and points of that version". (#482 / #483)

**Lobby**
- [ ] Put the same 3.6.0 list in a slot: one amber line under the roster with that text, LAUNCH still enabled. (#482 / #483)
- [ ] Random Army, GDF 1000 / 2000 / 3000 / 4000 and AoF 1000, a few re-rolls each: the trimmed 2k High Elf Fleets -
  Caster-Heavy (2000) and 3k DAO Union / High Elf Fleets (3000) lists come up in band and LAUNCH accepts them. (#482)

**In game - shooting** (e.g. Orc Marauders, Ferocious, vs anything; DAO Union; Havoc Brothers)
- [ ] Orc Marauders shoot panel: the nearest OFFERED target of each weapon reads ", closest"; its Details reads "Closest valid
  target for this weapon (Ferocious)", the others "Not the closest valid target ..."; firing logs the matching line; a 6 at
  the closest scores Ferocious' extra hit, at a farther target it does not. (#478) **Closest-target bonus on and off.**
- [ ] Hovering a target on the table reads "... - closest valid target" for the marked row; a Deadly-locked or out-of-range
  row's Details no longer says "Not the closest valid target". (#480)
- [ ] A nearer enemy behind a wall (no line of sight): the farther visible one is marked closest. (#478)
- [ ] Havoc Brothers (Havocbound): the row forecast's save number is one worse on the closest row only. (#478)
- [ ] DAO Union (Targeting Visor): no "+1" hit chip at 12" any more; an unmodified 6 at the closest target shows the extra
  hit. (#478)
- [ ] A unit with no closest-target rule shows no "closest" text anywhere. (#478)
- [ ] **A defender losing its bonus after moving**: shoot a Changebound (Daemons of Change) or Sturdy (AoF Dwarves) unit that
  has not moved - -1 to hit / +1 Defense in the forecast, at any range; after its own Advance - nothing, and its "Moved" chip
  shows; after it was moved by Mind Control - the bonus stays. (#479 / #481)
- [ ] **After a FREE move**: Wolf Brothers Wolf Artillery Gun takes its Wolfborn activation-start move - an enemy shooting it
  from over 12" no longer gets Artillery's -1 (forecast); skip / decline the move - the -1 is back. Same for AoF Dark Elf
  Artillery after its Harassing move. (#479, D4)
- [ ] A Ranged Shrouding Aura unit (e.g. AoF Change Disciples with a Change Havoc Master): the shoot panel range reads "20
  (-4")" for a 24" gun while unmoved, 24 after it moved; Darkborn + Enhanced Darkborn never shortens a gun by 8". (#479)
- [ ] Mind Control / Seductive Invocation moving an enemy Artillery unit: its -1 stays (forced moves do not count). (#479)

**In game - charging and melee**
- [ ] Charge with an Orc Marauders unit into two enemy units at once: the defender picker shows ", closest" on the one nearer
  when the activation began; picking it scores Ferocious' extra hits, the other does not; the log line comes before the
  Impact hits. (#480)
- [ ] A one-defender charge shows "Charging the closest valid target (Ferocious)." (or the "Not the closest ..." line) on
  the confirm card. (#480)
- [ ] **Long note**: the one-defender card with "Not the closest valid target - a nearer enemy could have been charged
  (...)", several readers, a narrow window / large UI scale - the note wraps ABOVE the Charge! button, nothing overlaps.
  (#480)
- [ ] A charger whose only closest-target rule is shooting-only (DAO Union Targeting Visor, Sky-City Dwarves Buccaneer): no
  ", closest" on the picker, no closest line on the card, no "- closest" in the movement overlay, no "(read by ...)" charge
  line. (#478 / #480)
- [ ] Charge a Drop Pod: log "... is Immobile (may not move or be moved) - it does not pile in.", the pod does not move, the
  melee resolves. (#477)
- [ ] Charge a unit with Counter (or with an Unwieldy weapon) so both survive: the CHARGER, not the target, is asked to move
  back 1". (#485)

**In game - movement, spells, Immobile**
- [ ] **Immobile vs Mind Control**: cast Mind Control / Deep Hypnosis / Seductive Invocation at a Drop Pod - the Morale Test
  is shown; on a failure the log says "... is Immobile (may not move or be moved) - it is not moved." and no move overlay
  opens. (#477)
- [ ] Activate a Wolf Drop Pod: no move offered, no die rolled, Back at the action menu still un-picks it. (#477)
- [ ] A Drop Pod still deploys, arrives from Ambush, and its passengers disembark normally. (#477)
- [ ] Moving a Ferocious unit: the enemy a charge would hit as the closest valid target reads "N can charge - closest" in the
  movement overlay; a plain unit's reads "N can charge". (#480)
- [ ] DAO Union Hover Attack Bike with the Inhibitor System (Melee Shrouding): an enemy's charge reach ring against it is 2"
  shorter while the bike has not moved this round, full length after it moved; the "Moved" chip appears once it moves.
  (#479)
- [ ] **Combat Possession castable**: an AoF Shadow Stalkers caster casts it on two friendly units within 12"; each one's next
  move offers Advance +2" (and Rush / Charge +4"), then the grant is spent. (#481)
- [ ] A Fragment / Obliterate / Reap weapon: its save re-rolls take the 4s (log, or the Calculator's numbers). (#477)

**Combat Calculator**
- [ ] **Closest tick**: an attacker with Ferocious offers "Target is the closest valid target", TICKED by default; unticking
  drops the extra hits; in the melee pane it shows only while "Attacker is charging"; a plain attacker shows nothing; a
  Targeting Visor / Buccaneer attacker gets the tick in the shooting pane but not the melee pane. (#480)
- [ ] **Moved tick**: a Dwarves (Sturdy) defender offers "Defender moved this round"; ticking it loses the +1 Defense; a
  defender carrying Ranged Shrouding (Aura) offers it too, and ticking restores the full range. (#479 / #480)

**Replay viewer**
- [ ] Replays browser: open a replay recorded by 0.4.1 (any file in `Replays/` from before today): it lists, opens with the
  "recorded by build ..." line, plays and seeks to the end with no error. (#484; the load path is test-covered)
- [ ] Open a fresh 3.6.1 replay of a game with closest-target shots: plays to the end. (#484)

**Networked (needs a second client)**
- [ ] With reader armies on both sides: the client's shoot panel shows the ", closest" row marks, its defender picker the ",
  closest" mark, and its movement overlay "- closest". (#478 / #480; the wire form is test-pinned)

## Open owner decisions (agent recommendation in one line each)

Upgrade-level (from the items' flagged D sets, the forks and the deferred lists):

| # | Decision | Recommendation |
|---|---|---|
| 1 | #484 Part A: the verifier now rebuilds under the recorded stamp and notes an older one (decided by the orchestrator). | Keep - it recurs on every stamp bump otherwise, and nothing else was relaxed. |
| 2 | #482: the five out-of-bracket lists - 3k DAO Union 3090 (+90), 3k High Elf Fleets 3020 (+20), 2k High Elf Fleets - Caster-Heavy 2005 (+5) (catalog, could not launch at their limit); FdgLab Alien Hives 2k 1895 and HDF 2k 1895 (5 under the floor). | **Done 2026-11-29 (owner asked):** the three catalog lists trimmed by upgrade swaps only - DAO Union 3000 (one Hover Tank Coilgun -> Twin Homing AT-Missile Array, Heavy Battle Suit Tandem-Rifle -> Dual Missile Salvos and no Suit-Hull Plasma Rifles), 3k High Elf Fleets 3000 and 2k Caster-Heavy 2000 (Great Elemental gun -> Assault Burst Laser); see #482 Notes. FdgLab two left. |
| 3 | #482: two new force-org warnings - 1k Duchies of Vinci Automa Guard 355 (cap 350), 1k Alien Hives Hive Lord 355. | Fix together with item 2 (5 pts each); warnings never block. |
| 4 | #482 D5: the ten units now on new default weapons (DAO Tactical Grunts x2, Eternal Dynasty Warriors x2, Robot Legions Eternals x3, Robot Legions Snipers, Saurian Gecko Snipers). | Keep the 3.6.1 defaults (OPR's own change; the +5 swap back would push lists over). |
| 5 | #482 design fork: what the 3.6.0-army notice asks of a player. **DECIDED 2026-11-29 (Chris): no in-app re-forge.** Old lists keep playing on their own book, as an opponent might allow at the table; the notice now only states that ("...; it keeps the army rules and points of that version"). | Done - notice reworded, no button. |
| 6 | #480 D19: retrain the Strategist leaf with a "moved this round" input. | Not now; revisit only if hand-play shows the Strategist blind to holding still. |
| 7 | #480 design fork 1: a stronger closest-target marker on the canvas (a ring colour / glyph). | Only if the labels prove hard to notice in hand-verify. |
| 8 | #480 design fork 2: warn before moving that it forfeits a bonus ("Moving ends: Guarded ..."). | Yes, option (b), as its own small item. |
| 9 | #482 D9: scenario fixture armies still on 3.6.0 rule shapes - `Scenarios/armies/VinciGateDemo.fdgarmy` (3.6.0 Vinci Tech, over 9" / 6"), `Scenarios/armies/408-VersatileAndWeaponTeam.fdgarmy` (Anti-Cover, 3.6.0 Hold the Line). | Re-author `vinci-tech-gate` for closest-target (it demonstrates a retired rule); leave 408 (it tests the back-out, not the rule). |
| 10 | Pre-existing gaps: forced moves are a free path, not a straight line (#477); Impact hits never run the hit-complete fold, so Guarded / Sturdy / Versatile Defense (Guard) give nothing against Impact and a Brutal unit's Impact hits never count as charging the closest target (#478 / #479 D3, #432 D2). | File both as items after the release; neither is a 3.6.1 change. |
| 11 | #485 D3 / #478 consequence 3: a Countered / Unwieldy-swapped charger's swings are no longer "charging" (no Furious, Thrust, "when charging" rules, no closest-target base bonus). | Rule on it; recommendation: the charger keeps charging-ness on its own swings after a swap (the text says "when charging"), as its own item. |
| 12 | #478 consequence 1: a unit that Teleports / free-moves before charging is judged "closest" from where it started. | Keep (it is the ruling's "activation-start snapshot"). |
| 13 | #478 consequence 2: "valid" = what the chooser offers (Quick Shot mark, split-fire limit make a farther unit the closest). | Keep. |
| 14 | Release notes: re-forging promise kept minimal (#483 D2); the over-limit sentence (correction 2) changes if item 2 is done. | Keep minimal; edit the sentence after trimming. |
| 15 | #481 D1: no live `--import-section-shapes` pass. | Not needed (the 3.6.0 pass stamped 0 of 88). |

Per-item flags reviewed by exception (each currently built as described; the agent's recommendation is "keep as built"
unless noted): #477 D3 (Mind Control may still target an Immobile unit; the move is refused), D5 (activation-time
repositions refused in both shapes), D14 (Sergeant as an AoF-only redefinition), D15 (importer accepts both once-per-round
wordings), D19 (a passive activation-start move on an Immobile unit is silent), D22 (Ambush Re-Deployment counts as
placement); #478 D2 (could-legally-charge judged before the move, impassable terrain not modelled), D4 (0.001" tie
tolerance; Instinctive stays 2D), D6 (a unit missing from the snapshot is never closest), D8 (Enhanced Brutal Gunner /
Targeting Visor / Buccaneer cover melee too), D11 (strike-backs, ability, Impact and spell hits carry no mark), D20
(Instinctive + a closest-target rule), D24 (Takedown Shot carries the row's mark); #479 D2 (-1 to hit family keeps
"shooting/charging"), D3 (Guarded / Sturdy on every Defense roll), D6 (Enhanced Changebound is the exact complement), D11
("own move" = the bearer moved), D13 (disembarking does not stamp - **worth a ruling**: it is the unit's own move action),
D14 (a charge from within 3" with no move path does not stamp - **worth a ruling**), D15 (own post-combat moves in the
enemy's activation stamp); #480 D2 (one closest flag per volley), D4 (incoming fire assumes we are the enemy's closest),
D9 (the planner claims a forfeiting free move although the post-attack switch is off), D12 (the Calculator's closest tick
defaults to ticked), D20 (the approach term uses the defaults); #482 D2 (a swapped pick is not re-applied), D3 (repair per
unit, not per list), D6 (the patch notice's text and surfaces), D7 (retired names classify as an outdated list); #483 D3
(the agreement test lives in the app project); #434 D3 (Versatile Defense's per-attack pick is still the interim).

## Merge checklist (owner)

1. Walk the GUI checklist above; record anything that fails (it reopens the item named).
2. Decide items 2-5 of the decisions table; if lists are trimmed, `--reforge` them, run the headless smoke, and edit the
   release-notes sentence (correction 2).
3. Re-verify before merging (CLAUDE.md): `dotnet test FutureOfDarkGrimness/FutureOfDarkGrimness.csproj` (4979 / 1),
   `dotnet test FdgRaylib.Tests` (4289), `dotnet build`, the headless smoke + `--verify`.
4. `git fetch origin` in both repos; confirm `origin/master` is still an ancestor (it was: a fast-forward).
5. Engine first: in `FutureOfDarkGrimness`, `git checkout master && git merge --ff-only feature/opr-3.6.1 && git push origin
   master`.
6. Then the superproject: `git checkout master && git merge --ff-only feature/opr-3.6.1` (the pointer already names the
   engine head) `&& git push origin master`.
7. Tag (owner only): `git tag v0.4.2 && git push --tags` - CI checks the tag against `<Version>` 0.4.2 and builds
   `FdgRaylib-<rid>-v0.4.2-OPR_3_6_1` archives; paste `docs/release-notes-v0.4.2.md` as the release body.
8. Then close #476-#485 (Outcomes, tick the index, move to `WorkItems/Archive.md`) and push.

## Deferred / not done (nothing silently cut)

- The GUI hand-verify, the fresh Army Forge share-link import, and every decision above: the owner's (no GUI launched, no
  external request made).
- A real two-process networked game with reader armies (test-pinned on the wire settings only).
- The CS8600 warning (finding 4) and the duplicate spell-morale log line (finding 5): written up, not fixed.
- No bench (no AI change). No build-dist, no tag, no push, no merge.

## Outcome

(open - awaiting the owner's hand-verify and decisions)
