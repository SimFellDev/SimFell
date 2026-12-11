# 0382. Xavian's Parry, overheal and pulse procs follow the log in a replay

Status: Accepted

## Context

Several of Xavian's effects have a trigger the engine cannot reproduce from the log's own hits on him:

- A Parry grants a Hallowed Shield stack (talent 567, effect 2649 "Hallowed Shield", 30s, 30 stacks).
- A Parry triggers Vanguard of Vengeance (talent 580): a stack of effect 2652 (20s, 20 stacks, Spirit +0.005 each) and
  a counter-attack. The counter-attack is ability 1909 (93% of Strength, spread 0.2; Mana 0.5% of the maximum,
  `Sune.Talent.ParryCounterAttack.ManaGain`), logged as effect 2651. The tooltip says 116% Strength.
- Each Parry triggers one Counter-Attack and one stack: over 16 Xavian players, 14,407 Counter-Attack hits against
  14,407 Parries.
- Solaris (ability 1850, effect 2553, `GE_Sune_OverhealToAoeDamage`) turns Xavian's overhealing into damage on nearby
  enemies. Over 16 Xavian players and 74,327 hits, no Solaris hit is a crit.
- Aura of Solace has no pulse in the log while no enemy is within the radius, and in some fights the pulses end while
  effect 2667 stays up (`Heroes/Xavian/NOTES.md`).
- Shifting Spectrum (talent 576) is effect 2653: IncomingDamageMultiplier × `Constants.IncomingDamageMultiplier`,
  MultiplyCompound, while Health / MaxHealth is at or below `Constants.HealthThreshold`
  (`GA_Sune_Talent_LowHealthDamageReduction_HealthMonitor` offset 612: `WaitForAttributeChangeRatioThreshold`, comparison 4
  LessThanOrEqualTo; applied at 105 to 368, removed at 396 to 522).

## Decision

- Hallowed Shield's stack, Vanguard of Vengeance's stack, the Counter-Attack and Solaris are defensive procs
  (`Hero.AddDefensiveProc`). A replay fires Hallowed Shield's and Vanguard of Vengeance's stacks at each stack the log
  gains, the Counter-Attack at each logged Counter-Attack, and Solaris at the log's hits with the log's amounts: exact
  replay takes the matched log hit, free dice the nearest log hit within 0.1s.
- `Xavian.Parried` is the sim-side trigger of the Parry procs, raised from `Hero.OnDamageTaken` with
  `IncomingHitOutcome.Parry`. It is not raised while `Hero.FollowsLog`, since the replay fires those procs at the log's
  proofs. Its handler in `VanguardOfVengeance.Bind` fires one stack and one Counter-Attack for each Parry.
- `Xavian.Solaris` (`SolarisDamage.Strike`) deals Solaris in a sim from `OnHealingDone`, and only while the hero does not
  follow the log.
- A heal with `HealingDone.NotReflectable` deals no Solaris (`Heroes/Xavian/NOTES.md`). `TheViper.Bind` and
  `Ruby.BindUnyielding` give it to their heals. The Viper heals from each Solaris hit, so a Solaris from that heal's
  overhealing would be a hit on every enemy each 0.5 s from each of the last hits: at 12 enemies, 12 times the hits every
  0.5 s of the buff's 8.
- A replay deals each Aura of Solace pulse at its group of log hits (`Hero.AddLoggedPulse` with
  `AuraOfSolace.PulseProcKey`). `AuraOfSolace.Execute` chains its own pulses only when `Xavian.PulsesFollowLog` is false.
- `ShiftingSpectrum.Buff` is a situational aura (`Hero.SituationalAuras`): a replay follows the log's events of it, and a
  sim applies and removes it at each health change.

## Code

- `src/FellowshipSim.Core/Heroes/Xavian/Xavian.cs`: `Xavian.Parried`, `Xavian.Initialize`, `Xavian.SolarisProcKey`, `Xavian.SolarisEffectId`, `Xavian.DealSolaris`, `Xavian.SolarisDamage`
- `src/FellowshipSim.Core/Heroes/Xavian/Abilities/AuraOfSolace.cs`: `AuraOfSolace.PulseProcKey`, `AuraOfSolace.Execute`
- `src/FellowshipSim.Core/Heroes/Xavian/Talents/HallowedShield.cs`: `HallowedShield.Bind`
- `src/FellowshipSim.Core/Heroes/Xavian/Talents/VanguardOfVengeance.cs`: `VanguardOfVengeance.Bind`, `VanguardOfVengeance.CounterAttack`
- `src/FellowshipSim.Core/Heroes/Xavian/Talents/ShiftingSpectrum.cs`: `ShiftingSpectrum.Bind`
