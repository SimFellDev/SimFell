# 0044. AuraContainer: cached stat folds, expiry and hasted timers

Status: Accepted

## Context

Every stat read folds the auras' modifiers, and every read of the auras first checks for expired auras. Many hasted timers
start and stop each second, and adding or removing an event handler copies the handler list. A timer reads haste at its own
fight's time. The game ends a timed aura on the server frame after its duration runs out: across 10 Rime logs auras last
longer than their duration by less than a full frame, so by half a frame on average.

## Decision

- Only `AuraContainer` sets `Aura.AppliedAt`, `ExpiresAt`, `Stacks` and the gain fields, so it can cache its folds and next
  expiry.
- Each stat has a version. It changes when an aura with a modifier of that stat is added or removed, or changes its stacks
  or values, and the stat's cached fold is then rebuilt. A refresh or extension that changes only the expiry keeps every
  fold.
- `_nextExpiry` is never later than the earliest expiry. `CleanExpired` is aggressively inlined and scans the auras only
  once `_nextExpiry` has come.
- `RunOut` keeps its list of run-out auras (`_expired`) for the next scan, unless a removal's handlers start a scan of their
  own.
- `AuraContainer.RunOutIn` makes the auras run out in events of the fight, each at its expiry, so a change an expiry makes
  (haste, a cooldown's rate) happens at that time. Without it an aura runs out at the next read of the auras.
- Hasted timers are in a list (`_timers`), and each re-reads haste on every aura change.
- `AuraContainer.ClearTimers` runs at the start of a new fight. A stale timer would expire this fight's auras at the end
  time of the last fight.
- `NotifyTimers` acts only for an aura with a haste modifier. It updates the timers present when it starts: a timer started
  meanwhile reads haste itself, and finished timers leave the list only between updates.
- `AuraContainer.OnGained` is raised when an aura is applied, stacked or refreshed, and when an aura loses a stack on
  expiry with its duration restarting (`AuraDef.ExpiryRemovesOneStack`). Its arguments are the aura, the stacks before and
  the time.
- `AuraContainer.ExpiryLagSeconds` is 1/60 s and is added to every timed aura's expiry.
- `AuraContainer.Apply` replaces an existing aura of other values (a bonus recomputed from current stats) with the new
  definition.
- `AuraContainer.Membership` changes when an aura is added, removed or replaced by one of other values. Between two
  changes `FindActive` finds the same aura for a name.
- `_bySlot` holds the auras by their key's slot, so a read by definition hashes no string.
- `AuraContainer.Active` returns the dictionary's `ValueCollection`, so a `foreach` over it allocates no enumerator.

## Code

- `src/FellowshipSim.Core/Domain/Aura.cs`: `Aura.ExpiresAt`, `AuraContainer.CleanExpired`, `AuraContainer.RunOut`,
  `AuraContainer.RunOutIn`, `AuraContainer.ClearTimers`, `AuraContainer.NotifyTimers`, `AuraContainer.OnGained`,
  `AuraContainer.ExpiryLagSeconds`, `AuraContainer.Apply`, `AuraContainer.Membership`, `AuraContainer.Active`
