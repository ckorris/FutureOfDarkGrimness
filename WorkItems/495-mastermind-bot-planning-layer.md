# 495 — "Mastermind" bot: a planning layer above the Strategist

**Status**: todo (design fork needed before any build)
**Related**: #191 (plan layer sweep 1, 2026-12-24; review 2026-12-25), #493, `docs/ai-agent-plan.md`

## Goal
A bot tier above the Strategist that plans across activations. Done = a signed-off design, built, and >= 55% against
the Strategist on the `docs/ai-agent-plan.md` gate. Chris (2026-12-25): planning and triggers are saved for this
bot; neither goes into the current one.

## Notes (newest first)
- 2026-12-25: Filed. What exists:
  - Plan layer, built and off by default (`Ai/Tactician/UnitJobs.cs`, `Search/JobProgressEvaluator.cs`,
    `UctOptions.Plan`, `bench --plan P[,F[,L]]`). Sweep 1 lost in every arm: 44.9 / 43.2 / 42.4 / 37.3% +- 2.8.
    It was a per-unit bonus toward the nearest marker, not a plan: no timing, no commitment, no coordination. It
    rushed units onto markers in round 2 and paid units to stand on unthreatened markers.
  - Triggers ("a plain opportunity or threat is recognised, not weighed" - Chris): none built. The audit lines in
    `Ai/Tactician/PlainCases.cs` (`AuditLastRound`, `AuditStalls`) are the measuring side only.
  - Evidence for what is missing: in six lopsided losses units went in one at a time and died by round 2; at
    iters:128 a unit's opened options differ by under 0.03 in value, so play follows the prior.
  - First idea to try: plan WHEN to commit (hold and shoot / go now / go with the group), not where to go.
    Example position: `Scenarios/493-retributors-rush-not-shoot.fdgsave`.
  - Chris's own replays of this kind of mistake are still wanted (an objective given up a few activations later).

## Decisions

## Outcome
