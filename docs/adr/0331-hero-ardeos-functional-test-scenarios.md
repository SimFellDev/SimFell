# 0331. Ardeos's functional tests check Burning Embers a player can count in the stronghold

Status: Accepted

## Context

- Ardeos's damage over time effects generate Cinders as they tick, every 100 Cinders are a Burning Ember, and Detonate
  spends an Ember.
- A player cannot count Cinders in game. A player can count Burning Embers in the stronghold.
- A tick's Cinders are divided by 1 + haste, and the last partial tick's share is read on the server frame it lands on.
  Ticks on server frames move a Cinder count by up to 0.21 (3 Engulfing Flames with Wildfire: 117.207 for 117). A missed
  or doubled partial tick moves it by 0.45 Cinders or more.
- Six Searing Blazes without Wildfire give 90 Cinders, and about 98 with Wildfire. Starting from 105 Cinders the two
  differ by 1 Burning Ember.
- Three Engulfing Flames without Wildfire give 90 Cinders, and about 117 with Wildfire. The two differ by 1 Burning Ember.
- Six Searing Blazes that tick out in full give 90 Cinders and no Burning Ember; seven give 105 and one.
- Three Engulfing Flames that tick out in full give 90 Cinders and no Burning Ember; four give 120 and one.
- A Searing Blaze recast once moved the next tick back, so chain-casting Searing Blaze dealt nothing.

## Decision

- `ArdeosResourceEconomy`'s Burning Ember tests are the tests a player can check in the stronghold:
  `Wildfire_Adds_About_8_Cinders_To_Six_Searing_Blazes_Enough_For_An_Ember`,
  `Wildfire_Turns_Pyromanias_Three_Engulfing_Flames_Into_An_Ember`,
  `Searing_Blazes_That_Tick_Out_Make_An_Ember_From_The_Seventh` and
  `Engulfing_Flames_That_Tick_Out_Make_An_Ember_From_The_Fourth`.
- `ArdeosResourceEconomy.CinderTolerance` is 0.25, above the 0.21 of server frames and below the 0.45 of a missed or
  doubled partial tick. It holds for a hasted or Wildfire Cinder count.
- `ArdeosTalents.Spamming_Searing_Blaze_Ticks_Every_2_Hasted_Seconds_With_Or_Without_Agonizing_Blaze` guards the
  chain-casting fix. It casts Searing Blaze 59 times, 44.25 ticks' worth at any haste, because with a multiple of 4 casts
  the last tick lands exactly on the end of the last cast. It reads no Agonizing Blaze stacks.

## Code

- `tests/FellowshipSim.Tests/Functional/Ardeos/ArdeosResourceEconomy.cs`: `ArdeosResourceEconomy.CinderTolerance`,
  `ArdeosResourceEconomy.Wildfire_Adds_About_8_Cinders_To_Six_Searing_Blazes_Enough_For_An_Ember`,
  `ArdeosResourceEconomy.Wildfire_Turns_Pyromanias_Three_Engulfing_Flames_Into_An_Ember`,
  `ArdeosResourceEconomy.Searing_Blazes_That_Tick_Out_Make_An_Ember_From_The_Seventh`,
  `ArdeosResourceEconomy.Engulfing_Flames_That_Tick_Out_Make_An_Ember_From_The_Fourth`
- `tests/FellowshipSim.Tests/Functional/Ardeos/ArdeosTalents.cs`:
  `ArdeosTalents.Spamming_Searing_Blaze_Ticks_Every_2_Hasted_Seconds_With_Or_Without_Agonizing_Blaze`
