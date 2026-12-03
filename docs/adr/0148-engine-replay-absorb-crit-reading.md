# 0148. A replay reads each absorb's deduction crit from the fall of the log's absorb pool

Status: Accepted

## Context

A hit's pass lowers each absorb's pool by its part x its consumption scaler x its crit factor. The crit factor is 1 or
`DamageTakenFormula.AbsorbDeductionCritScaler` (binary 0x1450E4E65 and 0x1450D90F0,
data/research/tank-healer/absorb-driver/answer.md). An absorb at its end loses its whole pool by the same terms. The
player's pool before the hit less the pool after it (`LogHitTaken.AbsorbBefore`, `LogHitTaken.AbsorbLeft`) is therefore
the sum of part x scaler x factor over the hit's absorbs.

The log writer truncates each part (`cvttss2si` at 0x145295CD1). The log's parts and pools are whole numbers.

The log's absorb events have these fields:

- An `applybuff`, `refreshbuff` or `removebuff` of an absorb with the player as caster or target has an `absorb` field.
  It is the amount at an application and the amount left at a removal. A refresh has none. Source and target are actor
  IDs.
- An `absorbed` event is the part of a hit an absorb took. Its source and target are the absorb's caster and target
  (actor IDs). Its `extraAbilityGameID` is the hit's ability.

## Decision

- `AbsorbCritReading.Read` tries each assignment of the two factors to the hit's absorbs, up to
  `AbsorbCritReading.MostAbsorbs`. An assignment whose sum is within `AbsorbCritReading.Tolerance` of the pool's fall is a
  reading. An absorb with the same factor in every reading has that crit.
- `AbsorbCritReading.Tolerance` is `ToleranceBase` plus 1 per absorb, for the truncated parts.
- `LoggedAbsorbScalers` holds the consumption scaler of each absorb the engine models, by log ID, as its class applies
  it. `AbsorbCritReading` reads it as the scaler of another caster's absorb on the hero.
- `AbsorbApplication.Amount` of an absorb the hero cast is the engine's amount. Of an absorb another caster put on the
  hero it is the log's amount.
- `LogAbsorbAura` holds an absorb's application, refresh and removal events. `LogAbsorbed` holds an `absorbed` event,
  with `HitAbilityId` from `extraAbilityGameID`.

## Code

- `src/FellowshipSim.Engine/Replay/AbsorbCritReading.cs`: `AbsorbCritReading.Read`, `AbsorbCritReading.Tolerance`,
  `AbsorbCritReading.ToleranceBase`, `AbsorbCritReading.MostAbsorbs`
- `src/FellowshipSim.Engine/Replay/LoggedAbsorbScalers.cs`: `LoggedAbsorbScalers`
- `src/FellowshipSim.Engine/Replay/AbsorbApplication.cs`: `AbsorbApplication`
- `src/FellowshipSim.Engine/Replay/LogAbsorbAura.cs`: `LogAbsorbAura`
- `src/FellowshipSim.Engine/Replay/LogAbsorbed.cs`: `LogAbsorbed`
