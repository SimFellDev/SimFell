# 0133. BuildOnlyHero lets a build of an unmodelled hero be edited without a sim

Status: Accepted

## Context

`Catalog` finds heroes by reflection over classes with a parameterless constructor. Game data has records, talent trees,
main stats and weapons for heroes the engine has no class of.

## Decision

`BuildOnlyHero` is a hero the engine does not have yet. It takes its `GameHeroRecord`, talent tree, `MainStat` and weapon
names from game data through `BuildHeroes`, and it has no abilities. A build of it can be edited, saved and shared but not
simulated. Its only constructor takes parameters, so `Catalog` never lists it.

## Code

- `src/FellowshipSim.Core/Import/BuildOnlyHero.cs`: `BuildOnlyHero`
