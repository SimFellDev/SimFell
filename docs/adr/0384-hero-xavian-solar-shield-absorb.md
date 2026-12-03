# 0384. Solar Shield's absorb, its added shares and the effects linked to it

Status: Accepted

## Context

- Ability 1848's tooltip: "Instantly shield the target, absorbing up to (2299.8% of Strength) damage. The shield lasts
  for up to 8 seconds. All damage dealt to Solar Shield is reduced by 50%." Cooldown 15s, its duration scaled by Haste;
  182 Mana. Effect 2551 is the shield.
- The applied absorb is `Constants.AbsorbStrengthCoefficient` × Strength × (1 + Expertise) (`CrAddOnAbsorbValue`
  0x14521BE40). Combat logs show 25 of 27 shields within 1% of it (`BrilliantFlareLogTests`).
- Solar Shield's graph adds Hallowed Shield's stacks after the absorb is applied (ubergraph 1021 to 1371), so the log's
  applied amount has none of them (`Heroes/Xavian/NOTES.md`).
- Combat logs remove effect 2551 at the hit that uses the absorb up.
- Invictus's Armor is effect 2720: the shield target's Armor × (Expertise + 1), MultiplyCompound, with Xavian's Expertise
  as the shield goes up, linked to the absorb (`CAA_Talent_Sune_Trait3`). The log has no event of it.
- Magic Ward is effect 2650 (`GE_Sune_Talent_ReducedIncomingMagicDamage_Buff`): MagicalIncomingDamageMultiplier ×
  `Constants.MagicDamageReductionBuffIncomingMagicDamageMultiplier`, MultiplyCompound, 4 s. Its monitor applies it when the
  shield's target is its caster.

## Decision

- The engine casts Solar Shield on Xavian.
- `SolarShield.AppliedAbsorb` is the absorb as applied, before `SolarShield.AddedShares`. `SolarShield.Execute` applies it
  and then multiplies the applied absorb's amount by 1 plus the sum of `AddedShares` (Hallowed Shield's stacks).
  `SolarShield.MaxAbsorb` multiplies `AbsorbMultipliers` in, and `Shielded` carries it.
- The absorb takes a hit's share at the consumption scaler `Constants.IncomingDamageMultiplier`, the tooltip's 50%.
- The shield's effect ends with its absorb: the `OnDamageTaken` handler in `SolarShield.Connect` removes `SolarShield.Buff`
  when a hit uses the absorb up before its end, and raises `SolarShield.UsedUp`.
- `Invictus.Armor` is an engine-internal aura with the shield's 8 s duration. `Invictus.Bind` sets its modifier, ×
  (1 + Expertise), as each shield goes up, and removes it at `SolarShield.UsedUp`.
- `MagicWard.Bind` applies `MagicWard.Buff` at every `SolarShield.Shielded`, since the shield's target is always Xavian.

## Code

- `src/FellowshipSim.Core/Heroes/Xavian/Abilities/SolarShield.cs`: `SolarShield.AppliedAbsorb`, `SolarShield.AddedShares`, `SolarShield.MaxAbsorb`, `SolarShield.Execute`, `SolarShield.Connect`, `SolarShield.UsedUp`
- `src/FellowshipSim.Core/Heroes/Xavian/Talents/Invictus.cs`: `Invictus.Armor`, `Invictus.Bind`
- `src/FellowshipSim.Core/Heroes/Xavian/Talents/MagicWard.cs`: `MagicWard.Buff`, `MagicWard.Bind`
- `src/FellowshipSim.Core/Heroes/Xavian/Talents/HallowedShield.cs`: `HallowedShield.Bind`
