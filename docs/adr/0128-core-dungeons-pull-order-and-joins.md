# 0128. Pull run order and pull joins

Status: Accepted

## Context

A dungeon's text names a pull's start through `chain_with` and another pull's enemies joining it through `pull_with`,
with one trigger at most. A `pull_with` trigger on health or deaths can stay unmet while the pull's enemies die, and
`chain_with` and `pull_with` references can form a cycle.

## Decision

- `DungeonProfile.RunOrder` lists the pulls that run on their own in the order of `Pulls`, with each pull that has
  `chain_with=X` right after the run with pull X. A pull another pull takes in through `pull_with` runs inside its host.
  `RunOrder` returns null when a reference is circular.
- `PullJoin` takes pull `Pull`'s enemies in at one trigger at most: `OffsetMs` after the pull starts, the pull's own
  enemies' average health falling to `OffsetPct` percent, `AfterDeaths` of the pull's own enemies dead, or
  `AfterDeathsTotal` of the enemies in combat for the pull dead, pulls joined before included. With no trigger the
  enemies join as the pull starts.
- A join whose trigger has not come triggers as the run's last enemy dies, once none is in combat and none is still to
  enter (`DungeonFight.JoinNow`).

## Code

- `src/FellowshipSim.Core/Dungeons/DungeonProfile.cs`: `DungeonProfile.RunOrder`
- `src/FellowshipSim.Core/Dungeons/PullJoin.cs`: `PullJoin`
- `src/FellowshipSim.Core/Engine/DungeonFight.cs`: `DungeonFight.JoinNow`
