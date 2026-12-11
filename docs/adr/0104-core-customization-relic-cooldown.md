# 0104. A relic power's cooldown is its row times the relic cooldown gem factor

Status: Accepted

## Context

Game data (build 26320967): `GA_RelicPower_PartyMoveSpeedBuff`, `GA_RelicPower_Portal` and `GA_RelicPower_HealthPotion`
each have `CooldownEffectBaseClass` `GE_Shared_Cooldown_RelicScale`. Its duration is the relic cooldown gem factor alone.
Revive, Major Dispel, Chickenize! and Major Invisibility (relic powers 258, 254, 433 and 434) have the same class (build
27271866).
Haste, Cooldown Recovery and ability cooldown reduction leave a relic cooldown unchanged.

`GMMC_GemAugmentation.CalculateBaseMagnitude` gives 1 - Blessing of the Artisan's `CooldownReduction` (Diamond slot 5:
offset 810 with the Small effect, row `GemBonus.RelicCooldownReductionBonus.Small.CooldownReductionPercentage`; offset 1130
with the Medium one, row `GemBonus.RelicCooldownReductionBonus.Medium.CooldownReductionPercentage`), else 1. Its query
(`CrGetAllActiveEffectsForQuery`, 0x14521FDC0) runs over every character in the process.

`DT_GemDefinitions` row Diamond: node 5 at `RequiredGemPower` 450 grants `GE_GemBonus_RelicCooldownReductionBonusSmall`,
and node 10 at 1500 grants `GE_GemBonus_RelicCooldownReductionBonusMedium`. Neither effect has a
`TargetTagRequirementsGameplayEffectComponent`, so both apply to Mara. Their `Character.PrimaryAttribute.Strength`
requirement is in the deprecated `ApplicationTagRequirements` field (definition +0x4B0). Only the constructor 0x144A63AB0
and the destructor 0x144A65000 read that field.

## Decision

- The `Ability` constructor sets `IgnoresCooldownRecovery` for every `AbilityCategory.Relic` ability.
- `RelicPower.TriggerCooldown` multiplies the cooldown by 1 - the `CooldownReduction` of the hero's own Diamond slot 5
  node, at the gem power of the cast.
- `Diamond.BindNode` binds slot 5, Blessing of the Artisan, with no effect on the hero. `RelicPower.TriggerCooldown`
  reads the node.
- `Revive`, `MajorDispel`, `Chickenize` and `MajorInvisibility` are `RelicPower` classes.

## Code

- `src/FellowshipSim.Core/Customization/CommonAbilities/RelicPower.cs`: `RelicPower.RelicPower`,
  `RelicPower.TriggerCooldown`
- `src/FellowshipSim.Core/Customization/Gems/Diamond.cs`: `Diamond.BindNode`
