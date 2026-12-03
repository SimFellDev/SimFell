# 0318. Test fixtures come from named logged fights, and each test setup fits the engine's rules

Status: Accepted

## Context

- `Fixtures/ardeos_character.json` is the Ardeos of report yMAZVJL9hTpFjqbC fight 7, as the replay imported it.
- The Rime fixture's weapon is Asha's Chronoshift Spire. Voidbringer's Touch is another weapon's ability.
- FellowshipLogs gives gear from build 0.5.0 on with two relics with no `"set"` field, each relic item ID naming a
  passive.
- `MonteCarloSimulator` with a hero factory builds the hero the factory returns. Parallel iterations with one hero
  instance share it.
- A simulated hit rolls the engine's damage spread.
- A combat-log resource reading of 1 Energy is 100: the amount is energy x 100, at most 200 x 100.
- A FellowshipLogs run of `difficultyLevel` 82 is in no row of the game's difficulty table:
  `DifficultyScaling.WithDifficulty` returns null, and the dungeon import refuses it.

## Decision

- `ArdeosTalentSmokeTests.BaseTalents` are the talents of the Ardeos in yMAZVJL9hTpFjqbC fight 7, and its runs read
  `Fixtures/ardeos_character.json`.
- `ArdeosTalentSmokeTests` runs one thread (`degreeOfParallelism: 1`), because the simulator builds the one hero of the
  test method.
- `AplFightTraceTests` traces `voidbringers_touch` on the Rime fixture, so `trace.Lines[0].InBuild` is false.
- The Sylvie build of `BuildOnlyHeroTests` has talents [176, 32]: 1a is Nettle to the Petal (2 points) and 2a is
  Bloomin' Boomshrooms (1 point).
- `CharacterReaderTests.Combatant` is gear in the 0.5.0 form.
- The dungeon pull of `BossFightTests` lasts 60 s, so each pull lasts as long as the training dummy fights it is compared
  with, and hit points follow that 60 s pull.
- `AmethystSplintersTests` accepts a ratio of the partial tick to the full tick of 0.4 to 0.62, for the damage spread.
- `DefensiveProcTests` proves Venomous Delight by a jump of 10 Energy at once, beyond the 25 Energy a second the hero
  regenerates, with log readings in hundredths.
- `DungeonAffixLogTests` skips a fight whose `difficultyLevel` has no row of the difficulty table.

## Code

- `tests/FellowshipSim.Tests/ArdeosTalentSmokeTests.cs`: `ArdeosTalentSmokeTests.BaseTalents`,
  `ArdeosTalentSmokeTests.Run`
- `tests/FellowshipSim.Tests/AplFightTraceTests.cs`: `AplFightTraceTests`
- `tests/FellowshipSim.Tests/BuildOnlyHeroTests.cs`: `BuildOnlyHeroTests.Sylvie`
- `tests/FellowshipSim.Tests/CharacterReaderTests.cs`: `CharacterReaderTests.Combatant`
- `tests/FellowshipSim.Tests/BossFightTests.cs`: `BossFightTests`
- `tests/FellowshipSim.Tests/AmethystSplintersTests.cs`: `AmethystSplintersTests`
- `tests/FellowshipSim.Tests/DefensiveProcTests.cs`: `DefensiveProcTests`
- `tests/FellowshipSim.Tests/DungeonAffixLogTests.cs`: `DungeonAffixLogTests`
