# 0327. AeonaDot maps each damage over time's game data rules to its own flags

Status: Accepted

## Context

Aeona has three damage over time effects, and the game data gives each its own refresh, stacking and snapshot rules.

- Echoes of Ruin's effect 2616 (Splinters) has the tag `EffectLogic.CarryOverDuration`. A refresh adds the time left, up to
  0.3 of the new 21 s (6300 ms). Its `stackPeriodResetPolicy` is NeverReset: a refresh keeps the tick timing.
- Entropy's Claim's effect 2603 (Erosion) has a tick at its application (505 of 505 applications of 1002603, 0.033 to
  0.034 s after it, median, over the nine slices of `NOTES.md`; PFtrX9RZJxmv1QfT fight 2 @ 24.820: ticks at 24.856, 25.554,
  26.254). Effect 2603 has no `StackingType`, so a second Claim on one enemy is an instance with its own ticks and removal
  (game data effect 2603; n7zxK8harZT2wjDB fight 9, enemy 38.1). Effect 2603 has
  `RecaptureSourceAttributesBeforeEveryExecution`, so each tick reads the hero's attributes at that tick.
- Entropic Burst's effect 2819 (`GE_Lisa_Talent_SingleTargetDot_DotAoe_Dot`, `AggregateBySource`) has `StackCountMax` 10
  and `stackPeriodResetPolicy` ResetOnSuccessfulApplication: each application restarts the period timer at one full hasted
  period. Its Intellect, DamageScale, Expertise, crit chance and crit power are the application's for every tick; the
  target's values, the crit roll and the spread roll are each tick's. Talent 592 (ability 1957) erupts as each instance of
  effect 2603 is removed (expiry, enemy death or leaving combat) and applies effect 2819 to every enemy within
  `Constants.DotAoeAoeRadius` of the Claim's target. Each tick is `Constants.DotAoeDotIntellectCoefficient` × Intellect ×
  stacks every `DotAoeDotTickInterval` s for `DotAoeDotDuration` s, times sqrt(5/N) beyond
  `DotAoeAoeTargetCountDamageThreshold` (the gather 0x1450DB595 reads StackCount, and the formula 0x145107A48 multiplies by
  it). Its ticks relay as Entropy's Claim's (n7zxK8harZT2wjDB fight 9: 2,642 heals of 1876 at 325 paired Entropy's Claim
  ticks).
- `stackPeriodResetPolicy` was absent from the generated data of 2026-10-30.
- A dying enemy is still in combat while its effects come off (`SimulationContext.EnemyDemising`).

## Decision

- `AeonaDot` is one class for all three effects, with an init-only flag per game data rule.
- `AeonaDot.CarryOverShare` is the most of the time left a refresh adds, as a share of the new duration. It is 0 for an
  effect without `EffectLogic.CarryOverDuration`. `EchoesOfRuin.SplintersCarryOverShare` is 0.3.
- `AeonaDot.InstancePerApplication` starts an instance per application, each with its own ticks and removal, for an effect
  with no stacking rule. `EntropysClaim.Erosion` sets it and `TicksAtApplication`, and leaves `SnapshotsSource` off.
- `AeonaDot.SnapshotsSource` captures the hero's Intellect, DamageScale, Expertise, crit chance and crit power at
  application for every tick of the instance. `EntropicBurst.Burst` sets it. Other effects read the hero's values at each
  tick.
- `AeonaDot.RestartsPeriodOnApplication` takes its value from the hand-written constants
  `EchoesOfRuin.SplintersResetsPeriodOnApplication` (false) and `EntropicBurst.ResetsPeriodOnApplication` (true). A
  generated field replaces each constant once the generated data has `stackPeriodResetPolicy`.
- `EntropicBurst.MaxStacks` is 10.
- The sim has no positions, so `EntropicBurst.Erupt` applies Entropic Burst to every enemy in combat, the target among them
  unless it is leaving combat. A replay takes the enemies the log's application lines of 1002819 name at the eruption
  (`IOutcomeSource.SelectApplicationTargets`), and N for the falloff is their count.
- `AeonaDot.Removed` has a flag that is true while the enemy leaves combat. `EntropicBurst.Erupt` excludes a leaving target
  by name, because the dying target is still among the enemies in combat.

## Code

- `src/FellowshipSim.Core/Heroes/Aeona/Abilities/AeonaDot.cs`: `AeonaDot.CarryOverShare`, `AeonaDot.TicksAtApplication`,
  `AeonaDot.RestartsPeriodOnApplication`, `AeonaDot.InstancePerApplication`, `AeonaDot.SnapshotsSource`, `AeonaDot.Removed`
- `src/FellowshipSim.Core/Heroes/Aeona/Abilities/EchoesOfRuin.cs`: `EchoesOfRuin.SplintersEffectId`,
  `EchoesOfRuin.SplintersCarryOverShare`, `EchoesOfRuin.SplintersResetsPeriodOnApplication`
- `src/FellowshipSim.Core/Heroes/Aeona/Abilities/EntropysClaim.cs`: `EntropysClaim.Erosion`
- `src/FellowshipSim.Core/Heroes/Aeona/Talents/EntropicBurst.cs`: `EntropicBurst.MaxStacks`,
  `EntropicBurst.ResetsPeriodOnApplication`, `EntropicBurst.Bind`, `EntropicBurst.Erupt`
