# 483 - OPR 3.6.1 version and docs: CurrentStamp, RULES_VERSION x2, app 0.4.2, release notes, the patch-notice switch-on

**Status**: done 2026-11-29 (one unanticipated finding on replay `--verify`, below; owner decision wanted)
**Related**: #476 (umbrella), #482 (built the D6 notice this item switches on), #481 (books), #484 (final verification),
#444 (the 3.6.0 precedent: `OprRulesVersion`, `RULES_VERSION`), #440, plan `docs/opr-3.6.1-upgrade-plan.md` ("#483", D6, D8)
**Branch**: `feature/opr-3.6.1`, both repos. Engine `529f48e8`; superproject: the `483:` commit that carries this file.

## Goal

The build says it plays OPR 3.6.1 everywhere a human or a file can see it, and the three places that name the ruleset cannot
drift apart unnoticed: engine stamp `OPR v3.6.1`, `RULES_VERSION=OPR_3_6_1` in `scripts/build-dist.sh` and
`.github/workflows/release.yml`, app version 0.4.2 (D8), release notes written, CLAUDE.md and the engine docs current. Done =
those, a test tying the three, the D6 patch notice proven live end to end, and the legacy files' behaviour recorded.

## Notes (newest first)

- 2026-11-29 (#484): **the `--replay --verify` finding below is FIXED** (orchestrator's decision, flagged for the owner in
  `WorkItems/484-opr-3-6-1-verification.md`). `ReplayVerifier` now rebuilds each snapshot under the rules stamp of the
  snapshot it was built from (`GameSaveSerializer.SaveWithStamp` / `RulesVersionIn`), so a stamp-only difference is no
  longer a failure, and an older stamp prints one note: "Recorded on OPR v3.6.0; verified under OPR v3.6.1 (the snapshots
  are rebuilt with the recorded stamp)." Nothing else is relaxed: a stamp that changes between two snapshots of one session
  (no resume) still fails, and a corrupted delta in an old-stamp replay is still caught (tests). Three real 0.4.1-dev
  replays (one recorded by the `fb2d16d` build) now PASS with that note; `--dump` / `--events` / `--stats` / `--at N
  --make-save` and the resume work on them, and the GUI viewer's load path (`ReplaySession.Load`, browser row, seek,
  instant autoplay to the end) opens them without an error (app test with a restamped replay, plus a one-off run on the
  three real files). The release-notes "Replays" bullet now says `--verify` passes and notes the older stamp.
