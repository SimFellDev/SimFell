# 0108. Rejuvenate, Restore Mana and Revive restore a fixed share of the maximum

Status: Accepted

## Context

Rejuvenate is ability 189, a relic ability. It heals the caster for a share of maximum health with no spread. It is
instant, with no global cooldown, and a 120 s cooldown (row `RelicPower.HealthPotion.Cooldown`) times the relic cooldown
gem factor. The share is 0.4 (row `RelicPower.HealthPotion.MaxHealthFraction`). Game data (build 26320967).

Restore Mana is ability 188, a relic ability: the Mana Potion charm's relic power 255. It restores a share of maximum Mana:
effect 159, Mana Additive 0.4 of MaxMana (row `RelicPower.ManaPotion.MaxManaFraction`). The tooltip's 30% is older than
the row. It is instant, with no global cooldown ("Can be used during Global Cooldown"), and a 120 s cooldown times the
relic cooldown gem factor. Game data (build 26320967). Combat logs: the 50 casts of the 24 Vigour slices each raise Mana by
576 of 1440 (`data/research/tank-healer/wp15-vigour/scripts/mana.cs`).

Revive brings a dead ally back at a share of max health: effect 162, Health Override of the target's MaxHealth, row
`RelicPower.CastedSingleTargetRevive.ReviveHealthFrac`. Combat logs: the share is 0.4000 at the target's next event after
each of the 73 resurrect events in data/fights (1cAfr4DvZKzMqV76 fight 10, 10706 of 26765; 1p7AXmHfwV9CYMxR fight 30,
9726 of 24317).

## Decision

- `Rejuvenate.MaxHealthFraction` (0.4) holds the row's value. `Rejuvenate.Execute` heals the caster through
  `Ability.HealHealthShare`. The ability sets `IgnoresGcd`.
- `RestoreMana.MaxManaFraction` (0.4) holds the row's value. `RestoreMana.Execute` gains that share of the caster's
  maximum Mana. `RestoreMana.CanCast` needs a hero with Mana. The ability sets `IgnoresGcd`.
- `Revive.HealthShare` (0.4) is the share of max health `SimulationContext.Revive` gives the revived ally.

## Code

- `src/FellowshipSim.Core/Customization/CommonAbilities/Rejuvenate.cs`: `Rejuvenate.MaxHealthFraction`,
  `Rejuvenate.Execute`
- `src/FellowshipSim.Core/Customization/CommonAbilities/RestoreMana.cs`: `RestoreMana.MaxManaFraction`,
  `RestoreMana.CanCast`, `RestoreMana.Execute`
- `src/FellowshipSim.Core/Customization/CommonAbilities/Revive.cs`: `Revive.HealthShare`, `Revive.Execute`
