# 0195. A review groups its findings by entity and ranks them in the order of work

Status: Accepted

## Context

- One damage ID has several names ("Shatter Earth" and "Shatter Earth (quake)"), and one name has several damage IDs
  ("Fire Frogs").
- A review page shows the engine states of each finding's example issues. Many states share one aura.
- The default JSON encoder escapes '<'.

## Decision

- `IssueEntity` groups every check of one entity under one `Finding`, so a fix to that entity has one place in the review.
- `IssueEntity.Key` is the ID when nonzero, and the name otherwise.
- `FindingGroup` values are in the order of work of docs/REPLAY_ACCURACY.md. A review's findings are grouped and ranked
  in that order, and `ReplayFindings` ranks them within each group by the damage at stake. Every issue of a result is in
  exactly one finding.
- `FindingsSection` renders a table per `FindingGroup` with a row per finding, ranked as `ReplayFindings` ranks them.
  The engine states of the example issues are one JSON block listing each aura's name, log ID and modifiers once. The
  page's script draws a state when a row opens.
- `FindingsSection.StatesJson` has the layout `{"a": [[name, logId, [modifier, ...]], ...], "s": [state, ...]}`. Each state
  is `[time, message, hero, target, hit, cast]`, and each aura in a state is `[aura index, stacks, seconds left]`. The
  page's `Script` reads this layout.
- The JSON block sits in a script element and uses the default JSON encoder, so its text cannot close the script element
  early.

## Consequences

The block's encoder must escape '<'. A relaxed encoder lets the block text close its script element.

## Code

- `src/FellowshipSim.Engine/Replay/IssueEntity.cs`: `IssueEntity`, `IssueEntity.Key`
- `src/FellowshipSim.Engine/Replay/FindingGroup.cs`: `FindingGroup`
- `src/FellowshipSim.Engine/Replay/ReplayFindings.cs`: `ReplayFindings`
- `src/FellowshipSim.Engine/Replay/FindingsSection.cs`: `FindingsSection`, `FindingsSection.StatesJson`
