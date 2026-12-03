# 0027. Each IOutcomeSource member has a simulation answer and a replay answer

Status: Accepted

## Context

A replay runs the engine's mechanics against a combat log. Every choice the game makes at random, or the log records,
goes through `IOutcomeSource`. A simulation answers each choice with its own rule; a replay answers it from the log.
Effects triggering on crits (Amethyst Splinters, Pyrophibian Frenzy) need crits at the rate the crit chance gives.

## Decision

- `SelectTargets`: a multi-target hit strikes every candidate in a simulation. A replay strikes the candidates the log
  names.
- `ChooseTarget`: a hit picking its own target (a summoned attacker) strikes a random candidate in a simulation. With a
  preferred target ("attacks your target") the hit strikes that target. A replay follows the log when the log shows
  another enemy, a preferred target included.
- `SelectApplicationTargets`: an area application of an effect (Entropic Burst's eruption) reaches every candidate in a
  simulation. A replay reaches the enemies named by the log's application lines of that effect at that time, and no
  enemy without such lines.
- `RollDuration`: an effect application with a random duration has a duration rolled in a simulation and the log's
  duration in a replay.
- `RollDelay`: a random delay of up to `maxSeconds` before a hit's release is rolled in a simulation. A replay answers 0,
  and the hit lands at the log's time.
- `LoggedHitAmount`: the damage of a defensive proc's hit (`Hero.DealDefensiveProcHit`) is the log hit's amount in a
  replay. `RandomOutcomeSource.LoggedHitAmount` returns 0, because defensive procs fire in a replay alone.
- `RandomOutcomeSource` rolls every crit as a real crit, so effects triggering on crits (Amethyst Splinters,
  Pyrophibian Frenzy) trigger at the rate the crit chance gives. Its damage spread is uniform within
  `RandomOutcomeSource.DamageSpread` (0.10) on either side of the damage.

## Code

- `src/FellowshipSim.Core/Engine/Outcomes.cs`: `IOutcomeSource.SelectTargets`, `IOutcomeSource.ChooseTarget`,
  `IOutcomeSource.SelectApplicationTargets`, `IOutcomeSource.RollDuration`, `IOutcomeSource.RollDelay`,
  `IOutcomeSource.LoggedHitAmount`
- `src/FellowshipSim.Core/Engine/Outcomes.cs`: `RandomOutcomeSource`, `RandomOutcomeSource.DamageSpread`,
  `RandomOutcomeSource.LoggedHitAmount`
