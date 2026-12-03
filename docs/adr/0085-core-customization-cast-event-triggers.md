# 0085. Weapon ability aspects trigger on the cast event the game uses

Status: Accepted

## Context

`Hero.OnCastResolving` is a cast's completion and comes before any of the cast's hits. `Hero.OnCastCompleted` comes
after an instant weapon ability's hits.

Martial Initiative is aspect 51: "Your Weapon Ability grants you increased Main Stat and Damage Reduction for a duration
equal to a percentage by rank of your Weapon Ability's default cooldown." The trait
`GA_Trait_Passive_WeaponDamageReductionPrimaryStatIncrease` (ability 1502) applies its buff in
`WaitForAbilityCommit(AbilityType.Weapon)`. Twilight Skybolt's graph commits (ubergraph 910) before it makes its damage or
heal spec (295). The spec snapshots the Main Stat. Combat logs, the 26 Sylvie slices of patch 0.5.1.0: the cast, the
`applybuff` of 1002174 and the Twilight Skybolt hit share a millisecond (3nm4cBv9ACQw7THd fight 7 at 237.803). With the
buff given after the hit, the hits with no buff up before the cast read 1.05 to 1.14 of the engine's.

Visions of Grandeur is aspect 47: "Your Weapon Ability's Cooldown is reduced by a percentage by rank when you activate
your Spirit Ability" (a fraction of its default cooldown), and "Your Weapon Ability generates Spirit Points multiplied by
a value equal to your Weapon Ability's default cooldown, divided by a constant".

## Decision

- `BraveMachinations.Bind` arms one cooldown reduction at each completed weapon ability cast (`OnCastResolving`), and the
  weapon ability's first crit after it takes the reduction.
- `MartialInitiative.Bind` applies `MartialInitiative.Buff` in `OnCastResolving` of the weapon ability, before the
  ability's own hit or heal. The duration is the rank's fraction of the weapon ability's cooldown.
- `VisionsOfGrandeur.Bind` gives `SpiritPointsPer30sOfCooldown` x the weapon ability's cooldown / 30 Spirit Points at
  each weapon ability cast, and reduces the weapon ability's cooldown by the rank's fraction of its default cooldown at
  each Spirit ability cast.

## Code

- `src/FellowshipSim.Core/Customization/Aspects/BraveMachinations.cs`: `BraveMachinations.Bind`
- `src/FellowshipSim.Core/Customization/Aspects/MartialInitiative.cs`: `MartialInitiative.Bind`, `MartialInitiative.Buff`
- `src/FellowshipSim.Core/Customization/Aspects/VisionsOfGrandeur.cs`: `VisionsOfGrandeur.Bind`,
  `VisionsOfGrandeur.SpiritPointsPer30sOfCooldown`
