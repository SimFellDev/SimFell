# 0339. Gunde's functional tests compare ratios and read Rend from its ticks

Status: Accepted

## Context

- Talents no combat log has shown are marked unverified in the engine.
- Damage has no spread and no crit in a functional test unless the test is about it, so the ratio of two hits is exact.
- Any legendary also grants Mote of Creation's +10% main stat.

## Decision

- No Gunde test checks a damage value. A hit is compared with another hit, Rend with the damage it comes from, and a
  talent's bonus with a plain cast of the same ability.
- `GundeRend` reads Rend from its ticks once all are out, never from the Rend an enemy has still to deal. "The Rend
  applied" is the sum of a fight's ticks, and the Rend of one ability is the difference of two fights that differ by
  that cast.
- `GundeAbilities.Rend_Ticks_Never_Crit` runs at 100% crit and expects the first Rend tick at 0.05 of the Rupture hit:
  Rupture's 50% Rend over 10 ticks. The ratio shows the tick was not rolled for a crit again.
- `GundeAbilities.A_Spirit_Refund_Comes_With_The_First_Hit` starts Grim Carve and reads at 0.3 seconds, after the first
  spin alone, because a whole cast ends after the last spin and cannot tell the first hit from the last.
- `GundeTalents` follows the talent tooltips. Random procs are forced, and each chance is read from its rolls.
- `GundeLegendaries`' damage tests wear the legendary in both fights.

## Code

- `tests/FellowshipSim.Tests/Functional/Gunde/GundeRend.cs`: `GundeRend.Dealt`
- `tests/FellowshipSim.Tests/Functional/Gunde/GundeAbilities.cs`: `GundeAbilities`,
  `GundeAbilities.Rend_Ticks_Never_Crit`, `GundeAbilities.A_Spirit_Refund_Comes_With_The_First_Hit`
- `tests/FellowshipSim.Tests/Functional/Gunde/GundeTalents.cs`: `GundeTalents`
- `tests/FellowshipSim.Tests/Functional/Gunde/Specific/GundeLegendaries.cs`: `GundeLegendaries`