- 2026-11-29 (done).
  - **Code.** Engine: `OprRulesVersion.CurrentStamp` -> `"OPR v3.6.1"` (+ two doc comments, `GameSaveFile.RulesVersion` comment),
    `LegacySaveNoticeTests` :41 / :53 re-pinned to 3.6.1. App: `RULES_VERSION` -> `OPR_3_6_1` in both files (and the example
    version strings in their comments), `Directory.Build.props` `<Version>` 0.4.1 -> 0.4.2. No git tag (the owner tags).
  - **New tests** (app, `RulesVersionAgreementTests`, 3): the stamp maps to `OPR_x_y_z`; `build-dist.sh` default and
    `release.yml` env each equal it. Repo root = walk up from the test binary to the dir holding `Directory.Build.props` +
    `scripts/` (`Assert.Ignore` when the source tree is not reachable, the `CalculatorTextSafetyTests` precedent). Proven to fail:
    `build-dist.sh` set to 3_6_0 -> that test fails alone; `release.yml` set to 3_6_0 -> that test fails alone; stamp set to
    3.6.0 -> both fail; all restored, 3/3 green. `PatchArmyNoticeTests` +2: against the LIVE stamp a 3.6.0 list gets the patch line
    and a 3.5.3 list the legacy line; every git-tracked list under `armies/` and `FdgLab/armies/` (40) raises no notice
    (untracked lists are the owner's and may be a patch behind).
  - **One test the bump broke that #482 had not listed:** `LobbyForceOrgNoticeTests.Army(...)` defaulted its stamp to the literal
    `OPR v3.6.0` ("a current army"), so `TheRosterShowsTheLegacyLinesFirst_...` gained a patch line. Default is now
    `OprRulesVersion.CurrentStamp` (same fix #482 D8 applied to `Legacy35ArmyTests` and `LegacySaveNoticeLobbyTests`, which DID
    survive the bump as it said). `LegacySaveNoticeTests` :96-98 and `LegacyArmyNoticeTests` :34 deliberately feed 3.6.0 /
    3.6.2 as "same major.minor, no notice" and stay.
  - **Six scenario saves** rebuilt with `--make-scenario` (stamp `OPR v3.6.1`); each ran `--headless --scenario <save> --all-ai
    --replay-out <scratch>` to exit 0 with `Game result:`, no rule-drop or scenario-error lines. The diff is the stamp plus the
    regenerated ids, as in #482.
  - **Docs.** CLAUDE.md: version examples to 3.6.1 / 0.4.2, the bump rule says a patch bump counts and names the new test, a
    pointer to the 3.6.1 plan under the 3.6 one. `docs/EngineNotes.md` :26: two "until #481" clauses made true (the bundled books
    no longer embed `attackedFromOver` / `attackingFromOver`; only 3.6.0 army files do). "Core Rules v3.6.0" citations left alone:
    none of them cites text 3.6.1 changed (Immobile is not cited in either file). README untouched. Release notes:
    `docs/release-notes-v0.4.2.md`.
  - **Verification** (before each commit): `dotnet build -p:UseSharedCompilation=false` 0 errors; engine 4974 passed / 1 skipped;
    app 4283 -> 4288 passed (+3 agreement, +2 notice); `--validate-rules` both supplements "OK: 401 definitions"; `--rule-coverage`
    Dead 0 (30900 refs); headless smoke exit 0, `Game result:` then `Replay saved to:`, `--verify` PASS.

## What a 3.6.0 file does in the 3.6.1 build (observed 2026-11-29, headless, scratch copies)

| Input | Behaviour |
|---|---|
| 3.6.0 army (`armies/_DeleteMeHeroesTest`, "Watch Brothers") | CLI "Loaded ..." then amber-equivalent line `Army 'Watch Brothers' was built on OPR v3.6.0; re-forge it to update to OPR v3.6.1` for each seat; game plays to `Game result:` (exit 0), replay saved. Lobby and Forge status lines are pinned by `PatchArmyNoticeTests` (explicit and live stamps); no GUI was launched. |
| 3.6.1 army (a tracked `armies/GDF` list) | No notice, plays, exit 0. All 40 tracked lists are on 3.6.1 (test). |
| 3.5 army (a 3.6.1 list with its stamp edited to 3.5.3, scratch) | Unchanged legacy line `Army 'X' was built for OPR v3.5.3; it plays with 3.6 rules`; plays, exit 0. |
| 3.6.0 `.fdgsave` (the six scenario saves from the previous commit) | Loads and resumes with no notice (the save notice compares major.minor); game runs to `Game result:`; `--verify` of the resulting replay PASS; the replay a resumed save records is stamped 3.6.1. |
| 3.6.0 `.fdgreplay` (recorded by the pre-bump 0.4.1-dev build) | `--dump` reads it, with the existing "recorded by build X; this is build Y" warning; `--at N --make-save` cuts a save (stamped 3.6.1) that plays to completion. **`--verify` FAILS** - see the finding. |

### Finding (not anticipated by the plan, not patched): `--replay --verify` fails on a pre-3.6.1 replay

The plan (section 2) says "Replays carry no rules stamp". Replay snapshots are full save texts and DO carry `RulesVersion`.
`ReplayVerifier` rebuilds snapshot N from snapshot N-1 plus the deltas and compares the save text, so on a replay recorded by a
3.6.0-stamped build it reports `FAIL snapshot ... differs from snapshot N-1 plus the deltas after it (the entries agree; the save
text does not)` on every snapshot after the first (4 failures on a 1,393-event replay). Proof it is only the stamp: replacing every
`OPR v3.6.0` (5 occurrences) with `OPR v3.6.1` in a scratch copy of the same replay makes `--verify` PASS, 0 failures. Scope:
`--verify` is a developer tool (`ReplayTool`; `ReplayVerifier` has no other caller); dump / events / stats / `--at --make-save`
and resuming work. Whether the GUI replay viewer plays a pre-bump replay cleanly was NOT checked (no GUI launched). A fix would
be small (the verifier ignores `RulesVersion`, or compares with the first snapshot's stamp) but it changes verifier semantics, so
it is left for the owner. Same effect will recur on every future stamp bump, which argues for fixing it. The release notes state
the symptom in one sentence.

## Decisions

- **D1 App version 0.4.2** per plan D8; no tag.
- **D2 (flag) Release-notes promise is minimal about re-forging.** The notice says "re-forge it"; there is no in-app action
  (#482 design fork option B, unbuilt, no number). The notes say: rebuild the list in the Army Forge (fresh share link or the
  bundled books), and that opening an old list in the Forge and saving keeps it on its old book (#441 F2). No feature promised.
- **D3 (flag) The agreement test lives in the app test project**, not the engine's: it reads superproject files, which a
  standalone submodule checkout does not have. It ignores (not fails) when the source tree is unreachable.
- **D4 EngineNotes.md "until #481" clauses corrected; no other doc citation changed.** Reasoning above. CLAUDE.md edits are
  version examples plus the plan pointer only.
- **D5 (flag) Release notes say "a few pre-built lists now sit a little outside their points bracket"** (#482's five), without
  naming them; the exact five are in #482 for the owner.
- **D6 Replay `--verify` stamp finding reported, not fixed** (brief: stop on unanticipated behaviour, do not patch semantics).

## 3.6.0 occurrence classification

Searched both repos (excluding `bin/obj`, the books and armies JSON, WorkItems history) for `3.6.0`, `3_6_0`, `v3.6.0`.

- **Changed (current stamp, must follow the ruleset):** `OprRulesVersion.cs` (`CurrentStamp` + 2 comments), `GameSaveFile.cs`
  comment, `LegacySaveNoticeTests` :41 / :53, `scripts/build-dist.sh` (default + example comments), `.github/workflows/release.yml`
  (env + comment), `LobbyForceOrgNoticeTests` default stamp, CLAUDE.md version examples.
- **Stay (3.6.0 as a deliberate input):** `LegacyArmyNoticeTests` (:34 no-notice case, :54-71 the patch line from 3.6.0),
  `LegacySaveNoticeTests` :96-98, `PatchArmyNoticeTests` and `ArmyReforgeTests` (3.6.0 -> 3.6.1 fixtures), `OprListImporterTests`
  :348 (`VersionMatches("3.6.0")`, prefix 3.6), `OprBookImporterTests` / `OprListImporterTests` / `AssaultImportCompileTests` /
  `PerModelToughGrantTests` / `ArmyForgeBookServiceTests` fixtures (`"versionString": "3.6.0"` in synthetic book JSON; :1117
  asserts the importer maps it to `OPR v3.6.0`), `LegacyArmyNotice.cs` / `OprRulesVersion.IsOlderPatch` doc examples.
- **Doc citations, true as written (the rule text is unchanged in 3.6.1):** ~60 "Core Rules v3.6.0" / "OPR 3.6.0" comments
  and test headers (engine and app, EngineNotes, ResolverGuide, `ForceOrgLimits`, `OprListImporter` "3.6 (OPR v3.6.0, 2026-10-29)",
  `OprBookImporter` #439 spell grammar), and the `*ShippedDataTests` that cite 3.6.0 text. Historical records: `docs/opr-3.6-upgrade-plan.md`,
  `docs/release-notes-v0.4.0.md`, the 3.6 WorkItems, the plan's "built on OPR 3.6.0" quote.
- **Data, not touched:** `armies/_DeleteMeHeroesTest`, `armies/3k High Elf Fleets`, `armies/GDF/2k - High Elf Fleets` (the owner's
  untracked 3.6.0 lists; they now raise the notice).

## Notes for #484

- GUI: one of the owner's 3.6.0 lists in a lobby shows one amber line and LAUNCH stays enabled; opening it in the Forge shows the
  same text in the amber status line (#482's last hand-verify box).
- Release: tag `v0.4.2` is the owner's; CI checks the tag against `<Version>` and the archive names carry `OPR_3_6_1`.
- Decide the replay `--verify` stamp finding above (and whether the GUI replay viewer opens a 0.4.1 replay).
- Option B (Forge "Update to the bundled book") would let the notice stop pointing at a CLI flag; needs a number.
- README: not edited. It mentions only "3.6", which stays true.
