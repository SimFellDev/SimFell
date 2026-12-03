# 0183. Proc evidence of tank and healer procs, and defensive procs fired at their proofs

Status: Accepted

## Context

- A Swift Reprieval stack (`Xavian.SwiftReprieval.LogId`) comes with the hit that rolled it (XyGpcHjNaAzgk7mW fight 20 @
  17.238).
- Solar Glare takes Solar Blades past 100% crit chance, so its hits are grievous crits.
- Parry's Counter-Attack, Hallowed Shield stack and Vanguard of Vengeance stack are defensive procs. Each Counter-Attack
  hit is its own Parry, so two Parries in one server frame are two hits.
- Solaris is a defensive proc. The hits of one overheal (`Xavian.SolarisLogId`) prove it.
- The hits of one logged pulse (`AuraOfSolace.DamageEffectId`) prove an Aura of Solace pulse.
- A Dawnbreaker Orb touch's hit on an enemy is a log hit of the orb within the touch's 0.1 s, each hit its own touch, on
  the proof's enemy. D1fBhVPkwYKXWbpr fight 1 @ 18.871: the log hits 5.1, 6.1 and 6.2, and a hit on the enemy drawn
  lands on 8.1 and 7.2.
- Each bounce of a Shield Throw is a hit on an enemy the shield has not hit yet, landing 0.03 to 0.2 s after the hit
  before it (HrNZ6wQfFKGxybDR fight 1 @ 16.027). A hit lands no earlier than the engine releases it, and the first hit is
  released up to 0.1 s after the log's. A bounce may therefore be logged up to 0.1 s before the engine's hit lands
  (1p7AXmHfwV9CYMxR fight 30 @ 80.282).
- A Shield Throw's first hit is released 0.3 s after the cast. Its log hit is 0.27 to 0.37 s after the cast in
  HrNZ6wQfFKGxybDR fight 1 and v8rhNxVc3PwDqzBA fight 4. A throw's bounces are 0.03 to 0.2 s apart. Over the 18 fights a
  window of -0.1 to 0.1 s leaves 1,194 log hits of the shield unproduced, and the window of -0.15 to 0.3 s leaves 592.
- Hold the Line has its own Empowered Shield Slam, and the log names ability 975 as its cause.
- A Quickening stack (Aeona) comes with the Time Shard hit that rolled it.

## Decision

- `SunStrike.ProcKey`, `BlindingSlash.ProcKey` and `Omnistrike.ProcKey`: `Xavian.SwiftReprieval.LogId`.
- `SolarGlare.ProcKey`: `HitTypeGrievousCrit` with `DelaySeconds` 0.1.
- `VanguardOfVengeance.CounterAttackProcKey`: `EachHitProves`.
- `Xavian.SolarisProcKey`: `Xavian.SolarisLogId`. `AuraOfSolace.PulseProcKey`: `AuraOfSolace.DamageEffectId`.
- `DawnbreakerOrb.OrbHitProcKey`: `EachHitProves` and `StrikesProofEnemy`.
- `ShieldThrow.BounceProcKey`: `MinDelaySeconds` -0.1.
- `ShieldThrow.FirstHitProcKey`: a log hit of the shield from 0.15 s before to 0.3 s after the release, with
  `QuietBeforeSeconds` 0.2.
- `SwordAndBoard.ProcKey`: `NotCausedByAbilityId` `HoldTheLine.AbilityId`.
- `Quickening.ProcKey`: `Quickening.Buff.LogId`.
- Defensive procs (`Hero.DefensiveProcs`) fire in a replay only, at each proof of them in the log (`ProcEvidence.Times`,
  every kind of proof a proc roll reads), less `ProcEvidence.Evidence.MinDelaySeconds`. The roll there claims the proof
  (`LogOutcomeSource`), so a hit an engine hit already matched fires nothing.
- `ReplayDriver.FireDefensiveProcs` skips a proc the hero's code fires from an engine event (`SimTriggered`). That proc
  fires from the replay's event, a replayed hit taken.

## Code

- `src/FellowshipSim.Engine/Replay/ProcEvidence.cs`: `ProcEvidence.All`
- `src/FellowshipSim.Engine/Replay/ReplayDriver.cs`: `ReplayDriver.FireDefensiveProcs`
