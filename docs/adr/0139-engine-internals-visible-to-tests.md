# 0139. FellowshipSim.Engine makes its internals visible to FellowshipSim.Tests for the raw event decoder

Status: Accepted

## Context

The replay's raw event decoder (`RawEvent`, `RawEvents`, `RawEventType`) is internal to FellowshipSim.Engine.
`RawEventTests` reads the members of each decoded event. Its event JSON has the fields of the three files of the event
inventory, 1cAfr4DvZKzMqV76 fight 10 and two more, for the party's events: `heal`, `absorbed`, a shield's `absorb` and
an enemy's `melee` cast.

## Decision

`FellowshipSim.Engine.csproj` has `InternalsVisibleTo` for FellowshipSim.Tests.

## Code

- `src/FellowshipSim.Engine/FellowshipSim.Engine.csproj`: `InternalsVisibleTo`
- `src/FellowshipSim.Engine/Replay/RawEvent.cs`: `RawEvent`
- `tests/FellowshipSim.Tests/RawEventTests.cs`: `RawEventTests`
