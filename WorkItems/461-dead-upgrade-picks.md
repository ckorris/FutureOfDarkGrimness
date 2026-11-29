# 461 — Dead upgrade picks: a chosen Replace option with no target is silently dropped at 0 pts

**Status**: done
**Related**: #440 (catalog rebuild), #261 (quantity-prefixed replace targets), #383 (per-model sections), #218 (Replace All pricing)

## Goal

A pick that compiles to nothing is never silent. Two facets:

1. **Validation.** `ListValidator` flags a chosen option whose section applies 0 times (`ListCompiler.Applications`
   clamps a Replace to the targets actually present, so a missing target means no gains and no cost). Today the
   compiled unit just lacks the weapon and the total reads short, with no issue line - the Forge, the reforge
   report and the lobby all show a clean list. Severity to decide: Error (the list claims an upgrade it does not
   have) or Warning (it plays fine, just not as written). Recommendation: Error for a pick that can never apply
   on the unit, Warning for one consumed by another pick in the same unit (facet 2b below).
2. **Corpus audit.** A dev flag (or a `*ShippedDataTests` case) walks every bundled book and, with the compiler's
   own target matcher (not a string compare - targets are plural, quantity-prefixed and sometimes rules), reports
   every Replace section whose targets (a) are absent from the base loadout and gained by no option of that unit
   (dead on every loadout - an importer/OPR-data defect), or (b) exist only until another section's Replace All
   strips them (conditionally dead - legal data, needs facet 1 to tell the user). Fix (a) in `OprBookImporter`
   if the OPR data names the target wrongly (compare against the Army Forge share JSON), else record it as a
   data quirk per book.

"Done" = facet 1 tested on both shapes + the audit's (a) list at zero or each entry explained.

