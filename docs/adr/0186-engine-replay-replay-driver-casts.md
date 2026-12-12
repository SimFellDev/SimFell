# 0186. ReplayDriver casts each logged press as the game resolved it

Status: Accepted

## Context

- A press the log begins with a begincast shows a cast bar.
- Every cast in a sim acts on the current target.
- A cast still in progress in the engine when the player acts again finished in the game.
- A cast the log completes without the debuff it applies (`ReplayOptions.CastProofDebuffIds`) ended at its completion
  with nothing done.
- The log's complete_cast time includes the player's latency.
- A begin_cast the log never completes, refused because the ability is not ready (global cooldown or cooldown), is a
  press that did nothing. Pressing Chronoshift again as its channel ends is one.
- Game data: the server's ability queue is flushed when the ability ends, inside Bursting Ice's period callback, and the
  cast is logged after the pulse.

## Decision

- `StartCast` holds a begincast press down (`Ability.Held`).
- A cast the log records with no target (target -1) acts on the current target.
- A cast with no target of an ability with `Ability.HealsAnAlly` is a cast on the member the log's cast heals, when it
  heals (`LoggedHealCasts.HealedPlayer`).
- A cast still in progress in the engine when the player acts again is completed, or forced with `ForceCasts`.
- A cast the log completes without its proof debuff is cancelled at the log's completion time.
- A cast completes at the log's complete_cast time (`SimulationContext.SetCastCompletion`).
- `CheckedCast` records a step note for a never-completed begin_cast refused for readiness, and skips the cast.
  `UncheckedCast` reads readiness from the refusal's `CastRefusalKind`: `Cooldown` or `GlobalCooldown`.
- `QueueFlushingTimer` finds the period timer of the damage over time whose tick the log has in this cast's server frame,
  when that tick ended an ability of the hero (`Hero.QueueFlushingTick`). The cast then starts in that timer's last tick.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayDriver.cs`: `ReplayDriver.StartCast`, `ReplayDriver.CheckedCast`,
  `ReplayDriver.UncheckedCast`, `ReplayDriver.QueueFlushingTimer`
