# 0350. Mara's functional tests compare damage ratios between fights that differ by one factor

Status: Accepted

## Context

- Damage has no spread, so the ratio of two hits is exact.
- Creeping Death adds 0.5% poison and bleed damage per 1% Haste.
- Any legendary also gives Mote of Creation's +10% main stat.
- Mara's Energy regeneration rate changes with Haste, Predator's Rush and Maiden of Death during a wait.

## Decision

- `MaraAbilities` and `MaraTalents` compare fights that differ only by the tested factor, and never assert an absolute damage
  value. The bare Mara has no Haste, which keeps Creeping Death out of the result.
- `MaraTalents` follows the talent tooltips. The engine marks the talents no combat log has shown unverified. Efficient Killer
  and Venomous Delight tests are in `MaraResourceEconomy`, Sinner's Pride's in `MaraCooldowns`, and the talents that change the
  bleed's period (Bloodrush and Gushing Blood with From the Shadows) in `MaraLegendaries`.
- `MaraLegendaries` damage tests wear the legendary in both compared fights. The Hemotoxin burst test wears Vexira's Venom when
  From the Shadows is absent, with no Queen's Fang or Arachnid Assault to start its effect, so both fights have the +10% main stat.
- The Hemotoxin burst Haste test uses Hastes 0.2, 0.4 and 0.6, each making the bleed's 15 seconds a whole number of ticks.
- `MaraResourceEconomy.WaitReading` waits in 10ms steps, so a regeneration rate that changes during the wait is read again.

## Code

- `tests/FellowshipSim.Tests/Functional/Mara/MaraAbilities.cs`: `MaraAbilities`
- `tests/FellowshipSim.Tests/Functional/Mara/MaraTalents.cs`: `MaraTalents`
- `tests/FellowshipSim.Tests/Functional/Mara/MaraResourceEconomy.cs`: `MaraResourceEconomy.WaitReading`
- `tests/FellowshipSim.Tests/Functional/Mara/Specific/MaraLegendaries.cs`: `MaraLegendaries`
