# 0177. A replay script infers cancels and drops lone casts from the player's cast events

Status: Accepted

## Context

- The log has no cancel event. A `begincast` that never completes was cancelled, at an unknown moment.
- An action used while casting without breaking the cast (an off-GCD spell) is known as such only once the cast
  completes.
- A `cast` event with `Fake` set is a duplicate activation marker the log writes beside a `begincast`.
- The game logs a lone `cast` event right before the same ability's `begincast` when a press does not go through:
  Chronoshift `cast` @ 124.882, then its `begincast` @ 125.047.

## Decision

- `Builder.AddPlayerActions` places `cancel_cast` at the player's first action after the open cast began, with
  `inferred_time` true.
- A `begincast` open longer than `MaxCastWindowMs` (6000 ms) at a `cast` of another ability is abandoned and cancelled.
- `AddPlayerActions` skips a `cast` event with `RawEvent.Fake`.
- `Builder.IsLoneCast` finds a `begincast` of the same ability within `LoneCastBeforeBeginCastMs` (500 ms) in the next
  `LoneCastLookahead` actions. Such a `cast` goes into `ignored_casts` and adds no command.
- An instant cast while a cast is open adds a `cast` command. The engine decides whether the ability may be used while
  casting.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayScriptBuilder.cs`: `Builder.AddPlayerActions`, `Builder.IsLoneCast`,
  `ReplayScriptBuilder.MaxCastWindowMs`, `ReplayScriptBuilder.LoneCastBeforeBeginCastMs`,
  `ReplayScriptBuilder.LoneCastLookahead`
