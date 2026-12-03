# 0052. Domain types take their identity from game data and log fields

Status: Accepted

## Context

A FellowshipLogs fight has a `gameZone` ID. The game tags a training dummy with `ActorTypeTags.TrainingDummy`. A hero
record's base attributes have a parry chance above 0 for the tanks and the melee damage dealers alone.
`FellowshipSim.Codex.Generators` writes one `<Name>GameDungeon` class for each dungeon record.

## Decision

- `GameDungeon.Id` is a FellowshipLogs fight's `gameZone` ID.
- `GameDungeon.All` has one instance of each `<Name>GameDungeon` class. A dungeon class therefore has no state of a
  fight.
- `GameHeroRecord.Melee` is true for a hero with a parry chance above 0.
- `EnemyTarget.IsTrainingDummy` is true for a training dummy, the game's `ActorTypeTags.TrainingDummy`.

## Code

- `src/FellowshipSim.Core/Domain/GameDungeon.cs`: `GameDungeon.Id`, `GameDungeon.All`
- `src/FellowshipSim.Core/Domain/GameHeroRecord.cs`: `GameHeroRecord.Melee`
- `src/FellowshipSim.Core/Domain/EnemyTarget.cs`: `EnemyTarget.IsTrainingDummy`
