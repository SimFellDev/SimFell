# 0159. The health measure compares an exact replay's damage taken, heals and absorbs with the log's

Status: Accepted

## Context

- The accuracy targets are in docs/REPLAY_ACCURACY.md.
- Some logged hits break unmitigated = amount + mitigated + absorbed (`LogHitTaken.SumHolds`).
- An absorb application's source is its caster. The player is the caster of the hero's own absorbs.
- A refresh logs no amount. Helena's barrier has 1,432 `applybuff` and 2,296 `refreshbuff` events.
- The engine simulates no absorb of another caster on the hero.

## Decision

- `HealthMeasure` compares the replay's damage taken, outcomes, heals, absorbs and health with the log's from an exact
  replay (`ReplayResult`). Row values are sums, so fights merge.
- `HealthMeasure.TakenRow` compares only hits whose log satisfies `LogHitTaken.SumHolds`; the rest count as `SumBroken`.
  The log's mitigated is unmitigated less its damage after mitigation (`HitTakenPair.LogAfterMitigation`). The engine's
  damage after mitigation is unmitigated less mitigated. `ByLogRule` counts hits with no creature hit
  (`IncomingHitTerms.LogRule`).
- `HealthMeasure.AbsorbRow`: an absorb another caster cast on the hero has the log's applications and amounts in the
  engine.
- `HealthMeasure.EffectRow` covers one `Hero.MemberEffectLogIds` ID. Its log side is the absorbed parts of that ID on the
  hero plus each member's damage of that ID on itself before absorbs: Aeona's staggered parts of her own hits, and every
  member's Stagger ticks.
- `Source == PlayerId` marks the hero's absorbs.
- `HealthMeasure.PairedApplied` sums the engine's applied amount only at the log's `applybuff` events with an amount. It
  pairs each to the nearest unpaired engine application on the same target within `ApplicationPairSeconds`. Engine
  applications at refreshes stay out of the sum.

## Code

- `src/FellowshipSim.Engine/Replay/HealthMeasure.cs`: `HealthMeasure.TakenRow`, `HealthMeasure.AbsorbRow`,
  `HealthMeasure.EffectRow`, `HealthMeasure.PairedApplied`, `HealthMeasure.ApplicationPairSeconds`
