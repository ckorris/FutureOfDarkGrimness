# 490 — AI embarks a unit into a transport at deployment when riding gains it nothing

**Status**: done 2026-12-25 - on `master`; decisions below approved by Chris 2026-12-25
**Related**: #191 (ledger note 2026-12-19), #035 / #096 / #097 (transports)

## Goal
The AI's deployment-time embark choice weighs what the passenger gains. Done = a unit that is as fast as or faster
than the transport (or Flying, Scout, Ambush-capable) deploys on foot unless embarking buys protection it needs,
with a test on the deployment resolver's choice.

## Notes
- 2026-12-25: Fixed. What decided "Embark into X": nothing weighed it. Both AI layers answered the deploy-time
  embark prompt with an unconditional accept (#191 A5-10) - `AiSelectionResolver` took the first offer,
  `TacticianUnitSelectionResolver` the tightest-fitting one - and the prompt did not even carry the deploying
  unit (only its name inside the instruction text), so there was nothing to weigh it with.
  Change (engine): `SelectionRequest.Subject` (optional; the embark prompt sets it to the deploying unit) and
  `Ai/DeployEmbarkPolicy.GainsFromRide`, which both resolvers now filter the offers through; no offer left =
  the null "Deploy Normally" reply. Tests: `TacticianDeployEmbarkTests` (fast flyer through the real stage;
  Fast / Flying / Ambush / Scout each decline on both layers; same-speed and slower-than-transport still ride;
  reserve transport still taken; mixed offers). Engine suite 5037 green, headless smoke exit 0.
  Real-army check: `armies/GDF/3k - Saurian Starhosts.fdgarmy` headless, both profiles - Saurian Warriors and
  Guardians still ride the Triceratops, Vulturedactyls deploy on the table. (The replay itself cannot be cut
  before step 54 - deployment steps are not resumable - so the check was a fresh game with the same army.)
- 2026-12-19: Filed. In Chris's 3k game the Strategist embarked Vulturedactyls (3 models, fast flyers, melee only)
  in the Triceratops at deployment (replay step 28, `Deploying Vulturedactyls: Embark into Triceratops`). The
  Triceratops then wandered sideways; the Vulturedactyls disembarked behind the line at the end of round 1, moved
  once in round 2 and were charged and wiped in round 3 without attacking.
- Replay: `replay-20261208-155901-Knight-Brothers-vs-Saurian-Starhosts.fdgreplay` (Chris has it; ask for it or
  build a two-unit scenario - a save cut before step 27 reproduces the choice).
- Start at the AI's deployment selection resolver (`AiSelectionResolver` / the Tactician deployment path,
  `DeploymentMatchup.cs`); find what decides "Embark into X" and record it here before changing it.

## Decisions
- 2026-12-25 (Claude; approved by Chris the same day): **equal speed still rides.** The goal says "as fast as or faster ...
  unless embarking buys protection it needs". Most infantry is exactly as fast as a plain transport (12" rush
  both), so reading "as fast as" strictly would stop nearly all deploy-time embarking and undo A5-10. The rule
  shipped: on foot when STRICTLY faster than the transport, or Flying, or Scout / Ambush-capable; at equal
  speed the ride stands, the hull's protection being the gain. No finer "does it need protection" test exists
  yet (e.g. a same-speed long-range shooter that would rather stand and shoot) - not built, say so if wanted.
- 2026-12-25: a transport held in reserve (Ambush) is always worth boarding, even for a fast unit - it
  delivers the cargo wherever it lands.
- 2026-12-25: applies to every AI profile (solo bot included), not only the Strategist/Tactician.

## Outcome
The AI no longer loads a unit into a transport that would only slow it down at deployment: fast flyers (the
Vulturedactyls case), anything faster than the transport, and Scout / Ambush units deploy on the table.
