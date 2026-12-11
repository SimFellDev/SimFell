# 0299. Monte Carlo tests check chunk merging, thread spread and the pinned totals of each seed

Status: Accepted

## Context

- `MonteCarloSimulator.ChunkCount` gives one fight per chunk to a run of fewer than 200 fights.
- A Monte Carlo run can use fewer threads than it allows: on a busy machine the first thread can fight every chunk before
  another starts.
- `SimChunkProgress` merges the chunks' error moments as they finish, so the browser app's page can receive them in any
  order.
- The totals of a hero's default action list follow every change to the engine's rolls and to the hero's mechanics.

## Decision

- `MonteCarloChunkTests`' chunk tests run as many fights as chunks, so each chunk is one fight.
- `TankFights.Options(3.0)` restores health 3 s after the hits, and the hits of 3 s exceed the tank's health, so the
  fights of `MonteCarloChunkTests` have deaths.
- `MonteCarloChunkTests` adds the chunks' error moments to `SimChunkProgress` last chunk first.
- `MonteCarloParallelTests` requires at least one run to build more than one hero, so the comparison covers fights spread
  over threads.
- `MonteCarloSeedTests.WeaponApl` adds the `chronoshift` action, since the fixture's weapon is Asha's Chronoshift Spire.
- `MonteCarloSeedTests.Each_Seed_Gives_Its_Pinned_Totals` has the captured totals of fights 1 to 4 of each hero's default
  action list. They were captured again:
  - when sims began rolling crits and damage spread (before, each hit dealt its average and counted as a crit only above
    a chance threshold);
  - Rime's, Gunde's, Mara's and Tariq's, once `dungeon_event.fight.remains` and `target.time_to_die` read the fight's end;
  - Tariq's, once Schism had bad luck protection, and again once Bloodline was unhasted, Ride the Lightning snapshotted
    and Kill Em All left Heavy Strike out;
  - Rime's, Ardeos's, Mara's and Tariq's, for the engine fixes of the functional tests branch (cooldown rates, Detonate's
    global cooldown, Event Horizon, Skylit Grace, Brave Machinations, weapon cooldowns, gems);
  - Tariq's, for his new default list;
  - Mara's, once an Arachnid Assault clone kept the cast's numbers;
  - the rows with a Spirit Refund past the duration of Rising Spirit, once that duration had a cap;
  - Mara's 3-target row, once Hemorrhaging Strike had no cooldown;
  - Mara's, once her default list read Deadly Scheme: Active;
  - every row with a proc-per-minute roll, once `RealPpm` had the game's drought factor and first-proc floor;
  - Ardeos's, once Devouring Flame's bonus per Engulfing Flames came from the game data's damage multiplier less one;
  - Gunde's, once Rend, Bloodbound Spirit's share, Owed in Blood, Massacre and Sundered Flesh followed the Blueprints of
    build 26320967;
  - Rime's, Ardeos's, Gunde's and Tariq's, for the merge of the main branch, PR #53 and PR #61 into the functional tests
    branch, and its fixes (Hunter's Focus and Ruby Storm on targeted offensive abilities, Ruby Storm's health scaling, The
    Vehement once per cast, Starfall Volley's snapshot haste);
  - Gunde's, for the merge of the main branch's Reign in Blood share at each hit and Oathshatter's falloff threshold from
    game data;
  - Gunde's and Mara's, once Martial Initiative came at the weapon ability's commit, before its hit, and carried 0.3 of
    its duration over at a refresh;
  - Ardeos's 1-target row, once Ardeos started a fight with 200 Cinders;
  - Tariq's, once Wild Swing had no misses or dodges;
  - Mara's 1-target row, once an auto attack ignored Cooldown Recovery;
  - Gunde's rows, once Gunde's feather and Owed in Blood changes of patch 5.2.0 and an auto attack's ignoring of Cooldown
    Recovery were in the engine;
  - Ardeos's, Gunde's and Tariq's, once a cooldown with a fraction of a millisecond left was ready at its end (ADR 0041);
  - Gunde's, once Gunde's swing was 1.0 s;
  - Gunde's and Mara's, once an auto attack swung during the global cooldown (ADR 0076).

## Consequences

- An engine change to a hero's rolls or mechanics changes that hero's pinned totals, and the rows are captured again.

## Code

- `tests/FellowshipSim.Tests/MonteCarloChunkTests.cs`: `MonteCarloChunkTests`
- `tests/FellowshipSim.Tests/MonteCarloParallelTests.cs`: `MonteCarloParallelTests.Fight_I_Has_The_Same_Total_At_Every_Degree_Of_Parallelism`
- `tests/FellowshipSim.Tests/MonteCarloSeedTests.cs`: `MonteCarloSeedTests.WeaponApl`,
  `MonteCarloSeedTests.Each_Seed_Gives_Its_Pinned_Totals`
