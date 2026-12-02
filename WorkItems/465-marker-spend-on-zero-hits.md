# 465 — Spendable markers offered on an attack that scored no hits

**Status**: done
**Related**: #100 (#14b marker family), #434 (3.6 Tag tokens), #470 (spent markers should cover the whole attack)

## Goal

The "Spending Target Markers" / "Spending a Tag Token" prompt only appears when the attack has hits for the
defender to block. An attack with zero hits leaves the markers on the target for a later attack.

## Evidence (Chris's 2026-11-04 game, v0.4.1)

Replay `replay-20261105-003847-High-Elf-Fleets-vs-Lightning-Ladies.fdgreplay` (host `Replays/` folder; High
Elf Fleets (Chris) vs Blessed Sisters "Lightning Ladies" (Strategist)). Step #282: Retributors' Piercing
Spotter placed an AP marker on Biker Sisters. Step #284: Retributors, already Fatigued, charged and rolled
0/3 hits (they needed unmodified 6s). Step #285 still asked Chris "Spend 0 markers / Spend 1 marker(s)".
Spending would have used up the marker for nothing.

## Notes

- 2026-11-04: fixed in `DetermineSaveRollsNeededStage`. The AP-side `TargetMarkerSpend.ConsumeNet` is skipped
  when no `SuccessfulHitInfo` group has a hit. The same call handles 3.6 Tag tokens (`AskSpendOne`), so they
  are covered too. Pins: `TargetBonusMarkerTests.SaveStage_ZeroHits_DoesNotOfferSpendableMarkers_AndKeepsThem`
  plus `SaveStage_WithHits_StillOffersSpendableMarkers`. The existing `RunSaveStage` fixture had been running
  with an all-zero hit histogram, so it was really a zero-hit attack; it now carries one real hit.

## Decisions

- **Hit-side markers (Precision Spotter / Tag, +1 to hit) are left alone.** They are claimed before the hit
  roll, when nothing yet says the attack will whiff. The fatigued-melee skip that #100 already added there is
  the only "no point spending" case knowable in advance.
- **Comparable cases looked at but not changed:**
  - A defender's one-shot "+X to Defense" grant is still consumed by `GrantedRollModifiers.ConsumeNet(Save)`
    in the same stage when an attack scores zero hits. Whether "next time it is attacked" is used up by an
    attack that misses completely depends on how the spell is worded. That is a rules question for Chris, so
    it is not changed silently here.
  - One-shot attacker grants spent at hit-roll-complete (for example Holy Rage's Piercing Marksman) go through
    the rule evaluator's `SpendGrants`, which runs whenever the rule's hook fires. #470 covers the related
    per-weapon versus per-attack question.

## Outcome

Shipped 2026-11-04: the AP marker / Tag token spend prompt no longer appears when an attack has zero hits, and
the markers stay on the target. Two engine pins. The defender one-shot-grant case is left for Chris's ruling
(see Decisions).
