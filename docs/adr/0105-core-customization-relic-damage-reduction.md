# 0105. Obsidian Skin and Sanctuary take their values from the codex records

Status: Accepted

## Context

Obsidian Skin is ability 1952, a relic ability: "Grants 30% Damage Reduction to yourself for 9 seconds. Can be used during
Global Cooldown." The codex records of ability 1952 and effect 2715 (build 26320967) give: ability 1952 field `cooldown`
60; effect 2715 "Obsidian Skin" field `duration` 9 and modifier IncomingDamageMultiplier MultiplyCompound `value` 0.7.
Effect 2715 ends at the hero's death (effect tag `EffectLogic.RemoveOnDeath`).

Sanctuary is ability 186, a relic ability: "Grants 15% Damage Reduction to yourself and nearby allies for 15 seconds. Can
be used during Global Cooldown." The codex records of ability 186 and effect 157 (build 26320967) give: ability 186 field
`cooldown` 180; effect 157 "Sanctuary" field `duration` 15 and modifier IncomingDamageMultiplier MultiplyCompound `value`
0.85. The ability's range is 4000, and the party stands inside it. Effect 157 ends at a member's death (effect tag
`EffectLogic.RemoveOnDeath`).

## Decision

- `ObsidianSkin.CooldownSeconds` (60), `ObsidianSkin.BuffSeconds` (9) and `ObsidianSkin.IncomingDamageMultiplier` (0.7)
  hold the codex values. `ObsidianSkin.Execute` applies `ObsidianSkin.Buff` to the caster.
- `Sanctuary.CooldownSeconds` (180), `Sanctuary.BuffSeconds` (15) and `Sanctuary.IncomingDamageMultiplier` (0.85) hold the
  codex values. `Sanctuary.Execute` applies `Sanctuary.Buff` to every living member of the party.

## Code

- `src/FellowshipSim.Core/Customization/CommonAbilities/ObsidianSkin.cs`: `ObsidianSkin.CooldownSeconds`,
  `ObsidianSkin.BuffSeconds`, `ObsidianSkin.IncomingDamageMultiplier`, `ObsidianSkin.Buff`, `ObsidianSkin.Execute`
- `src/FellowshipSim.Core/Customization/CommonAbilities/Sanctuary.cs`: `Sanctuary.CooldownSeconds`,
  `Sanctuary.BuffSeconds`, `Sanctuary.IncomingDamageMultiplier`, `Sanctuary.Buff`, `Sanctuary.Execute`
