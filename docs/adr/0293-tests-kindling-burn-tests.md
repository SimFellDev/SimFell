# 0293. SigilKindling checks the burn's tick share, times and refresh

Status: Accepted

## Context

Kindling (sigil 28) tooltip: Damage Effects can burn the target for 483% / 882% / 1281% / 1680% of Main Stat in fire damage over 9 seconds
(ranks 1 to 4). The burn ticks every 1.5 seconds shortened by haste, with no tick as it is applied: 0.69 / 1.26 / 1.83 / 2.40 x main stat
a tick, times the class's balancing aura (Rime and Mara 1.04, Ardeos 1.1, Elarion 1.08, Gunde and Tariq 1.0). The first tick comes a tick
after the hit that lit the burn. One more tick comes as the 9 seconds end when at least 0.1 seconds (a damage over time's shortest partial
tick) are left after the last full tick, and that last partial tick deals its share of a full tick. An effect ends on its server frame. A
new Kindling on a burning enemy restarts the 9 seconds and keeps the ticks' rhythm: a second bolt 1.5 seconds after the first leaves ticks
every 1.5 seconds from the first, and the last tick 9 seconds after the second bolt.

## Decision

- `SigilKindling.Fight` forces the proc: the first roll burns, and the later rolls do not.
- `SigilKindling.A_Kindling_Tick_Deals_A_Share_Of_Main_Stat` checks a tick against the coefficient times the balancing aura.
- The tick time tests check times within 0.05 seconds, because an effect ends on its server frame.
- The total damage test checks 9 seconds of ticks, the partial tick included.
- The refresh test checks the rhythm of the first burn and the end 9 seconds after the second bolt.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Sigils/SigilKindling.cs`: `SigilKindling.Fight`, `SigilKindling.A_Kindling_Tick_Deals_A_Share_Of_Main_Stat`
