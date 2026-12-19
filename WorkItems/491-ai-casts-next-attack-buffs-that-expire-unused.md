# 491 — AI casts "next attack" buffs on units that will not attack, and marks targets nobody can exploit

**Status**: todo
**Related**: #191 (ledger note 2026-12-19), `Ai/Tactician/SpellValuation.cs`, #377

## Goal
Spell valuation prices a one-shot buff or mark by whether it will be used. Done = a "next time" grant is worth
little on a unit with no attack available this round (no ranged weapon in range, no charge in reach), a mark such
as Toxin Mist is worth little on a target no friendly can hit well, and holding tokens is preferred when nothing
is worth casting; tests on `SpellValuation` pin each case.

## Notes
- 2026-12-19: Filed. In Chris's 3k game, round 1, activation 4 (replay steps 74-81), the Strategist's Saurian
  Warriors caster spent all 4 tokens: Celestial Roar (3 tokens, Enhanced Primal "next time") on itself (no target
  in range), Saurian Guardians (melee only, no charge possible in round 1) and the Ankylosaurus; then Toxin Mist
  (Bane for the next friendly attacker) on the Knight Light Gunship, an Aircraft the only shooter in range hit on
  5+. The Ankylosaurus' grant was spent on that missed shot.
- Repro: `Scenarios/488-ai-candidates-round1.fdgsave` is the position at the start of that activation
  (`--headless --scenario ... --all-ai` plays it on).
- First establish from the rules data whether these grants last past the round; if they persist until used, the
  round-1 cast on the Guardians is less wrong than it looks, and the item narrows to the Aircraft mark and to
  target choice. Record the finding before changing weights.

## Decisions

## Outcome
