# 497 — Verify the 31 new bot army lists before they ship

**Status**: verified 2026-12-25 - awaiting Chris's review (two engine gaps filed as #498, #499)
**Related**: #191 (lists made 2026-12 for wide-pool self-play; they also ship as bot choices for players), #498 (Swift), #499 (Primal / Royal Warrior), #436 D6 (the behaviour-gap list both come from)

## Goal
Each of the 31 lists added under `armies/AoF` (20) and `armies/GDF` (11) loads in the Army Forge with no warnings,
every special rule on it is one the engine implements (see "Known stubs" in `docs/EngineNotes.md`), and its points
total is legal. The 4,000-point Battle Brothers list's balance is looked at (it stood out in self-play results).

## Notes (newest first)
- 2026-12-25 (later): both engine gaps found here are implemented and awaiting review - #498 (Swift ignores Slow) and
  #499 (a 6 to hit earns a follow-up attack). 17 tracked lists were reforged against the re-baked books (7 for Swift,
  10 for the extra-attack family); points and selections are unchanged in all of them. The self-play win rates quoted
  below for lists carrying those rules predate the fixes.
- 2026-12-25 (Fable 5.2, Green clone at app 11b370dc / engine fb02f8ed): verified. The 31 files are exactly the ones
  commit 897ca61a added. Nothing in `armies/` was edited.
  - **Loads with no warnings: 31 / 31.** Checked with the functions the Forge's Load calls, not by clicking through
    the GUI: every file has its editable session, `EditableSession.Measure` reports no drift, no legacy / older-patch
    notice (all embed `OPR v3.6.1`), `ListValidator` 0 errors and 0 warnings, `ForceOrgValidator` 0 warnings, the
    embedded book is identical to the bundled one, and the playable half equals a fresh compile of the file's own
    selections. All Latin-1 (no `?` glyphs). `--reforge --dry-run`: 31 / 31 recompiled by id, 0 unsolved.
  - **Points: legal, 31 / 31**, each exactly at its limit (1000 x7, 2000 x18, 3000 x4, 4000 x2), 0 unattributed.
  - **Rules resolve: 31 / 31.** Every unit, weapon and spell reference resolves at its attachment scope through the
    army-load ladder (`ResolveOrDescribeDrop`): 0 dropped, 0 wrong scope, 0 missing argument. `RuleFireLint` over every
    definition in use flags only the engine's allowlisted markers (Hero, Unique Hero, Limited, Teleport, Deathstrike).
  - **Rule by rule against the book.** 233 rules (213 on units and weapons, 20 more reached only through auras, buffs
    and spells) and 168 spells, compared with the OPR 3.6.1 text in the off-repo snapshots. All 168 spells match on
    threshold, range, target count, friend / foe, line of sight, hits, AP and rules. 197 rule descriptions are the
    official text word for word; the rest are wording-only differences or our own helper rules. I read each
    definition against its text and checked the engine for the ones that looked different. Implemented as written,
    despite how the data reads: Fearless (4+), Ravage and Regenerative Strength (own stage, every strike, once per
    round), Harassing / Hit & Run (once per round), Crossing Strike (weapon excluded from normal attacks), Caster
    (6-token cap), the Enhanced 2D3 moves (summed into one move), marks of Quick Shot / Rapid Charge / Indirect /
    +6" range. All 17 names the #191 note listed as unchecked are covered. Transport "in contact" vs the Army Forge
    JSON's "within 2 inches" is #427 D7 (the PDF wins), not a gap.
  - **Real gaps, both already on #436 D6's list but never given a number:**
    - **Swift -> #498.** Book: "may ignore the Slow rule". Engine: ignores Difficult terrain, the unit stays Slow.
      `2k - Dwarves` (Berserker Lord + Berserkers) and `2k - Ossified Undead` (Great Stalker + Stalkers): both joined
      units are Slow and should move 6" / 12", they move 4" / 8".
    - **Primal / Royal Warrior (+ Enhanced, its Aura, the Jade Claws spell) -> #499.** Book: a 6 to hit lets the
      model roll one more attack. Engine: an automatic extra hit. Every unit of `1k - Saurians` (Primal) and of
      `3k - Dragon Empire` (Royal Warrior) is a little stronger than the book.
  - **Known approximations, owner-decided, no new item:** Protection Feat (`1k - Saurians`, #434 D4: braced at
    activation start instead of when wounds land), Precision Feat (`2k - Ossified Undead`) and Speed Feat Aura
    (`2k - Orcs`) offered at activation start (#435 D7).
  - **4k Battle Brothers balance: no change needed.** Wide-pool generation 0b (`FdgLab/data/2026-12-15-v4-gen0b` in
    the Purple clone, 4,202 1v1 games): it scores 53.2% over 205 games (57% in seat A, 49% in seat B), mid-table;
    all lists range 20.7% to 79.3%. Its worst pairing is 4k Robot Legions at 38% over 46 games, then 4k Alien Hives
    43% / 52, 4k Havoc Brothers 61% / 57, 4k High Elf Fleets 68% / 50. The "lost all 4" in #191 was a 4-game sample.
    For reference, new lists at the ends: `2k - Human Empire` 28.5%, `2k - Ossified Undead` 31.9% (the #498 list),
    `1k - Chivalrous Kingdoms` 34.8%, `2k - Wolf Brothers` 35.7%; `2k - Beastmen` 65.8%, `2k - Vampiric Undead`
    65.2%, `2k - Havoc Warriors` 64.7%.
  - **Six lists have no self-play games at all** in generation 0 or 0b: 1k Elven Jesters, 1k Saurians, 2k Jackals,
    2k Machine Cults, 2k Orcs, 2k Wood Elves (the other 25 have 91 to 255 1v1 games each). Their only games were the
    two each from 2026-12-15. I ran one headless mirror game per list (`--headless --no-replay --seed 497 --army`):
    6 / 6 exit 0 with a `Game result:` line, no `[rules]` warning, no exception. Their balance is unmeasured.
  - **Not done:** opening the lists in the GUI Forge by hand; reading the engine code behind each of the 75 core
    rules line by line (their definitions were compared with the text, the code only where something looked off).
- 2026-12-25: Filed. The lists were built to be balanced and reasonable but their special rules were never checked
  one by one. They have played thousands of self-play games with no faulted games, which shows they load and run,
  not that every rule on them does what the book says.

## Decisions
- 2026-12-25: #498 and #499 are separate items, not notes here: each is an engine change other work will want to
  reference, and neither needs a list edited. The lists are correct data; the engine is what differs from the book.
- 2026-12-25: left open rather than archived - whether #498 / #499 hold the 3.6.1 release is Chris's call.

## Outcome
