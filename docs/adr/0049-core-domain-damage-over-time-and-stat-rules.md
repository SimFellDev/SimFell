# 0049. Main Stat, target multipliers and damage over time follow the game's rules

Status: Accepted

## Context

- Main Stat has the game's layers, from a community breakdown of the game files and in-game tests.
- In DT_EffectCalculationPresets (build 26320967), presets Empty, FlatTrue and FlatDamageHealingScaling have
  `ApplyTargetIncomingDamageHealingMultipliers` off.
- Kindling rolls on applications of an effect. A tick of a damage over time (a game effect tagged `EffectType.Dot`) is no
  application.
- Every ability end flushes the server's ability queue.
- An enemy's debuff shows the stacks of Ardeos's damage over time and not their expiry.

## Decision

- `Hero.PrimaryAttribute` takes the pool (base, gear, flat gem bonuses) with the pool multipliers (Torment of
  Bael'Aurum, Drakheim's Absolution), then x (1 + summed adds: Mote of Creation, Rising Spirit) x (1 + summed increased
  bonuses: Martial Initiative, Willful Momentum, Vengeful Soul, Hidden Power) x each true multiplier (Might of the
  Minotaur, Ancestral Surge, Ancient's Wisdom, Draconic Might).
- `Hero.DamageMultiplierAgainst` applies `TargetDamageMultipliers`, then the target auras'
  `StatType.IncomingDamageMultiplier` unless `incoming` is false. A hit of an effect whose preset has
  `ApplyTargetIncomingDamageHealingMultipliers` off takes none of the target's multipliers.
- `Hero.DotDamageIds` holds the damage IDs whose hits are ticks of a damage over time.
- `Hero.QueueFlushingTick` holds the last tick of a damage over time whose execution ended an ability of the hero, with
  the tick's damage ID. A cast the queue held activates inside that tick.
- `ITargetEffects` is for a hero that keeps its own effects on enemies (Ardeos's damage over time). Action lists read
  them as `debuff.<name>`, `dot.<name>` and `active_dot.<name>` with their own expiry.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.PrimaryAttribute`, `Hero.DamageMultiplierAgainst`, `Hero.DotDamageIds`,
  `Hero.QueueFlushingTick`
- `src/FellowshipSim.Core/Domain/ITargetEffects.cs`: `ITargetEffects`
