# 481 - Re-bake all 88 books from the 3.6.1 snapshots

**Status**: done 2026-11-29 (awaiting owner review of the flagged decisions)
**Related**: #476 (umbrella), #477 / #478 / #479 (the supplements the books now embed), #480, #438 (the 3.6.0 re-bake - the template), #439 (spells), #482 / #483 (next), plan `docs/opr-3.6.1-upgrade-plan.md` ("#481 re-bake")
**Branch**: `feature/opr-3.6.1`, both repos. Model/effort: Sonnet 5.5 / medium.

## Goal

`FdgRaylib/Assets/Books/` contains the 88 OPR 3.6.1 books, baked reproducibly by `scripts/bake-books.sh` from the off-repo
3.6.1 snapshots, every one embedding the 3.6.1 supplement definitions; 528 spells (Combat Possession now complete); the
Combat Possession source-defect machinery gone; every shipped-data test re-pinned against values checked in the snapshots.

## Provenance of the snapshots (off-repo, copyrighted, never committed)

- GDF: `~/Projects/GDF Armies/opr-json-snapshots-3.6.1/` (48 books + the Wormhole Daemons parent entry + `_index.json`).
- AoF: `~/Projects/GDF Armies/Age of Fantasy/opr-json-snapshots-3.6.1/` (40 books + the Rift Daemons parent entry + `_index.json`).
- Fetched from Army Forge 2026-11-28 (the #476 intake); every book reports `versionString` 3.6.1 and the books stamp
  `OPR v3.6.1` from it. Reference diffs: `~/Projects/GDF Armies/Rules 3.6.1/census-3.6.0-vs-3.6.1-books.md` and
  `deep-diff-3.6.0-vs-3.6.1-books.md`.
- Bake command: `OFFLINE=1 scripts/bake-books.sh` (defaults now point at the 3.6.1 folders).

## Notes (newest first)

- 2026-11-29 (done): bake, re-pins, app cleanup and verification below. Commits: engine (WeaponEffectAssigner pins) then
  superproject (books + pins + script + app + docs).
  - **Dry run first** into a scratch dir, then the in-tree bake; the two are byte-identical (88/88 `cmp`), and a second
    scratch bake was byte-identical to the first - reproducible from the snapshots.
  - **Pass-by-pass** (OFFLINE=1): import "baked 88 book(s)", the two parents skipped as before (Wormhole / Rift Daemons);
    warnings exactly the 113 "no base declared ... estimated" of 3.6.0, no "Spell ... skipped", no "unrecognized effect
    text" (the bake would have exited 1); `--import-book` skipped (every pair priced); `--retrofit-effects` 0/88 patched;
    `--retrofit-bases` 0/88 patched; `--import-spells` "88 book(s) checked, 528 spell(s) stamped, 0 book(s) changed";
    `--rule-coverage`: Total references 30900, **Dead 0** (before: the 3.6.0 books read 30862, Dead 0).
  - **`--import-section-shapes` NOT run** (live Army Forge API; the brief forbade it unless truly needed). Why it was not
    needed: the 3.6.0 live pass stamped 0 of 88 books (every section matched, the importer classifies per-model sections
    itself), and the three per-model shipped-data tests still pass on the new books. What would change my mind: a new
    "Any model may ..." section in a 3.6.1 book that the importer missed; none of the 261 changed section labels is one
    (they are "one" -> "one each" wording and the renamed targets below). Left to #484's fresh-link import check.
  - **Before / after** (shipped 3.6.0 books vs the new ones; counted by script over the fdgbooks, then cross-checked
    against the census/deep-diff):

    | | 3.6.0 | 3.6.1 |
    |---|---|---|
    | books | 88 | 88 |
    | units | 1850 | 1854 (+4: AoF Human Empire Zashya 45 / Ivranik 65; Vampiric Undead Vlasmyir 55 / Duke Razvran 75 - all base 25mm round) |
    | upgrade options | 16316 | 16317 |
    | spells | 527 | 528 |
    | units with a different base cost | - | 448 (= census) |
    | option prices changed (same section + option id) | - | 1946 (= census) |
    | units whose weapon list differs (name / A / AP / range / qty) | - | 38 (census: 42 units; the difference is rule-only edits) |
    | units gaining Slow | - | 6 (Alien Hives Invasion Artillery Spore, AoF Dwarves / Halflings / Havoc Dwarves Artillery, AoF Ossified Crawler Catapult, Dwarf Guilds Artillery Gun) |
    | units lost | - | 0 |
    | base size changes | - | 3 (AoF High Elves Giant Eagles 60 -> 40mm, AoF Vampire Champions 32 -> 25mm, Ratmen Clans Weapon Experts circle 40mm -> rectangle) |
    | Quality / Defense / base model count changes | - | 0 |
    | unit ids / section ids | - | all stable; 6 units gain / lose an option or a section (Hive Lord, Thunder Support, Werewolf Champion -2 sections, Light Gunship, Acolytes, Death Walker Champ) - each matches a deep-diff line |

    Rule-text changes in the books: no `Anti-Cover` / `Anti-Regen` (or the three variants) and no `Precision Marksman`
    anywhere; 32 books embed `tokenPresent MovedThisRound` readers, 25 embed `attackingClosestValidTarget`; no book carries
    `attackingFromOver` or `attackedFromOver`. Brutal Gunner is defined by both supplements but carried by no unit in the
    3.6.1 data, so no book embeds it (expected, #478).
  - **Spells**: Combat Possession (AoF Shadow Stalkers) is whole: threshold 2, 12", up to two friendly units, +2" Advance /
    +4" Rush and Charge once, matching the snapshot's generation parameters. Deep Hypnosis (GDF Soul Snatcher Cults) and
    Seductive Invocation (AoF Vampiric Undead) carry `oncePerRoundKey` = their own spell name (#477 D15); every AoF book embeds
    the AoF Sergeant ("AP(+1) on its weapons when attacking"), GDF books the GDF one ("AP(+1) when attacking") (#477 D14).
  - **New weapons** (8 names in the books that were not in 3.6.0: Bitter Blade, Silver Sword, Ravager Mace, Snarling Staff,
    Pester Bombs, Purifier Pistols (AoF Human Empire / Vampiric Undead / Goblins), Heavy Transonic Cannon (GDF Robot Legions),
    Sgt. Carbine (GDF DAO Union); gone: Poison Bombs, Razor Blades, Sgt. Long Rifle). The keyword tables already give each a
    sensible effect set (no table change): blade / sword -> blade-standard, Mace -> crude-melee, AoF Staff -> energy-blade,
    Bombs -> mortar-artillery, Pistols -> ballistic-slug; Transonic Cannon and Sgt. Carbine match no keyword and fall to the
    faction default (Robot Legions gauss-particle, DAO Union its own), as the Sgt. Long Rifle did. Pinned in
    `WeaponEffectAssignerTests` (engine commit) so a table edit cannot silently move them.
  - **Removed with the Combat Possession defect**: `ArmyForgeScreen.SpellGaps` + `SpellDataNotes` + the draw loop (the table
    existed only for that one line), the `ArmyForge36Tests` "short of six spells says why" test (replaced by "every book lists
    six; Combat Possession is castable"), and `BookSpellCorpusPinTests.KnownSourceDefects` (the shortfall test is now "no
    book is short"). Kept: the importer's generic truncated-spell warning (`OprBookImporter.TruncatedSpellWarning`, covered by
    a synthetic test) - it is a parser guard, not Combat Possession-specific, and a future OPR truncation needs it.

## Decisions

- **D1 OFFLINE bake.** No live `--import-section-shapes` pass (see Notes). Flagged: if Chris wants the live pass for
  completeness it is a one-command rerun and the bake is otherwise unchanged.
- **D2 (flag) Book stamp 3.6.1 while `CurrentStamp` is still 3.6.0.** The books now say `OPR v3.6.1`; `OprRulesVersion.CurrentStamp`
  stays `OPR v3.6.0` until #483. Nothing in the suite compares the two, but anything that compares a list's stamp to the
  current one at runtime (the legacy-save notice, `ArmyReforge`'s exact-version match) sees 3.6.0 lists as current until #483
  and 3.6.1 books as "newer". That is the plan's order; #482 / #483 must land before this branch is released.
- **D3 No `WeaponEffectAssigner` table edit.** All eight new names already classify well; adding keywords ("transonic",
  "purifier") would only change a sensible default.
- **D4 `EnhancedHovers_...` now pins an empty set.** OPR's 3.6.1 texts for Enhanced Vinci Tech / Watchborn name their base, so
  the display-only "Base rule: X." line (#441 F7) no longer fires for any shipped book. The mechanism stays (3.6.0 armies embed
  the old text and `RuleGlossaryTests` still covers it).

## Re-pinned tests (everything else stayed green untouched)

Engine (4935 -> 4943; +8 = new `WeaponEffectAssignerTests` cases, no pin changed): none re-pinned.

App (`FdgRaylib.Tests`), 4 tests went red on the new books and one area was rewritten for Combat Possession:

| Test | Was | Now | Checked against |
|---|---|---|---|
| `ArmyForge36Tests.EveryShippedBook_IsStamped36_AndCarriesItsSystem` | `OPR v3.6.0` | `OPR v3.6.1` | every snapshot's `versionString` |
| `ArmyForge36Tests.ShippedBooks_ProduceALine_ExactlyWhenAReplaceCannotLand` | (3662, 841, 51) | (3663, 840, 51) | 3663 Replace sections counted straight from the 3.6.1 snapshots' upgrade packages (3662 in the 3.6.0 books by the same count); the 841 -> 840 is Werewolf Champion's "Replace Cursed Blade" section (target granted by another section) removed upstream (deep-diff L2911-2912) |
| `ArmyForge36Tests.EnhancedHovers_NameTheBaseRuleTheyLift_...` | Vinci Tech + Watchborn get "Base rule: X." | no Enhanced hover needs it | the two 3.6.1 descriptions (census L110-112, L362-364) |
| `ArmyForgeScreenTests.TacticalGrunts_AllSwapLeavesTheSpecialistSwapAvailableAndCompiled` | default Long Rifle, all-swap -> Carbine, labels "Replace all Long Rifles" / "Replace one Long Rifle" | default Carbine, all-swap -> Long Rifle (5), labels "Replace all Carbines" / "Replace one Carbine"; still 120 pts (100 + 5 + 15) | deep-diff L721, L738-747 (the weapons swap) |
| `ArmyForge36Tests` Combat Possession test | "5 spells, note says text missing" | `EveryBook_ListsSixSpells_AndShadowStalkersCombatPossessionIsCastable` | the snapshot's generation block (threshold 2, within 12", up to two friendly, +2" / +4") |
| `BookSpellCorpusPinTests` | 527 spells, `KnownSourceDefects` | `TheCorpus_Is88Books_And528Spells`; `EveryBook_CarriesItsSnapshotsSixSpells` | 88 x 6 = 528; the importer's own "528 spell(s) stamped" |

The plan predicted more re-pins (nine count-pinned `*ShippedDataTests`, `PerModel*`, `ForgeCrossSectionReplace`, `ArmyForgeScreenTests`
points); none of them went red, i.e. their pinned values are unchanged in 3.6.1 (the point deltas land on options those tests do not
pin, and the per-model / cross-section shapes did not move). Not re-pinned, and not re-checked beyond "still passes".

## Verification (all on the final tree)

- `dotnet build -p:UseSharedCompilation=false`: 0 errors. Engine suite 4943 passed / 1 skipped; app suite 4256 passed.
- `--validate-rules` both supplements: "OK: 401 definitions, no problems."
- `--rule-coverage FdgRaylib/Assets/Books`: 30900 references, Dead 0.
- `--book-to-army` over all 88 shipped books: 88/88 compile, 1854 units.
- `LC_ALL=C grep -P '[^\x00-\x7F]'` over every `.fdgbook`: empty.
- Headless smoke `printf "2\n2\n" | --headless --replay-out <scratch>`: exit 0, "Game result: outcome=Tie ... rounds=4", "Replay saved to:",
  `--replay ... --verify` PASS (4 snapshots, 0 failures).
- Sanity play with armies compiled from the re-baked books (scratch, `--scenario ... --headless --all-ai --trace-rules`,
  Orc Marauders vs Daemons of Change): exit 0, game to a win, `--verify` PASS. The trace shows the 3.6.1 wording firing from
  shipped books: "Burst Carbine at Avatar of Change: the closest valid target (read by Ferocious)", "Ultra Veteran Leader's
  Ferocious added 0.67 extra hits" (condition `AttackingClosestValidTarget`), and "Avatar of Change's Changebound added -1 to Hit
  rolls" with the not-moved gate (`Not(TokenPresent)`) evaluated, plus a "condition ... not met" line for the gate once it failed.
  A second scenario (DAO Union vs Havoc Brothers) also ran to exit 0 and `--verify` PASS.

## Known upstream defect (recorded, not fixed)

OPR's 3.6.1 `specialRules` records for **Blast** are wrong in 22 books (the census shows Blast's description reading "If the target is
hit all models within 4" of it are also hit", which is not the Blast X rule). The importer never reads the `specialRules` array
(it takes weapon rule names / values from the weapon entries and the catalog supplies the rule), so no shipped book is exposed.

## Deferred / not done (nothing silently cut)

- Live `--import-section-shapes` pass (D1).
- The GUI hand-verify below, and the benches the plan assigns to #480 / #484 (re-run bench (b) on the re-baked pool and the #482
  FdgLab pool).
- Everything in #482 / #483 (below) - untouched by the brief.

## Notes for #482 / #483

- Books are 3.6.1 and `CurrentStamp` is 3.6.0: every saved `.fdgarmy` / `.fdgsave` and the Random Army catalog / FdgLab pool still embed
  3.6.0 definitions and prices. The shipped-army tests that compile bundled armies against the books all still pass; I did not look
  at points brackets. Expect pools to drift (448 unit costs, 1946 option prices moved).
- `BundledBookRulebook.Defines` now answers from the 3.6.1 supplements: a 3.6.0 list that does not embed its definitions would report
  "Anti-Cover" / "Anti-Regen" (+ the three variants) as Unimplemented rather than OutdatedList (#477 note).
- The 3.6.1 section labels "Upgrade ... with one" became "... with one each" in 271 sections and several weapon names changed (Long Rifle /
  Carbine, Spectrum Scanner -> Ore-Scanner, Strafing Interceptor AA-Cannon 30" -> 15"): a 3.6.0 army that solves its picks back by
  label (`--retrofit-editable`, `--reforge`) may find an option gone; ids are stable, labels are not.
- `Scenarios/` .json files name units, not options, but a scenario army whose unit loadout changed (e.g. Tactical Grunts) will play with the
  3.6.0 weapons until re-forged.

## GUI hand-verify (owner)

With the shipped books (no scratch import needed any more):

- [ ] Army Forge: AoF Shadow Stalkers lists six spells, Combat Possession included, no yellow "text missing" line under the list; casting
  it gives two friendly units within 12" +2" Advance / +4" Rush and Charge once.
- [ ] Army Forge: AoF Human Empire shows Zashya and Ivranik, Vampiric Undead shows Vlasmyir and Duke Razvran (round 25mm bases).
- [ ] DAO Union Tactical Grunts: default weapon is Carbine; "Replace all Carbines" offers a Long Rifle; points 100 base.
- [ ] A Ferocious / Brutal unit's shoot panel marks the closest target (the first #478 checklist item, now on a shipped book).
- [ ] A Changebound / Darkborn unit that has not moved shows the defensive bonus; the "Moved" chip appears once it moves.
- [ ] Hover Enhanced Watchborn / Enhanced Vinci Tech in a book: the text names its own base and there is no "Base rule:" line.
- [ ] Dwarf Guilds: "Ore-Scanner" replaces "Spectrum Scanner"; Artillery Gun shows Slow (also Alien Hives Invasion Artillery Spore, AoF
  Dwarf / Halfling / Havoc Dwarf Artillery, Ossified Crawler Catapult).
