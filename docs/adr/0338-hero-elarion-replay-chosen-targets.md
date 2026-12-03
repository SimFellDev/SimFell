# 0338. Elarion's enemy choices are certain rolls in a sim and the log's enemies in a replay

Status: Accepted

## Context

- Lunarlight Mark marks the target and other enemies near it. A replay has the enemies the log shows gaining Lunarlight
  Mark at the cast.
- A Spirit Refund marks the target and up to `Elarion.RefundNearbyEnemies` nearby enemies. A replay has the enemies the
  log shows gaining Lunarlight Mark stacks at the refund.
- The arrows of one Starfall Volley release land over most of a period. They form no multi-target hit a replay can take
  whole.
- A Highwind Arrow ricochet leaves as the hit before it lands. Its flight time is in the log.
- A Lunarlight Salvo's eruption strikes the enemies near the target and not the target itself. The log has those
  enemies.

## Decision

- `LunarlightMark.Execute`, `Elarion.MarkOnRefund` and `StarfallVolley.Pelt` roll each enemy through
  `IOutcomeSource.RollProc` at chance 1.0, with `LunarlightMark.TargetProcKey`, `Elarion.RefundMarkTargetProcKey` and
  `StarfallVolley.ArrowProcKey`. The roll is certain in a sim.
- `ProcEvidence` reads `LunarlightMark.TargetProcKey` and `Elarion.RefundMarkTargetProcKey` from a jump of Lunarlight
  Mark stacks on the enemy, and `StarfallVolley.ArrowProcKey` from the first free Starfall Volley arrow on the enemy up to
  1.5 s after the release.
- `HighwindArrow.Execute` starts each ricochet from the `onLanded` of the hit before it, and chooses its enemy through
  `IOutcomeSource.ChooseTarget`.
- `LunarlightSalvo.Erupt.Strike` deals area damage to `ActiveEnemiesExcept` the target.

## Code

- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/LunarlightMark.cs`: `LunarlightMark.TargetProcKey`,
  `LunarlightMark.Execute`
- `src/FellowshipSim.Core/Heroes/Elarion/Elarion.cs`: `Elarion.RefundMarkTargetProcKey`, `Elarion.MarkOnRefund`
- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/StarfallVolley.cs`: `StarfallVolley.ArrowProcKey`, `StarfallVolley.Pelt`
- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/HighwindArrow.cs`: `HighwindArrow.Execute`
- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/LunarlightSalvo.cs`: `LunarlightSalvo.Erupt.Strike`
- `src/FellowshipSim.Engine/Replay/ProcEvidence.cs`: the Elarion entries
