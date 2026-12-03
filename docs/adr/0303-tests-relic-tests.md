# 0303. Relic tests wear the relic on a bare hero, over every hero the gear tests cover

Status: Accepted

## Context

A relic works through what the hero casts, not through named abilities. Dragonbone Dice's Draconic Might gives 18% more main stat for 14
seconds on a crit, and each crit can give it again. Tariq's Wild Swing never crits. Gilded Broach's tooltip states only the heal below
20% health. Per the user, the game data's effect 3274 multiplies main stat by 1.05.

## Decision

- Each relic test class wears the relic on a bare hero. The effect test is a theory over Rime, Ardeos, Elarion, Gunde, Mara and Tariq,
  and the detail tests run on Rime. Every resource is filled before a cast, so any ability can be cast, and procs are forced.
- `RelicDragonboneDice` tests Draconic Might with Tariq's Heavy Strike, because Wild Swing never crits. Its 14 seconds run from the last
  hit.
- `RelicGildedBroach.Gilded_Broach_Gives_5_Percent_Main_Stat` checks a main stat ratio of 1.05, from effect 3274.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Relics/RelicDragonboneDice.cs`: `RelicDragonboneDice`
- `tests/FellowshipSim.Tests/Functional/Gear/Relics/RelicGildedBroach.cs`: `RelicGildedBroach.Gilded_Broach_Gives_5_Percent_Main_Stat`
- `tests/FellowshipSim.Tests/Functional/Gear/Relics/RelicUndyingHeart.cs`: `RelicUndyingHeart`
