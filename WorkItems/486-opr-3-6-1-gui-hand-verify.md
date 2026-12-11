# 486 - PRIORITY: hand-verify the OPR 3.6.1 upgrade in the GUI (blocks the v0.4.2 tag)

**Status**: todo - **owner's task, top priority**. Nothing else in the 3.6.1 upgrade is waiting on anyone but Chris.
**Related**: #476-#485 (the upgrade), checklist and decisions in `WorkItems/484-opr-3-6-1-verification.md`, plan
`docs/opr-3.6.1-upgrade-plan.md`, release notes `docs/release-notes-v0.4.2.md`.

## Read this first (written for a cold start on another computer)

The game was upgraded from OnePageRules 3.6.0 to 3.6.1 between 2026-11-28 and 2026-11-29 (work items #476-#485). All of
it was built and tested by automated tests and headless (no-window) games. **Nobody has looked at it in the actual game
window.** The parts that can only be judged by eye - labels, overlays, dialogs, the Army Forge - are unverified. This
item is that check. Until it is done, do not tag `v0.4.2`.

Where the work lives: branch **`feature/opr-3.6.1`**, in BOTH repositories (the main repo and the `FutureOfDarkGrimness`
engine submodule). The branch already contains everything on `master` as of 2026-12-01, so `master` can fast-forward to
it. See "Notes" below for whether it has been merged to `master` yet.

## Goal

Chris walks the GUI checklist once, records what fails, rules on the open decisions, and then either tags `v0.4.2` or
reopens the item that failed. Done = every checklist line ticked or turned into a follow-up, and #476-#485 closed.

## Getting set up on a fresh clone

```bash
git clone --recurse-submodules <repo url>          # or: git submodule update --init  in an existing clone
cd fdg-raylib
git checkout feature/opr-3.6.1                      # skip if already merged to master (see Notes)
git submodule update --init                         # puts the engine on the matching commit
# commit hooks are per-clone (CLAUDE.md "Git Conventions"):
ln -sf ../../scripts/hooks/commit-msg .git/hooks/commit-msg
ln -sf ../../../../scripts/hooks/commit-msg .git/modules/FutureOfDarkGrimness/hooks/commit-msg
dotnet build
dotnet test FutureOfDarkGrimness/FutureOfDarkGrimness.csproj     # expect 4993 passed, 1 skipped (2026-12-11)
dotnet test FdgRaylib.Tests                                      # expect 4304 passed
./FdgRaylib/bin/Debug/net8.0/FdgRaylib                           # the game window
```

Not in the repo, so not on the other computer unless copied by hand: the copyrighted OPR snapshots under
`~/Projects/GDF Armies/` (only needed to re-bake books, not for this check), and any untracked saves or armies from the
first computer. A 3.6.0-era army is needed for one checklist line; any `.fdgarmy` saved before 2026-11-29 will do.

## What to do

1. **Walk the checklist**: section "GUI hand-verify checklist (owner, one sitting)" in
   `WorkItems/484-opr-3-6-1-verification.md`. It is grouped by screen (Army Forge, lobby, shooting, charging and melee,
   movement / spells / Immobile, Combat Calculator, replay viewer, networked) and each line says what to do and what
   should happen. It includes one thing no agent could do: importing a fresh 3.6.1 Army Forge share link.
2. **The things most worth a careful look**, because they are new on screen:
   - "closest valid target" labels: the shoot hover label, the melee defender picker and its confirm card (check a long
     note does not overlap the Charge! button), and "N can charge - closest" on the movement overlay;
   - a unit losing a defensive bonus after it moves, and after a FREE extra move (ruled 2026-11-28: free moves count);
   - an Immobile unit (Drop Pod) refusing Mind Control's forced move, and not piling in;
   - the Combat Calculator's two ticks ("Target is the closest valid target", "Defender moved this round");
   - the four new heroes in the Forge (Zashya, Ivranik, Vlasmyir, Duke Razvran) and Combat Possession being castable;
   - the amber line on a 3.6.0 army in the lobby and the Forge: "Army 'X' was built on OPR v3.6.0; it keeps the army
     rules and points of that version" - and that the army still launches.
3. **Rule on the open decisions**: section "Open owner decisions" in the same file. None blocks the tag. Already
   decided: the three over-limit lists were trimmed (item 2), no in-app re-forge button (item 5).
4. **If something fails**: note it under "Notes" here with the checklist line, and reopen the item that line names.
5. **When it all passes**: tag and release per CLAUDE.md "Cutting a release" (`git tag v0.4.2 && git push --tags`, paste
   `docs/release-notes-v0.4.2.md` as the release body), then close #476-#486 and move them to `WorkItems/Archive.md`.

## Notes (newest first)

- 2026-12-11: Filed. State at filing: `feature/opr-3.6.1` is pushed and equals origin in both repos (main repo
  `f73c6d6` before this commit, engine `8a6646aa`); it contains all of `origin/master` (`0f6c3e6`, engine `461b4257`).
  Re-checked on this tree: build 0 errors, engine suite 4993 passed / 1 skipped, app suite 4304 passed, rule coverage
  Dead 0, headless game plays and its replay verifies. Not yet merged to `master`; not tagged.

## Outcome

(open)
