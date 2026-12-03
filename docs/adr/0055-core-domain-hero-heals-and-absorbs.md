# 0055. Hero heals and absorbs

Status: Accepted

## Context

- Heal spread: `DefaultSpread` of effect calculation preset `HeroMagicalDirect` (`DT_EffectCalculationPresets`) is 0.2.
  `HeroMagicalDirect` is the preset of `GE_Sune_CastedSingleTargetHeal_Heal`. The spread roll is in [-0.5, 0.5], so a heal
  varies by +-10% (native 0x14510C5D0, `IncomingRolls.Spread`).
- Heal amount: the heal gather 0x1450DB8C0 captures Expertise under the preset's `ApplySourceExpertiseMultiplier`
  (0x1450DB9DC), HealScale (0x1450DB969) and BalancingHealAura (0x1450DBA00). Formula 0x145107770 multiplies them.
- Periodic heals: game data gives Dot and Hot effects the same period and partial last tick (`docs/effect-periods.md` of
  the extractor). Each tick reruns heal driver 0x1450DE250, rolling crit and spread, with the partial tick factor of an
  `EffectType.Hot` effect (0x1450DE527).
- A heal of a share of max health has no spread: the relic power record of Rejuvenate reads "with no spread".
- Absorbs: game data `CRAbsorbEffectComponent.AbsorbConsumptionScaler` scales the amount an absorb loses for the share of a
  hit it takes. Vigour's Enlightened Soul extends Luminous Barrier.
- Twilight Skybolt and Temporal Barrage damage an enemy target or heal an ally target.

## Decision

- `Ability.HealSpread` is 0.2.
- `Ability.BaseHeal` is coefficient x main attribute x (1 + Expertise, for an ability with `ScalesWithExpertise`) x
  HealScale x the hero's BalancingHealAura (`Hero.ClassHealTuning`).
- `Ability.BeginPeriodicHeal` is a `PeriodicEffect.BeginHasted` whose ticks come every period divided by Haste, each a
  `Heal` of the coefficient per tick, with a partial last tick for the fraction of a period left. A tick on a dead member
  restores nothing.
- `Ability.HealHealthShare` heals a share of the member's max health, times its incoming heal multiplier, with no crit and
  no spread.
- `Ability.AreaMembers` takes the count of members an area heal heals as the mean count a cast heals in the logs, and
  selects them through `IOutcomeSource.SelectMembers` with the heal's log ID.
- `Ability.HealsAnAlly` marks an ability that damages an enemy target or heals an ally target. A cast given a party member
  (`Hero.CastMember`) heals, and so does a cast with no enemy. A replay gives the member where the log's cast heals.
- `Ability.HealedAlly` is the member the latest cast of a `HealsAnAlly` ability healed, null for a cast that struck an enemy.
- `Absorb` lowers `Amount` by a hit's share times `ConsumptionScaler`. `Absorb.ScalerInHit` is the scaler for the hit taken
  now, with its crit roll's factor.
- `Absorb.EndTime` has a setter for an extension (Enlightened Soul on Luminous Barrier).

## Code

- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.HealSpread`, `Ability.BaseHeal`, `Ability.BeginPeriodicHeal`,
  `Ability.HealHealthShare`, `Ability.AreaMembers`, `Ability.HealsAnAlly`, `Ability.HealedAlly`
- `src/FellowshipSim.Core/Domain/Absorb.cs`: `Absorb`, `Absorb.ScalerInHit`, `Absorb.EndTime`