## Notes
- 2026-11-28 (later): owner asked for the Pathfinder Bikers correction. `OprDataCorrections` (engine, new) +
  the four Brothers books re-imported from the 2026-10-30 snapshots: the diff is the label and one target per
  book, nothing else. `--dead-upgrades`: Dead 12 -> 0; stripped pairs 2630 -> 2642 (the chain's three sections now
  die with "Replace all Heavy Rifles and Strikes", the same way every other Brother Bikers unit's do).
  `scripts/bake-books.sh` step 3b expects Dead 0. Tests: engine `OprDataCorrectionsTests` (3), app
  `DeadUpgradePicksShippedDataTests` re-pinned (none dead; the four books carry the corrected section).

- 2026-11-28: built, both facets.
  - **Most of facet 1's plumbing already existed.** #438 D3 (2026-11-01, the same day this was filed) made the
    compiler name every Replace it could not land (`UnappliedReplace`, parked through the #323 retry). It was shown
    only in the share-link import reconciliation; `ListValidator` never read it, so a hand-built or reopened list
    stayed clean. The validator now compiles each row with the collector and turns every entry into an issue on
    that row: Error "...not applied (needs 1 more Hand Weapon). No loadout of this unit has it - remove the pick."
    or Warning "...It costs 0 pts and changes nothing."
  - **"Can never apply" is asked of the compiler** (`DeadUpgradePicks.Reach`, engine): Base / WithOtherPicks /
    Never, by compiling candidate loadouts - the section alone, then every combination of the options that can
    put one of its targets on the unit (transitively: what a feeding swap replaces is wanted in turn), each taken
    once and, for a stepper, at its maximum. Cached per book instance (the Forge validates every frame).
  - **Audit:** `--dead-upgrades <booksDir> [--stripped]`, also run by `scripts/bake-books.sh` step 3b, and pinned
    by `DeadUpgradePicksShippedDataTests` over all 88 books. Result on the shipped 3.6.0 corpus:
    - (a) dead on every loadout: **12 sections, all one shape** - the Pathfinder Bikers sergeant chain ("Replace
      one Heavy Rifle and Hand Weapon", and the "Replace Sgt. Heavy Pistol" / "Replace Sgt. Hand Weapon" sections
      behind it) in Battle, Blood, Dark and Wolf Brothers. **OPR's own data**: the 2026-10-30 Army Forge snapshot
      of Battle Brothers carries the same targets and options, so nothing to fix in `OprBookImporter`. Recorded
      as a data quirk; a pick there is now an Error. (Prime/Knight/Custodian Brothers, which the filing note said
      to check first, do not carry the unit's dead chain - the audit is clean on them.)
    - A 13th, **a real matcher defect, fixed**: AoF Ghostly Undead Banshees, "Replace all Banshee Cries" against a
      weapon named "Banshee Cry". `ListCompiler.TargetMatches` knew "-s" and "-es" (#324) but not "-y" -> "-ies",
      so the 30-pt Haunting Howl swap compiled to no weapon at 0 pts. It hid behind two things: #324's
      every-target-is-holdable assertion walks the GDF books only, and #438 D3's census counted it among the
      841 sections "fed by another section" (now 840). The assertion now also runs over all 88 books.
    - (b) stripped by another single pick: 2630 (section, pick) pairs, HDF Combat Bikers' "Replace one Battle
      Rifle and Strike" under each "Replace all Battle Rifles and Strikes" option among them. Legal data; the
      Warning is what tells the player. Pinned as a census count.
  - No shipped list carries a dead pick: `--reforge armies --dry-run` reports no "not applied" line on the 35 files.
  - Verified: engine 4635 passed / 1 skipped, app 4212 passed, build 0 warnings 0 errors, headless smoke exit 0.
    Not hand-checked in the GUI: the Forge prints validator issues through its existing list, no new UI.

- 2026-11-01: found while hand-curating the shipped `armies/` lists (#440 follow-up, this session).
  - **Confirmed dead on every loadout:** Battle Brothers `Pathfinder Bikers`, section "Replace one Heavy Rifle
    and Hand Weapon" -> "Sgt. Heavy Pistol, Sgt. Hand Weapon" (5 pts). The base loadout is Assault Grenade
    Launcher + Hand Weapon; every Replace All option that adds a Heavy Rifle also turns Hand Weapon into Strike,
    and the one that keeps Hand Weapon has no Heavy Rifle. So the combined target is never satisfiable, the
    compiler applies it 0 times, charges 0, and the two "Replace Sgt. ..." sections behind it are unreachable
    too. The Blood/Prime/Knight/Custodian Brothers books clone this unit - check them first in the audit.
  - **Confirmed conditionally dead:** Human Defense Force `Combat Bikers`: "Replace one Battle Rifle and Strike"
    -> "Anti-Tank Lance" (15 pts) after the Replace All "Pistol, Heavy Lance" pick has already removed every
    Battle Rifle and Strike. The list compiled 15 pts short with no issue line; the curated list drops the pick.
  - A quick string-level scan of all 90 books over-reports (733 "dead" sections, most of them plural/quantity
    mismatches the real matcher handles), which is exactly why the audit must go through `ListCompiler`.

## Decisions

- **Severity as recommended:** Error when no loadout of the unit can hold the target, Warning when another pick
  took it or a stepper landed only in part. An Error reddens the row in the Forge and nothing more - saving and
  launching are not gated on list issues. One knock-on: `--reforge` rejects a label-translated pick set that
  carries per-unit Errors, so a translation containing a never-legal pick now falls through to the nearest fit.
- **Search, not a per-target test.** The filing note defined (a) as "targets absent from the base loadout and
  gained by no option". The Pathfinder Bikers case fails that definition - both of its targets exist on the unit,
  just never on the same loadout - so reachability compiles whole loadouts instead.
- **When the search is too big it answers "reachable".** Past 4096 candidate loadouts `Reach` returns
  WithOtherPicks: a wrong Error is worse than a missed one. No bundled unit comes near the limit.
- **The Pathfinder Bikers data is corrected at import (owner, 2026-11-28; reverses "left as OPR publishes it").**
  Engine `OprDataCorrections`, applied by `OprBookImporter` so a re-bake keeps it, and it only fires while the
  section still reads as published. The bikers' sergeant swap becomes "Replace one Heavy Rifle and Strike".
  **Not the "Heavy Pistol and Hand Weapon" first proposed to the owner:** the section (`KdpDRSHe`) turned out to be
  the foot Pathfinders' package (base Heavy Rifle + Hand Weapon, where it works) hung on the bikers, who carry a
  bought Heavy Rifle with a Strike; and 10 other units (Havoc Bikers, Havoc Brothers, Storm Troopers, the
  Disciples' copies) word the identical swap - same gains, same 5 pts - as "Replace one Heavy Rifle and Strike",
  while every "Heavy Pistol and Hand Weapon -> Sgt." swap of those gains in the corpus costs 0. The foot unit's
  copy is untouched. Our four books now disagree with Army Forge on this one section, on purpose.
- **The HDF Combat Bikers case is arguably ours, not the player's:** in Army Forge one model can take the
  Anti-Tank Lance while the rest take the Replace All. That is #324's deferred multi-target all-swap yield (88
  corpus pairs); until it is built the Warning says the pick did nothing.

## Outcome

Closed 2026-11-28. A Replace pick that compiles to nothing is an issue line on its unit (Error if it can never
land there, Warning otherwise); `--dead-upgrades` audits the books through the compiler and the corpus is pinned
at zero dead sections (the 12 it found, the Pathfinder Bikers sergeant chain, are corrected at import - see Decisions); the "-ies" plural defect the audit found (AoF Banshees) is fixed.
Deferred, unchanged: #324's multi-target all-swap yield, which would turn some of the Warnings into picks that land.
