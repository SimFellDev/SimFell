# 0178. A replay takes the members and enemies an area effect reaches from the log

Status: Accepted

## Context

- Who stands in an area heal and where the enemies stand are positions, not rolls.
- Combat logs (`EntropicBurstLogTests`, six Aeona slices): Entropic Burst's eruption logs one line on each enemy it
  reaches, within a few milliseconds.
- The log names no target for any cast of Twilight Skybolt (156) or Temporal Barrage (1926): target -1 on every one over
  the nine Aeona slices of `Heroes/Aeona/NOTES.md`.
- Temporal Barrage's Relay heals of 1926 come in the frame of their hit (PFtrX9RZJxmv1QfT fight 2 @ 16.270: a heal of 767
  and a hit of 697). A damaging cast's first event has a hit beside it.
- Over the nine slices, 87 of 772 Temporal Barrage casts and 77 of 830 Twilight Skybolt casts heal.
- Free dice replays one script many times on several threads.

## Decision

- `FreeDiceOutcomeSource.SelectMembers` picks the members of an area heal or absorb the log's events of its ID name now,
  as `LogOutcomeSource.SelectMembers` does. Each member takes one unclaimed log heal. With no log event of the ID now, the
  members are the sim's draw.
- `FreeDiceOutcomeSource.SelectApplicationTargets` returns the enemies the log's application lines of the effect name now,
  as `LogOutcomeSource.SelectApplicationTargets` does.
- `LoggedApplications` holds the player's `applydebuff`, `applydebuffstack` and `refreshdebuff` lines of one effect on
  enemies (`IOutcomeSource.SelectApplicationTargets`). One application takes the unclaimed lines of the cluster nearest
  the engine's moment within `ReplayOptions.AuraToleranceSeconds`: the lines within `ReplayOptions.SameTickSeconds` of
  that line, one per enemy.
- `LoggedHealCasts` finds the log's casts of an ability with `Ability.HealsAnAlly` that heal. A cast heals when the first
  of the player's events of its ability's ID, from the cast to the next cast of it, is a heal with no hit of that ID in
  the heal's server frame.
- `LoggedHealCasts` builds its event tables once per script and ability.

## Code

- `src/FellowshipSim.Engine/Replay/FreeDiceOutcomeSource.cs`: `FreeDiceOutcomeSource.SelectMembers`,
  `FreeDiceOutcomeSource.SelectApplicationTargets`
- `src/FellowshipSim.Engine/Replay/LoggedApplications.cs`: `LoggedApplications`
- `src/FellowshipSim.Engine/Replay/LoggedHealCasts.cs`: `LoggedHealCasts`
