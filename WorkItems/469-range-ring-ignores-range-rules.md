# 469 — Weapon-range ring draws raw weapon range, ignoring Highborn / Enhanced Highborn (and every range rule)

**Status**: todo
**Related**: #433 (Enhanced family), #442 (AI/calculator parity), tactical overlay

## Goal

The teal weapon-range ring around a unit shows the same effective range the engine uses for targeting, with
range-modifying rules applied. These include native rules (Highborn) and grants such as a joined hero's aura
(Enhanced Highborn). The ring and the green fire lines never disagree.

## Evidence (Chris's 2026-11-04 game, v0.4.1)

Replay `replay-20261105-003847-High-Elf-Fleets-vs-Lightning-Ladies.fdgreplay`, start of R2 (#100-#107). The
11-model Shifters squad (joined Elven Noble hero) shot the Assault Walker. Chris: the green targeting lines
gave the full effective range, but the teal ring was much smaller, "like 9"".

- All Shifters weapons are 9" base range.
- Highborn gives +4" shooting. Enhanced Highborn (GdfRuleSupplement) gives another +4".
- For this squad the log shows both firing on every shot: "Shifters' Highborn changed shooting range by +4""
  and "Shifters' Enhanced Highborn changed shooting range by +4"". So the true range was **17"** (Chris read
  about 13" off the lines, by eye).
- The hero-less 4- and 5-model Shifters squads logged only Highborn (13").
- Enhanced Highborn is not a native rule on the unit. It is a `RuleGrant` token
  (`RuleName: Enhanced Highborn, Lifetime: Aura`) on the unit, from the hero.

## Notes

- 2026-11-04: filed. Code context: the ring is the tactical overlay's opportunity field.
  - `FdgRaylib/Rendering/TacticalOverlay/TacticalOverlayController.cs` `RebuildGhostField` (~:370-402): with no
    pinned target each band is the raw `w.RangeInches`. Only a focused pin swaps in `EffectiveRange(req, ...)`,
    which reads `req.WeaponRangeOverrides`. Hover-anchored builds pass `req == null` and always use raw range.
  - The green lines and the shoot panel use engine-computed ranges: `DefinePathStage.cs` (~:215-235) builds
    `WeaponRangeOverride`s per enemy from `RangeRuleQueries.EffectiveRange`, and `ChooseRangedAttackStage`
    does the same. That evaluator path sees native rules and grant tokens.
  - So the ring is not just missing the Enhanced grant: it applies no range rules at all, and was off by 4" for
    the hero-less squads too.
  - `RulesProbe.ThreatReach` also uses raw ranges for enemies, by design (the client has no evaluator).

## Decisions

- Proposed fix: the engine adds a target-independent effective range per weapon to `DefineMovementPathRequest`
  (and to whatever feeds the hover/activation ring). The field uses it when nothing is pinned, and per-target
  modifiers stay with the pins. Check enemy threat rings too: they could take the same per-weapon value if the
  host sends it.
