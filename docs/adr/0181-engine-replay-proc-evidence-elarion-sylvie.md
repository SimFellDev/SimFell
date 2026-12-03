# 0181. Proc evidence of Elarion's and Sylvie's procs

Status: Accepted

## Context

- The Lunarlight Salvo is logged within milliseconds of the hit that triggered it, and Lunarlight Mark loses a stack
  with it. A salvo a Starfall Volley arrow triggered with Lunarlight Affinity leaves the mark its stack.
- An enemy Lunarlight Mark or a Spirit Refund chose gains stacks of Lunarlight Mark at once.
- Lunarlight Mark grants Resurgent Winds itself, and the log names ability 1310 as the cause of that grant.
- A Starfall Volley arrow on the enemy is the first free arrow landing after the release.
- Lethal Shots takes Highwind Arrow past full crit chance, so its first hit, shortly after the cast, is a grievous crit.
- Sprouting Nettles' proc is its buff 1001419. 139 applications in 3 Sylvie slices confirm it, dBgbn8wD1RxL7Kma fight 9
  among them.

## Decision

- `LunarlightSalvo.ProcKey`: `StackLossLogId` `LunarlightMark.Debuff.LogId` and `ReservesHit`.
  `LunarlightSalvo.KeptMarkProcKey` has the same with `StackLoss` false.
- `LunarlightMark.TargetProcKey` and `Elarion.RefundMarkTargetProcKey`: a `StackJump` of 1.
- `ResurgentWinds.ProcKey`: `NotCausedByAbilityId` `LunarlightMark.AbilityId`.
- `StarfallVolley.ArrowProcKey`: `DelaySeconds` 1.5, `MinDelaySeconds` -0.15, `ReservesHit`.
- `LethalShots.ProcKey`: `DelaySeconds` 0.5 and `HitTypeGrievousCrit`.
- `SproutingNettles.ProcKey`: `SproutingNettles.Buff.LogId`.

## Code

- `src/FellowshipSim.Engine/Replay/ProcEvidence.cs`: `ProcEvidence.All`
