# 0050. Hero members and domain enums take the game data's names and values

Status: Accepted

## Context

- Every hero has 14 talent points to spend on its tree in game. In combat logs, sww's Rime spends all of them.
- The protective enchants' Blueprints have a "Hero To Data Map": `GA_Perk_Passive_DamageToHeal` of The Viper and
  `GA_Perk_Passive_MaxHealthBasedAbsorb` of The Dragon. A hero's row names an ability tag. The one ability of the hero with
  that tag triggers both enchants on its commit, and the row has The Dragon's absorb as a share of max health.
- The game sets a heal multiplier per hero, the hero attribute BalancingHealAura.
- A slot timer's types are the game data's `PhaseCooldown` types: `FixedValue`, `RandomRange` and `CustomCalculation`.
  The game data export has no field for a slot with no such timer.
- The combat log's `hitType` has its own codes for the outcomes of an enemy's hit (FellowshipSim.Engine's `RawHitType`).

## Decision

- `Hero.TalentPoints` is 14.
- `Hero.PerkRow` is the hero's row of the "Hero To Data Map", each value a constant of the hero's class. It is null for a
  hero whose row is not read; neither enchant triggers for that hero. `PerkHeroRow.TriggerAbilityId` is the ability with
  the row's ability tag, and `PerkHeroRow.DragonMaxHealthShare` is The Dragon's absorb as a share of max health.
- `Hero.MainStat` is the hero's main stat and names the hero's stat enchants.
- `Hero.ClassHealTuning` is the class tuning aura of the hero's heals, from BalancingHealAura. It is 1.0 unless the hero
  sets its own value in `Initialize`.
- `SlotTimerKind.Disabled` is a slot with no such timer. `SlotTimerKind.Fixed` is `FixedValue`: `SlotTimer.Minimum`
  seconds. `SlotTimerKind.Range` is `RandomRange`: a uniform roll from `SlotTimer.Minimum` to `SlotTimer.Maximum`
  seconds. `SlotTimerKind.Calculation` is `CustomCalculation`: the curve named by `SlotTimer.Calculation` gives the
  seconds.
- `IncomingHitOutcome` values are the engine's own and match none of the log's `hitType` codes.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.TalentPoints`, `Hero.PerkRow`, `Hero.MainStat`, `Hero.ClassHealTuning`
- `src/FellowshipSim.Core/Domain/PerkHeroRow.cs`: `PerkHeroRow`
- `src/FellowshipSim.Core/Domain/SlotTimerKind.cs`: `SlotTimerKind`
- `src/FellowshipSim.Core/Domain/IncomingHitOutcome.cs`: `IncomingHitOutcome`
