# 0165. LogAuraTimeline reads the player's aura state from the log

Status: Accepted

## Context

- The log has no stack number for the return of an inhibited effect (`InhibitedAuras.StackNotLogged`).
- An aura whose first logged event is its removal was already up as the fight began, carried over from an earlier pull.
- One server frame's logging spreads over 0.005 s.
- The log writes a new instance's application before the old instance's removal at times. Combat logs, 26 Sylvie slices
  of patch 0.5.1.0: a Fluttercall: Heal cast on members who all hold a Pink Flutterfly logs applybuff then removebuff of
  1001445 on each, and the ticks go on (1,122 of 1,128 such pairs on the Sylvie player in 25 slices; 3nm4cBv9ACQw7THd
  fight 7 @ 27.116 and 45.881, mThk4v1f8WGbBd7Q fight 1). Of the 62 pairs of other IDs (absorbs taken in the frame,
  Focused Haste) none ticks after.

## Decision

- `engineStacks` gives the engine's stacks of an aura by log ID. Until the log's next number after an inhibited
  effect's return, the timeline state reads as the engine's stacks.
- `playerTicks` (periodic heals and hits on the player) feed `WithoutReplacedRemovals`.
- An aura whose first logged event is its removal has an initial stack count of 1.
- `ReplacedRemovalSeconds` is 0.005 s, the window between an application and the removal of the old instance it
  replaces.
- `WithoutReplacedRemovals` drops a removal within `ReplacedRemovalSeconds` after an application of the same ID from the
  same source, when a tick of that ID from that source on the player follows before the aura's next event.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayDriver.cs`: `LogAuraTimeline` constructor,
  `LogAuraTimeline.ReplacedRemovalSeconds`, `LogAuraTimeline.WithoutReplacedRemovals`, `LogAuraTimeline.StacksAt`
