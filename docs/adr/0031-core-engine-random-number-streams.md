# 0031. The party's rolls are on SimulationContext.PartyRng, apart from the hero's damage rolls

Status: Accepted

## Context

A hero's damage rolls on `SimulationContext.Rng` must be the same with and without its heals and the party's incoming
damage, so a change on the party's side leaves the hero's damage dice unchanged. A fight's seed also gives values that
must not consume the fight's own dice.

## Decision

- `SimulationRng` is xoshiro256** (Blackman and Vigna, 2018). `SimulationRng.Seed` spreads the seed over the four state
  words with SplitMix64, so the state is never all zero.
- `SimulationRng.SeedHash` is a hash of a fight's seed, apart from the fight's own dice. It gives
  `FightOptions.VarianceScale` and the seed of `SimulationContext.PartyRng`.
- `IOutcomeSource.ResolveIncomingHit` rolls an enemy hit's outcome, its crit included, once over the hit's table
  (`IncomingRolls.Outcome` on `SimulationContext.PartyRng`), so a hit has exactly one outcome.
- `IOutcomeSource.RollIncomingSpread` gives the multiplier of an enemy hit's raw amount from its preset's spread
  (`IncomingRolls.Spread` on `SimulationContext.PartyRng`).
- `IOutcomeSource.ResolveHeal` rolls a hero heal's crit and spread (`HealRolls.Resolve`) on
  `SimulationContext.PartyRng`, so the hero's damage rolls on `SimulationContext.Rng` are the same with and without its
  heals.
- `IOutcomeSource.RollAbsorbCrit` rolls an absorb's crit on a hit at `DamageTakenFormula.AbsorbCritChance` on
  `SimulationContext.PartyRng`. A crit lowers the absorb's consumption by `DamageTakenFormula.AbsorbDeductionCritScaler`.
- `IOutcomeSource.SelectMembers` picks the members an area heal reaches. A simulation draws the ability's mean member
  count from the logs out of the living members on `SimulationContext.PartyRng` (`MemberRolls.Select`). An exact replay
  picks the members named by the log's heals of that heal ID at that time.

## Code

- `src/FellowshipSim.Core/Engine/Outcomes.cs`: `SimulationRng`, `SimulationRng.Seed`, `SimulationRng.SeedHash`
- `src/FellowshipSim.Core/Engine/Outcomes.cs`: `IOutcomeSource.ResolveIncomingHit`, `IOutcomeSource.RollIncomingSpread`,
  `IOutcomeSource.ResolveHeal`, `IOutcomeSource.RollAbsorbCrit`, `IOutcomeSource.SelectMembers`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.PartyRng`
- `src/FellowshipSim.Core/Engine/FightOptions.cs`: `FightOptions.VarianceScale`
