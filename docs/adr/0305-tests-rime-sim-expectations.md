# 0305. Rime sim tests' expected counts follow fixed periods and caps

Status: Accepted

## Context

- Bursting Ice pulses on a fixed period, so a longer debuff has proportionally more pulses. Skandi's Decree adds 2 s to
  Bursting Ice.
- Voidbringer's Touch lasts 15 s (game data). Frost Bolts store far short of its stack cap, so the touch erupts when its
  duration runs out.
- Al'zerac's Shackle has a 30 s cooldown. Its Freeze is 3 s ticking every 1.5 s, its explosion comes as the Freeze ends, and
  its Slow is 15 s ticking every 2 s.
- Without Ancestral Surge, Rime's Spirit Points maximum is 100. `FightOptions.StartingSpirit` stops at the build's maximum.

## Decision

- `RimeGearTests.Skandis_Decree_Makes_Bursting_Ice_Pulse_For_Two_Seconds_More` expects a pulse count ratio of 1.5 to 1.8
  with Skandi's Decree.
- `RimeGearTests.Voidbringers_Touch_Is_A_Debuff_On_Its_Target_Until_It_Erupts` expects Frost Bolt hits on the debuff before
  15 s and none after.
- `TankWeaponTests.Alzeracs_Shackle_Freezes_Then_Explodes_And_Slows` runs 25 s, one cast on one enemy: 2 Freeze ticks, one
  explosion, and 7 or 8 Slow ticks.
- `SimModesTests.Starting_Spirit_Stops_At_The_Builds_Most` expects a starting spirit of 130 to give the same DPS as 100
  without Ancestral Surge.

## Code

- `tests/FellowshipSim.Tests/RimeGearTests.cs`: `RimeGearTests.Skandis_Decree_Makes_Bursting_Ice_Pulse_For_Two_Seconds_More`,
  `RimeGearTests.Voidbringers_Touch_Is_A_Debuff_On_Its_Target_Until_It_Erupts`
- `tests/FellowshipSim.Tests/TankWeaponTests.cs`: `TankWeaponTests.Alzeracs_Shackle_Freezes_Then_Explodes_And_Slows`
- `tests/FellowshipSim.Tests/SimModesTests.cs`: `SimModesTests.Starting_Spirit_Stops_At_The_Builds_Most`
