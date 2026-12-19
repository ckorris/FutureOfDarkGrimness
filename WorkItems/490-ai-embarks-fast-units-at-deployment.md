# 490 — AI embarks a unit into a transport at deployment when riding gains it nothing

**Status**: todo
**Related**: #191 (ledger note 2026-12-19), #035 / #096 / #097 (transports)

## Goal
The AI's deployment-time embark choice weighs what the passenger gains. Done = a unit that is as fast as or faster
than the transport (or Flying, Scout, Ambush-capable) deploys on foot unless embarking buys protection it needs,
with a test on the deployment resolver's choice.

## Notes
- 2026-12-19: Filed. In Chris's 3k game the Strategist embarked Vulturedactyls (3 models, fast flyers, melee only)
  in the Triceratops at deployment (replay step 28, `Deploying Vulturedactyls: Embark into Triceratops`). The
  Triceratops then wandered sideways; the Vulturedactyls disembarked behind the line at the end of round 1, moved
  once in round 2 and were charged and wiped in round 3 without attacking.
- Replay: `replay-20261208-155901-Knight-Brothers-vs-Saurian-Starhosts.fdgreplay` (Chris has it; ask for it or
  build a two-unit scenario - a save cut before step 27 reproduces the choice).
- Start at the AI's deployment selection resolver (`AiSelectionResolver` / the Tactician deployment path,
  `DeploymentMatchup.cs`); find what decides "Embark into X" and record it here before changing it.

## Decisions

## Outcome
