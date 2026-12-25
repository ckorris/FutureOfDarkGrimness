# 494 — Cast-assist prompt does not show what is already committed to the roll

**Status**: todo
**Related**: #191 (2026-12-25 cast-assist fix), #103 (cast assist)

## Goal
When a player is asked to spend tokens on another caster's spell, the GUI and CLI prompts show the roll as it
stands (for example "currently 3+: boost +1, earlier assists +1") so a person can stop at the 2+ floor, as the bot
now does.

## Notes (newest first)
- 2026-12-25: Filed. `CastAssistRequest.PriorModifier` now carries the caster's own boost, a relay's bonus and
  earlier assisters' tokens (filled by `CastSpellStage.CollectCastAssist`); only `TacticianCastAssistResolver`
  reads it. The caster's passive and granted modifiers are not in it (read them from the unit, as
  `SpellValuation.CastThreshold` does). Friendly assisters are asked before enemy ones, so a friendly prompt cannot
  show enemy hindrance. Game text is ASCII-only.

## Decisions

## Outcome
