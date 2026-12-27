# 482 - OPR 3.6.1 derived data: `--reforge` by major.minor, Random Army catalog, FdgLab pool, scenarios, 3.6.0 army notice

**Status**: done 2026-11-29 (awaiting owner review of the flagged decisions and the out-of-bracket list)
**Related**: #476 (umbrella), #481 (the re-baked books this derives from), #483 (CurrentStamp - switches the D6 line on),
#484 (final verification), #440 (the 3.6.0 precedent: `--reforge`, catalog, scenarios), #462 (FdgLab twins), plan
`docs/opr-3.6.1-upgrade-plan.md` ("#482 derived data", D6, D7)
**Branch**: `feature/opr-3.6.1`, both repos.

## Goal

Everything derived from the bundled books is on the 3.6.1 books: the 32 tracked Random Army lists (`armies/`) and the 8
FdgLab pool lists (`FdgLab/armies/`) recompiled from their OWN selections (keeping the hand curation of #440's follow-up),
with every list the patch moved out of its points bracket reported to Chris rather than re-fitted (D7); every tracked
scenario runs; the six scenario saves rebuilt; and an army still stamped 3.6.0 gets an amber, non-blocking patch-level
notice (D6). Done = `--reforge` per D7 with tests, the data re-forged and verified, the notice built and tested on explicit
stamps, records written.

## Notes (newest first)

- 2026-11-29 (owner-requested trim of the three over-limit catalog lists - owner decision 2 in #484). Hand-edit loop: the
  selections edited, then `--reforge <that file>` (files passed explicitly). Rule for the cut: the fewest, least
  character-changing upgrade changes that land at or under the limit and as close to it as possible; no hero, no caster,
  no unit, no #482 repair touched. Candidates were trialled as scratch copies through `--reforge`; all below compiled with
  no catalog issue.
  - **`armies/GDF/3k - DAO Union.fdgarmy` 3090 -> 3000.** Chosen: Hover Tank (one of two) Twin Heavy Gauss Coilgun (65) ->
    Twin Homing AT-Missile Array (55) - the same A2 AP(4) Deadly(6) profile at 18" Indirect instead of 30"; Heavy Battle Suit
    Heavy Gauss Tandem-Rifle (95) -> Dual Missile Salvos (50, 30" A3 AP(2) Deadly(3) Unstoppable); Heavy Battle Suit drops
    Suit-Hull Plasma Rifles (35). Hover Tank 485 -> 475, Heavy Battle Suit 410 -> 330. Every unit keeps its role (both
    anti-tank platforms keep an anti-tank gun); no two-pick change reaches -90 without turning one of them into something
    else. Considered: (a) Tandem-Rifle -> Dual Hypersonic Missiles alone (3000, one pick, but the Heavy Battle Suit stops
    being anti-tank); (b) Coilgun -> Twin Heavy Helix Cannon + drop Suit-Hull Plasma Rifles (3000, two picks, but the
    anti-tank tank becomes a second blast tank); (c) drop the Security Grunts combined copy + the AT-Rockets (3000, loses 5
    models - rejected, upgrade cuts get there). Stealth Suits untouched (Recon Locator, Thrusters, Shredder Rifle x2).
  - **`armies/GDF/3k - High Elf Fleets.fdgarmy` 3020 -> 3000.** Chosen: Great Elemental Assault Laser Cannon (75, 18" A1
    AP(3) Deadly(3) Assault) -> Assault Burst Laser (55, 15" A2 AP(3) Assault), the sibling in the same pick; 460 -> 440.
    Considered: drop Vanquishers' Psy-Marker (2985; the pick 3.6.1 raised 20 -> 35, but the unit loses its spotter); drop
    Elemental Strikers' Ancient Spear + Combat Shield (3000; the unit loses AP and Armor(2)). Dropping one Shifters half's
    Heavy Phaser Blaster would unbalance the combined pair - not considered.
  - **`armies/GDF/2k - High Elf Fleets - Caster-Heavy.fdgarmy` 2005 -> 2000.** Chosen: Great Elemental Assault Missile
    Launcher (60) -> Assault Burst Laser (55), same 15" Assault anti-armour slot; 480 -> 475. All five casters untouched.
    Considered: Assault Shatter Cannon (55, 2000, but A3 Rending is anti-infantry); drop Acolytes' Ancient Spear or the
    Great Elemental's Elemental Shield (1995 each).
  - **Checks**: each list's report "N/N units re-applied by id, 0 fell back, 0 unsolved", in bracket (0 under), no catalog
    issue (no Error, no Warning); a second `--reforge` is byte-identical (3/3 `cmp`); embedded book JSON-equal to the bundled
    one, `OPR v3.6.1`; ASCII-only; `LaunchGate.BlockingProblems` at the list's limit (GDF) and `OverridableProblems` both empty
    (called on the built assembly from a scratch F# script); `--headless --army <file> --no-replay --seed 482` exit 0, both
    players loaded, `Game result:` (DAO Tie; both High Elf lists Win P2), 0 warnings. No test pins these lists (none
    re-pinned).
- 2026-11-29 (done). Commits: engine `eaf1cfc6` (notice); superproject `f081e83` (reforge + rulebook + notice surfaces +
  tests), then the data commit (40 lists, 6 saves, records; it also carries a report-only tweak to `ArmyReforge.Format`).
  - **Code.** `ArmyReforge.Reforge` now takes the recompile path when `SameRuleset(list stamp, book stamp)` - same
    major.minor - instead of exact version equality. On that path (`Reapply`) each saved playable unit's picks (host +
    merged copies) are audited by id (`AuditPick`): roster unit, section and option id must still exist, and the pick must
    not be one OPR SWAPPED (option now gains what the section used to replace, section now replaces what the option used
    to gain). A Replace pick that landed against the list's own book but no longer lands against the new one also counts
    (`NewUnappliedReplaces`). Units whose picks all pass keep them verbatim (ids, joins, combined links). A unit with a
    failing pick is first REPAIRED (`Repair`: keep every pick that passed, drop the failing ones, add at most two picks
    from sections not already used, so the compiled unit has exactly the saved size and weapon loadout; fewest additions,
    then `Closeness`, then price); only if that fails does the #440 recovery chain run (exact solve, label translation,
    nearest, substitution). No bracket fit on this path; the report prints `OUT OF BRACKET - reported, not re-fitted` and
    marks every catalog issue as one the saved list already had or one NEW with this book. The cross-minor path (3.5 -> 3.6)
    is unchanged, bracket fit included (#440 D4).
  - **Why repair before the chain.** The first dry run used the chain directly: `SelectionSolver.Solve` matches size +
    weapons only and breaks ties on price against the OLD price, so it re-solved DAO Union Stealth Suits without their
    Recon Locator (Ambush Beacon) - the exact curation loss D7 exists to prevent. The repair keeps it.
  - **Run** (`--reforge <40 tracked files>`; files passed explicitly, never the folders, because `armies/` and
    `armies/GDF/` hold three untracked lists of Chris's): 40 written, 0 unsolved, 0 failed. 386 playable units: **381
    re-applied by id unchanged, 5 repaired, 0 to the recovery chain**. Every list recompiled from its selections; none fell
    back to nearest fit. Idempotent: a second `--reforge` over the written files re-applies all 386 by id and is
    byte-identical (40/40 `cmp`). Every rebuilt file embeds a book identical to the bundled 3.6.1 one (JSON-equal, 40/40),
    stamped `OPR v3.6.1`; ASCII-only.
  - **Label drift carried by id** (59 notes, all expected 3.6.1 wording): 34 section-label-only ("Upgrade up to three
    models with one" -> "... one each" x12, "... two models ..." x5, the Long Rifle -> Carbine, Photon Rifle -> Transonic
    Carbine, Helix Cannon -> Twin Homing HE-Missile Array, Rough Claws -> Sabre-Bites, Linked Heavy Hail-Gun -> Linked
    AA-Machinegun, Great Smashing Club and 2x Claws -> 4x Claws section retitles), and 25 option labels that only carry the
    Anti-Cover / Anti-Regen -> Ignores Cover / Ignores Regeneration rename, plus Spectrum Scanner -> Ore-Scanner (the item
    renamed; the same pick). Nothing in the curated data was label-only: all 757 picks carry ids, so no pick was matched by
    label and nothing was lost to labels.
  - `--retrofit-editable <40> --dry-run`: 0 converted, 40 already editable, 0 left alone.
  - `--headless --army <file> --no-replay --seed 482`, all 40: exit 0, both players "Loaded", `Game result:` on every one,
    0 rule-drop warnings (table below).
  - **Scenarios**: all 28 tracked `Scenarios/*.json` with `--headless --scenario <json> --all-ai --no-replay`: 28/28 exit
    0 with `Game result:`, 0 rule-drop warnings, 0 scenario errors (table below). The six tracked `.fdgsave` siblings were
    rebuilt with `--make-scenario` and each then ran `--scenario <save> --all-ai` to exit 0 with `Game result:`.
  - **FdgLab pool**: the 8 `FdgLab/armies` lists re-forged like the catalog (they are the pool; `pool.json` only names
    paths - 27 paths, all present, none points at an untracked file; `mix*.json` carry none). Nothing else to regenerate.
  - **Owner's untracked files**: checksums taken before anything ran (18 files: every untracked file + `WindowMode.cs` +
    `WorkItems/310-*`); re-checked after the reforge and at the end: all OK, byte-identical.

## Per-list outcome (`armies/` = the Random Army catalog, `FdgLab/armies/` = the lab pool)

"by id / repaired" counts playable units; "3.6.0" is the saved file's own total. Band = the lobby's Random Army band
(`BotArmyPicker.BandPercentUnderLimit` = 5%). Every list recompiled from its own selections; none fell to nearest fit.

| List | Units: by id / repaired | Points 3.6.0 -> 3.6.1 (delta) | Bracket (band) | In bracket | Picks not re-applied by id | Catalog issues after |
|---|---|---|---|---|---|---|
| `FdgLab/armies/Alien Hives 2k - Horde Melee.fdgarmy` | 8 / 1 | 1900 -> 1895 (-5) | 2000 (1900-2000) | **UNDER band by 5** | Hive Lord | - |
| `FdgLab/armies/Battle Brothers 2k - Elite Shooting.fdgarmy` | 7 / 0 | 1990 -> 1960 (-30) | 2000 (1900-2000) | in | - | - |
| `FdgLab/armies/Dark Elf Raiders 2k - Transport.fdgarmy` | 9 / 0 | 2000 -> 2000 (+0) | 2000 (1900-2000) | in | - | - |
| `FdgLab/armies/Dwarf Guilds 2k - Ambush and Scout-Heavy.fdgarmy` | 11 / 0 | 1990 -> 1980 (-10) | 2000 (1900-2000) | in | - | - |
| `FdgLab/armies/High Elf Fleets 2k  - Caster-Heavy.fdgarmy` | 8 / 0 | 1955 -> 1980 (+25) | 2000 (1900-2000) | in | - | - |
| `FdgLab/armies/Human Defense Force 2k - Tough and Vehicle-Heavy.fdgarmy` | 8 / 0 | 1910 -> 1895 (-15) | 2000 (1900-2000) | **UNDER band by 5** | - | - |
| `FdgLab/armies/Orks 2k - Horde Mixed.fdgarmy` | 10 / 0 | 1975 -> 1965 (-10) | 2000 (1900-2000) | in | - | - |
| `FdgLab/armies/Robot Legions 2k - Mixed.fdgarmy` | 9 / 0 | 1920 -> 1905 (-15) | 2000 (1900-2000) | in | - | W: Great Monolith 800 pts (35% cap 700) - the saved list had it (805 under 3.6.0) |
| `armies/AoF/1k - Duchies of Vinci.fdgarmy` | 6 / 0 | 995 -> 1000 (+5) | 1000 (950-1000) | in | - | W: Automa Guard 355 pts (35% cap 350) - **NEW** |
| `armies/AoF/1k - Human Empire.fdgarmy` | 7 / 0 | 1000 -> 980 (-20) | 1000 (950-1000) | in | - | - |
| `armies/AoF/1k - Ogres.fdgarmy` | 6 / 0 | 995 -> 995 (+0) | 1000 (950-1000) | in | - | - |
| `armies/AoF/1k - Ossified Undead.fdgarmy` | 7 / 0 | 1000 -> 995 (-5) | 1000 (950-1000) | in | - | - |
| `armies/GDF/1k - Alien Hives.fdgarmy` | 4 / 1 | 1000 -> 995 (-5) | 1000 (950-1000) | in | Hive Lord | W: Hive Lord 355 pts (35% cap 350) - **NEW** |
| `armies/GDF/1k - Blood Brothers.fdgarmy` | 6 / 0 | 1000 -> 985 (-15) | 1000 (950-1000) | in | - | - |
| `armies/GDF/1k - Daemons of Change.fdgarmy` | 6 / 0 | 1000 -> 990 (-10) | 1000 (950-1000) | in | - | - |
| `armies/GDF/1k - Human Defense Force.fdgarmy` | 6 / 0 | 995 -> 995 (+0) | 1000 (950-1000) | in | - | - |
| `armies/GDF/1k - Prime Brothers.fdgarmy` | 5 / 0 | 1000 -> 980 (-20) | 1000 (950-1000) | in | - | - |
| `armies/GDF/2k - Alien Hives - Horde Melee.fdgarmy` | 9 / 1 | 1995 -> 2000 (+5) | 2000 (1900-2000) | in | Hive Lord | - |
| `armies/GDF/2k - Battle Brothers - Elite Shooting.fdgarmy` | 8 / 0 | 2000 -> 1965 (-35) | 2000 (1900-2000) | in | - | - |
| `armies/GDF/2k - Blessed Sisters.fdgarmy` | 11 / 0 | 2000 -> 1990 (-10) | 2000 (1900-2000) | in | - | - |
| `armies/GDF/2k - Dark Elf Raiders - Transport.fdgarmy` | 9 / 0 | 2000 -> 2000 (+0) | 2000 (1900-2000) | in | - | - |
| `armies/GDF/2k - Dwarf Guilds - Ambush and Scout-Heavy.fdgarmy` | 13 / 0 | 1990 -> 1980 (-10) | 2000 (1900-2000) | in | - | - |
| `armies/GDF/2k - High Elf Fleets - Caster-Heavy.fdgarmy` | 10 / 0 | 2000 -> 2005 (+5) | 2000 (1900-2000) | **OVER by 5** (trimmed to 2000, see Notes) | - | E: Over points limit 2005 / 2000 - **NEW** |
| `armies/GDF/2k - Human Defense Force - Tough and Vehicle-Heavy.fdgarmy` | 9 / 0 | 2000 -> 2000 (+0) | 2000 (1900-2000) | in | - | - |
| `armies/GDF/2k - Orks - Horde Mixed.fdgarmy` | 9 / 0 | 2000 -> 1975 (-25) | 2000 (1900-2000) | in | - | - |
| `armies/GDF/2k - Robot Legions - Mixed.fdgarmy` | 10 / 0 | 2000 -> 1990 (-10) | 2000 (1900-2000) | in | - | - |
| `armies/GDF/3k - Battle Brothers.fdgarmy` | 10 / 0 | 3000 -> 2975 (-25) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/3k - DAO Union.fdgarmy` | 11 / 1 | 2990 -> 3090 (+100) | 3000 (2850-3000) | **OVER by 90** (trimmed to 3000, see Notes) | Stealth Suits | E: Over points limit 3090 / 3000 - **NEW** |
| `armies/GDF/3k - Dark Elf Raiders.fdgarmy` | 12 / 0 | 3000 -> 3000 (+0) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/3k - Eternal Dynasty.fdgarmy` | 12 / 0 | 3000 -> 3000 (+0) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/3k - Goblin Reclaimers.fdgarmy` | 14 / 0 | 3000 -> 2980 (-20) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/3k - High Elf Fleets.fdgarmy` | 13 / 0 | 3000 -> 3020 (+20) | 3000 (2850-3000) | **OVER by 20** (trimmed to 3000, see Notes) | - | E: Over points limit 3020 / 3000 - **NEW** |
| `armies/GDF/3k - Knight Brothers.fdgarmy` | 11 / 0 | 3000 -> 2935 (-65) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/3k - Robot Legions.fdgarmy` | 12 / 0 | 2995 -> 2970 (-25) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/3k - Saurian Starhosts.fdgarmy` | 13 / 0 | 3000 -> 2970 (-30) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/3k - Soul-Snatcher Cults.fdgarmy` | 15 / 0 | 3000 -> 3000 (+0) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/3k - Titan Lords.fdgarmy` | 6 / 0 | 3000 -> 3000 (+0) | 3000 (2850-3000) | in | - | - |
| `armies/GDF/4k - Alien Hives.fdgarmy` | 14 / 1 | 4000 -> 3980 (-20) | 4000 (3800-4000) | in | Hive Lord | - |
| `armies/GDF/4k - Havoc Brothers.fdgarmy` | 12 / 0 | 3995 -> 3960 (-35) | 4000 (3800-4000) | in | - | - |
| `armies/GDF/4k - High Elf Fleets.fdgarmy` | 15 / 0 | 3990 -> 4000 (+10) | 4000 (3800-4000) | in | - | - |

Points drift (saved 3.6.0 total -> 3.6.1): catalog (32 lists) -65..+100, mean -7.5, 24 of 32 moved; lab pool (8) -30..+25,
mean -7.5, 7 of 8 moved. 35 of 40 still sit in their band.

### Out of bracket - for Chris (reported, NOT re-fitted, per D7)

The three over-limit catalog lists were trimmed by hand on Chris's request (2026-11-29 note above); the two FdgLab lists
are left as they are.

| List | 3.6.1 total | Miss | Effect today |
|---|---|---|---|
| `armies/GDF/3k - DAO Union.fdgarmy` | 3090 -> **3000** (trimmed) | was over 3000 by 90; now in band | launches in a 3000-pt lobby; Random Army offers it in band |
| `armies/GDF/3k - High Elf Fleets.fdgarmy` | 3020 -> **3000** (trimmed) | was over 3000 by 20; now in band | same |
| `armies/GDF/2k - High Elf Fleets - Caster-Heavy.fdgarmy` | 2005 -> **2000** (trimmed) | was over 2000 by 5; now in band | same, in a 2000-pt lobby |
| `FdgLab/armies/Alien Hives 2k - Horde Melee.fdgarmy` | 1895 | under the 1900 floor by 5 | lab pool only (not in the catalog); benches still run it |
| `FdgLab/armies/Human Defense Force 2k - Tough and Vehicle-Heavy.fdgarmy` | 1895 | under the 1900 floor by 5 | same |

New force-org Warnings (never Errors, never block a launch): `1k - Duchies of Vinci` Automa Guard 355 (cap 350), `1k - Alien
Hives` Hive Lord 355 (cap 350 - 3.6.1 made its Great Smashing Club a +5 pick, see the ledger). The fix for each is a hand
edit of that list's selections followed by `--reforge <file>` (the hand-edit loop); none was made here.

### Ledger - the five repaired units and the ten whose default weapon moved

Repaired (pick did not re-apply by id; the other picks kept by id; the loadout reproduced exactly):

- **3k - DAO Union / Stealth Suits** 185 -> 200: 3.6.1 swapped the default and the option under the same ids ("Replace any
  Shredder Rifle: Fusion Carbine" became "Replace any Fusion Carbine: Shredder Rifle"); by id the unit would have fielded two
  Fusion Carbines. Repaired to "Shredder Rifle" x2 - still 1 Fusion Carbine + 2 Shredder Rifles; Recon Locator and Thrusters kept.
- **Hive Lord** in `1k - Alien Hives` (350 -> 355), `2k - Alien Hives - Horde Melee` (470 -> 475), `4k - Alien Hives` (one of
  two: 480 -> 485) and the FdgLab twin (470 -> 475): 3.6.1 made 4x Claws the default and the Great Smashing Club a +5 pick
  ("Replace 4x Claws: 2x Claws, Great Smashing Club"), so the saved "Replace Great Smashing Club" no longer landed. Repaired by
  adding that pick before the great-weapon swap; the blade/club loadout is the saved one. (The 4k list's second Hive Lord took
  "Replace 4x Claws" to a cannon - the same unit by id, kept.)

Default weapon moved under the list (no pick involved, so by D7 the unit takes the 3.6.1 default; each book offers a +5
"Replace all ..." back to the 3.6.0 weapon - see D5):

- DAO Union Tactical Grunts x2 (`3k - DAO Union`): Long Rifle -> Carbine (8 each)
- Eternal Dynasty Warriors x2 (`3k - Eternal Dynasty`): Long Rifle -> Carbine (7 each)
- Robot Legions Eternals x3 (`2k - Robot Legions - Mixed`, `3k - Robot Legions`, the FdgLab twin): Photon Rifle -> Transonic Carbine
- Robot Legions Snipers (`3k - Robot Legions`): Reaper Sniper Rifle -> Spark-Sniper Carbine
- Saurian Starhosts Gecko Snipers (`3k - Saurian Starhosts`): Sniper Rifle -> Shock-Sniper Carbine

## Headless load check per list (`--headless --army <file> --no-replay --seed 482`)

All 40: exit 0, both players loaded the list, 0 rule-drop warnings, `Game result:` printed (outcomes are the solo
CLI-vs-AI EOF game and carry no meaning beyond "it plays").

## Scenario runs (`--headless --scenario Scenarios/<name>.json --all-ai --no-replay`)

| Scenario | Exit | Rule warnings | Result |
|---|---|---|---|
| 256-friendly-in-lane | 0 | 0 | Tie, rounds=4 |
| 332-match-already-decided | 0 | 0 | Win P1 (AI), rounds=3 [2, 0] |
| 334-forced-charge-band | 0 | 0 | Tie, rounds=4 |
| 336-weapon-rules-showcase | 0 | 0 | Tie, rounds=4 |
| 337-shaken-picker | 0 | 0 | Win P1 (AI), rounds=4 [1, 0] |
| 340-sniper-split-targets | 0 | 0 | Win P2 (AI), rounds=3 [0, 1] |
| 363-wall-shadow-engage | 0 | 0 | Tie, rounds=4 |
| 377-spell-verify | 0 | 0 | Win P1 (AI), rounds=4 [2, 0] |
| 401-deadly-clumps-singles | 0 | 0 | Tie, rounds=4 |
| 401-deadly-clumps | 0 | 0 | Tie, rounds=4 |
| 408-versatile-backout | 0 | 0 | Win P1 (AI), rounds=3 [1, 0] |
| 425-artillery-hold | 0 | 0 | Tie, rounds=4 |
| 446-activate-in-dangerous | 0 | 0 | Tie, rounds=4 |
| crowded-2v2-3k (uses four re-forged catalog lists) | 0 | 0 | Win P1 (AI) and P2 (AI), rounds=4 [2, 0, 0, 0] |
| example-shootout | 0 | 0 | Win P1 (AI), rounds=4 [2, 0] |
| example-walled-advance | 0 | 0 | Tie, rounds=4 |
| instinctive-compelled-shoot | 0 | 0 | Tie, rounds=4 |
| limited-hold-fire | 0 | 0 | Win P2 (AI), rounds=4 [0, 1] |
| limited-weapons-test | 0 | 0 | Win P1 (AI), rounds=2 [1, 0] |
| p16-takedown-extra-attacks | 0 | 0 | Tie, rounds=4 |
| p19-coordinate | 0 | 0 | Tie, rounds=4 |
| pilein-wrap-demo | 0 | 0 | Tie, rounds=4 |
| regenerative-strength | 0 | 0 | Tie, rounds=4 |
| rout-spillout | 0 | 0 | Tie, rounds=4 |
| surprise-attack-ai-target | 0 | 0 | Tie, rounds=4 |
| surprise-attack-burst | 0 | 0 | Win P1 (AI), rounds=4 [1, 0] |
| vengeance-marks-the-killer | 0 | 0 | Tie, rounds=4 |
| vinci-tech-gate | 0 | 0 | Tie, rounds=4 |

Rebuilt saves, then `--scenario <save> --all-ai --no-replay`: 334-forced-charge-band (Tie), 340-sniper-split-targets (Win P2),
401-deadly-clumps-singles (Tie), 401-deadly-clumps (Tie), 408-versatile-backout (Win P1), vinci-tech-gate (Win P2) - all exit 0,
0 warnings. The rebuild's only content changes are fresh model GUIDs and a `RulesVersion` stamp: the old six saves predate
#444 and carried none, so they were "legacy" saves (the "This save predates the OPR 3.6 upgrade" line on resume); they now
stamp `OPR v3.6.0` (CurrentStamp at compile time) and show no line.

## Decisions

- **D1 Same ruleset = same major.minor** (`ArmyReforge.SameRuleset`, plan D7). A patch keeps OPR's ids (all 757 curated
  picks resolved by id; 0 section or option ids gone), so the selections still mean the same picks. Unparseable stamps fall
  back to exact equality.
- **D2 (flag) A pick whose id survives but whose meaning OPR swapped does NOT re-apply.** Detected structurally (the option now
  gains what its section used to replace AND the section now replaces what the option used to gain). Without it, 3k DAO Union
  Stealth Suits would silently invert to 2 Fusion Carbines. Only one such pick in the data. A swap OPR made in a way this test
  does not see (e.g. a renamed weapon on one side) would re-apply by id and show up only as a weapon diff in the report.
- **D3 (flag) Repair before the recovery chain, per unit not per list.** D7 says "nearest-fit per list only when one does
  not" resolve. I read the fallback at UNIT granularity: one bad pick does not throw away the other 380 units' curation, and
  within the unit the repair keeps every pick that did re-apply. The chain (exact solve / translate / nearest / substitute) is
  still the last resort and is reached by no unit in the data. If Chris meant "the whole list falls back", it is a two-line
  change in `Reapply`, and it would have cost DAO Union's Stealth Suits their Recon Locator (see Notes).
- **D4 No bracket fit on the same-ruleset path; the cross-minor path keeps its fit** (#440 D4 stands for a 3.5 list). Five
  lists are out of bracket and listed above.
- **D5 (flag) A unit whose DEFAULT weapon 3.6.1 changed takes the new default** (10 units, ledger). There was no pick to
  re-apply, so D7's "from its own selections" gives the 3.6.1 default; each book offers a +5 "Replace all ..." back to the
  3.6.0 weapon. Not applied: it would be my curation, it costs points, and two of those lists already sit at or over their
  bracket (3k DAO Union 3090, 3k Eternal Dynasty 3000). Chris may want some back (Long Rifles on Tactical Grunts were the point of the 3.6.0 loadout).
- **D6 (flag) The patch-level notice text and surface.** `LegacyArmyNotice.Line` now returns, for an army one patch behind,
  "Army '<name>' was built on OPR v3.6.0; re-forge it to update to OPR v3.6.1" (ASCII). It rides every surface the legacy line
  already uses, in the same amber, never blocking: the lobby roster (`LobbyScreen.LegacyArmyNotices`), the Forge's status line
  on open (`ArmyForgeScreen.LoadedStatus`, `EForgeStatusKind.Notice` = amber) and the CLI's "Loaded ..." line
  (`ArmyLoader.LegacyNotice`). The existing older-minor treatment is ALSO amber and non-blocking (#440 D7) - the brief's
  "blocking" premise does not hold; the two differ by wording ("plays with 3.6 rules" vs "re-forge it to update"). A NEWER
  patch than the build's gets nothing (a list forged on newer data has nothing to update - and right now, with CurrentStamp
  3.6.0, that is exactly every re-forged list). No new GUI surface. See the design fork below for "re-forge" itself.
- **D7 (flag) Retired 3.6.0 rule names classify as an OUTDATED list, not Unimplemented.** `BundledBookRulebook.Defines`
  learns the five #477 R9 renames (Anti-Cover, Anti-Regen, Anti-Cover Aura, Anti-Cover when Shooting, Anti-Cover when Shooting
  Aura -> the "Ignores ..." names) through a `RetiredNames` table that answers only that question. It does NOT resolve the old
  name for play (no alias, honouring #477's "deleted, not aliased"). The drop text then reads "the current rulebook implements
  it, but this saved list predates it ... rebuild the list" - true in substance (it is implemented, under its 3.6.1 name).
  Only a 3.6.0 list too old to embed its definitions can reach this; none of the tracked lists can (they embed everything).
- **D8 Two app tests made stamp-independent** (`Legacy35ArmyTests` "Fresh" slot, `LegacySaveNoticeLobbyTests` "Fresh" slot):
  they used the literal `OPR v3.6.0` to mean "a current army", which #483's bump would turn into a patch-behind army with a
  line. They now use `OprRulesVersion.CurrentStamp` - same meaning, survives #483. The engine `NoNotice_...` test likewise.
- **D9 Scenario fixture armies not re-authored** (see Deferred). They are hand-authored, carry no book, play their own embedded
  definitions, and all run clean.

## Design fork (D6) - what "re-forge it to update" means for a player

**Resolved 2026-11-29 (Chris): no in-app re-forge action.** A list built on an older patch simply keeps playing on its embedded book. The notice no longer tells the player to re-forge; it now reads "Army '<name>' was built on OPR v3.6.0; it keeps the army rules and points of that version" (`LegacyArmyNotice.Line`). Quotes of the earlier "re-forge it to update" wording elsewhere in this file are the history of what #482 first shipped. The options below are kept as the record.

The ruled wording points at a re-forge, but the only re-forge today is the dev CLI `--reforge`. The Forge reopens a list
against its OWN embedded book (#441 F2), so opening a 3.6.0 list there and saving keeps it on 3.6.0. Options:

- **A. (built) Keep the ruled text.** Accurate for us (CLI), vague for a player; costs nothing.
- **B. (recommended, not built) A Forge "Update to the bundled book" action** on a list whose stamp is a patch behind: run
  `ArmyReforge.Reforge` on it in memory (the same-ruleset path - the report already says what moved) and adopt the result as
  an unsaved edit, so the player sees the new points and saves when happy. Small: the engine already does all of it; the work
  is moving `ArmyReforge` out of `FdgRaylib/Cli` into a shared spot, one button, and showing the report lines (out of bracket,
  repaired units) in the existing reconciliation pane. This is the #441 fork's deferred option C, now cheap.
- **C. Auto-reforge on load.** Silent changes to a saved list's points; rejected.

If B is chosen, the notice text can then say "use Update in the Forge". Needs a number (not filed - see Deferred).

## Deferred (nothing silently cut)

- **The two under-floor FdgLab lists and the two new force-org Warnings** - Chris's curation (D4); the three over-limit
  catalog lists were trimmed 2026-11-29 (Notes). The tool supports the
  hand-edit loop: edit `selections`, `--reforge <file>`.
- **The ten default-weapon units** (D5) - Chris's call.
- **Design fork option B** - needs owner sign-off and a number; no number filed (482 was the only reservation, and filing
  needs a `git fetch origin` against master).
- **Scenario fixture armies that embed 3.6.0 rule shapes** (D9): `Scenarios/armies/VinciGateDemo.fdgarmy` embeds the 3.6.0
  Vinci Tech ("shooting over 9" / charging over 6""), which 3.6.1 replaced with "the closest valid target" (#478), so the
  `vinci-tech-gate` scenario now demonstrates a 3.6.0 rule; `Scenarios/armies/408-VersatileAndWeaponTeam.fdgarmy` embeds
  Anti-Cover and the 3.6.0 Hold the Line (shot/charged from over 9"). Both still play exactly as authored (their own copies
  win). Re-authoring them changes what the scenario tests - worth a look in #484 or alongside the #478 hand-verify.
- **FdgLab twins still diverge from their `armies/` siblings** (#462, unchanged by this item; e.g. the lab Alien Hives 2k is
  1895, the catalog one 2000). They were re-forged as they stood.
- **No bench** (not required by the brief).

## Notes for #483

- Bumping `OprRulesVersion.CurrentStamp` to `OPR v3.6.1` is what switches the D6 line on: every army whose embedded book says
  `OPR v3.6.0` then shows "Army '<name>' was built on OPR v3.6.0; re-forge it to update to OPR v3.6.1" in the lobby, the Forge
  status and the CLI. No tracked list will (all 40 are 3.6.1); Chris's three untracked lists (`armies/3k High Elf Fleets`,
  `armies/GDF/2k - High Elf Fleets`, `armies/_DeleteMeHeroesTest`) are 3.6.0 and will. The logic and its tests take explicit
  stamps, so nothing in the #482 tests changes with the bump.
- The six rebuilt scenario saves stamp `OPR v3.6.0` (the stamp at compile time). The save notice compares major.minor, so
  they stay silent after the bump; re-running `--make-scenario` after the bump would restamp them `OPR v3.6.1` (optional).
- `LegacySaveNoticeTests` :41 / :53 pin CurrentMajorMinor "3.6" - unaffected by a patch bump; the plan's re-pin list there is
  still #483's to check.

## Notes for #484

- GUI hand-verify below. The out-of-bracket list and D2/D3/D5/D6/D7 are the owner-review set.

## Re-pinned tests

None. Both suites stayed green on the re-forged data with no pin changed (no test pins a curated list's points or loadout;
`ArmyCatalogTests` walks the folder and compares the streaming index with a full deserialize, which holds). New tests: engine
4943 -> 4953 (`LegacyArmyNoticeTests`: 7 `IsOlderPatch` cases, the 3.6.0-in-3.6.1 line, the legacy line against an explicit
stamp, one more `IsLegacy` case); app 4256 -> 4277 (`ArmyReforgeTests`: `SameRuleset` x6, labels-moved by id, swapped default
repaired keeping the other picks, gone option id repaired, removed unit reported UNSOLVED, bracket miss x3 reported not fitted;
`BundledBookRulebookTests`: the five renames x5 + a stale list classified OutdatedList; `PatchArmyNoticeTests`: lobby lines
and Forge status on explicit stamps).

## Verification (final tree)

- `dotnet build -p:UseSharedCompilation=false`: 0 errors.
- Engine `dotnet test FutureOfDarkGrimness/FutureOfDarkGrimness.csproj --no-build`: 4953 passed / 1 skipped.
- App `dotnet test FdgRaylib.Tests --no-build`: 4277 passed.
- `--validate-rules` both supplements: "OK: 401 definitions, no problems."
- `--rule-coverage FdgRaylib/Assets/Books`: 30900 references, Dead 0.
- Headless smoke `printf "2\n2\n" | --headless --replay-out <scratch>`: exit 0, `Game result:`, `Replay saved to:`;
  `--replay <file> --verify` PASS.

## GUI hand-verify (owner)

- [ ] Lobby, Random Army: GDF at 1000 / 2000 / 3000 / 4000 and AoF at 1000, a few re-rolls each; the trimmed 2k High Elf
  Fleets - Caster-Heavy (2000), 3k DAO Union (3000) and 3k High Elf Fleets (3000) lists come up in band and LAUNCH accepts them.
- [ ] Forge: open `armies/GDF/3k - DAO Union.fdgarmy` - Stealth Suits show "Replace any Fusion Carbine: Shredder Rifle" x2 with
  the Recon Locator and Thrusters; Tactical Grunts carry Carbines. Total 3000 (trimmed: one Hover Tank on the Twin Homing
  AT-Missile Array, Heavy Battle Suit on Dual Missile Salvos without Suit-Hull Plasma Rifles).
- [ ] Forge: open `armies/GDF/1k - Alien Hives.fdgarmy` - Hive Lord shows the "2x Claws, Great Smashing Club" pick plus the Great
  Slashing Blade swap; 355 pts with the amber 35% warning.
- [ ] After #483 only: put one of your untracked 3.6.0 lists in a lobby - one amber line "Army '...' was built on OPR v3.6.0;
  re-forge it to update to OPR v3.6.1" under the roster, LAUNCH still enabled; opening it in the Forge shows the same text in the
  amber status line.
