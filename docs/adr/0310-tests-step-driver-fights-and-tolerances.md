# 0310. StepDriver runs the real engine on a bare hero, with tolerances set by the engine clock

Status: Accepted

## Context

The engine clock counts whole milliseconds, so an event time can be up to 1 ms from a computed time, and the difference of two event times
up to 2 ms. A damage test compares two fights that differ only by the tested thing, with no damage spread and decided crits. Every hero
has a 5% base crit chance (`StatBlock.BaseCritChance`). A channel's end event can lag its end time.

## Decision

- `StepDriver` adds no game rule. `Cast` starts a cast through `SimulationContext.BeginCast`, the call a sim uses, then runs the fight
  until the hero is free (cast or channel over, global cooldown over). Abilities, talents, auras and periodic effects schedule their own
  events, and random outcomes go through `SimulationContext.Outcomes`.
- `StepDriver.Events` holds casts, damage dealt, resources and the hero's own auras. A test reads an aura on an enemy as state, with
  `f.Has(aura, on: f.Enemy)`.
- `StepDriver.MinStep` is the least time step while the driver waits for the hero to be free, because a channel's end event can lag its
  end time.
- `StepEvent.AbilityId` is the hit's combat-log ID, which tells a damage over time effect's ticks from the direct hit of the same name.
  `StepEvent.CritChance` is 1 or 0 when the engine forces the crit, and `StepEvent.Value` is 0 for casts.
- `StepFights.Of` builds a bare hero against training dummies of 100 million health: no gear, no talents, the base main stat, and 0%
  haste, crit, Spirit and Expertise. No hit crits and no Spirit Refund comes unless the test asks. Talents, weapon, legendaries, gem power,
  glyphs, aspects, sigils and relics enter through the build as a player gets them.
- `StatPins.Import` adds the given haste, crit, Spirit and Expertise fractions to the stats' permanent bonuses before gear, and subtracts
  `StatBlock.BaseCritChance`, so `crit: 0` is 0%. A gem or relic adds its stat on top of the value set. A test with gear adding crit
  therefore reads `f.CritChance()`.
- `StepAsserts.RatioTolerance` is 0.001: floating-point error alone, exact for damage ratios when both fights have no damage spread and
  decided crits.
- `StepAsserts.TimeTolerance` is 0.002, two millisecond roundings. `Checks` shares both tolerances. A global `using static` puts
  `AssertRatio` and `AssertSeconds` in every test, with the expected value first as in xUnit.
- `StepDriverTests.A_Refused_Cast_Throws_And_Does_Not_Move_The_Clock` and `StepDriverTests.TryCast_Returns_The_Reason_For_A_Refusal` cast
  Glacial Blast on a bare Rime, who has no Winter Orbs, as the refused cast.
- In `StepDriverTests`, Cold Snap gives a Winter Orb, and the orb rolls the Frostweaver's Wrath proc (`FrostweaversWrath.ProcKey`).

## Code

- `tests/FellowshipSim.Tests/Functional/Harness/StepDriver.cs`: `StepDriver.Cast`, `StepDriver.Events`, `StepDriver.MinStep`, `StepEvent`
- `tests/FellowshipSim.Tests/Functional/Harness/StepFights.cs`: `StepFights.Of`
- `tests/FellowshipSim.Tests/Functional/Harness/StatPins.cs`: `StatPins.Import`
- `tests/FellowshipSim.Tests/Functional/Harness/StepAsserts.cs`: `StepAsserts.RatioTolerance`, `StepAsserts.TimeTolerance`
- `tests/FellowshipSim.Tests/Functional/Harness/StepDriverTests.cs`: `StepDriverTests`
