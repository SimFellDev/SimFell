# 0354. LashingStormkick heals once per kick over the hits the kick landed

Status: Accepted

## Context

"Lashing Stormkick heals you for 50% of the damage it deals." The log has one heal of 0.5 × the damage of each kick over
every enemy it struck, logged under 1106 with no crit. Combat logs have 97 heals in 7Zmfx9gq6HjvThzc fight 2 and 106 in
GXFz3pZ94aQr2chV fight 3 at a median of 0.5000 of the kick's damage at their timestamp, and 50 more in
GXFz3pZ94aQr2chV fight 3 at 0.5000 of Perfect Storm's kick (2310).

Combat logs record each Perfect Storm proc as a cast of ability 2310 ("Lashing Stormkick" in the logs) at the Lashing
Stormkick that procced it (7Zmfx9gq6HjvThzc fight 2 @ 25.481). Perfect Storm's kick comes 0.4 s after the Lashing
Stormkick cast and is of the same cast for the heal.

A kick's hits straddle up to 3 ms, and its log heal is at the last of them. Over the Meiko slices of patch 5.2.0,
2,849 of the 2,890 heals are half the kick hits of the 4 ms up to the heal, times The Mystic's multiplier (ADR 0095),
within 1% (`LashingStormkickHealLogTests`).
On patch 0.5.0.0, 2,568 of 2,992 were half those of the 34 ms up to it. In a replay the hits land at their log times,
after the `Kicked` event.

## Decision

- `LashingStormkick` subscribes `Landed` to its own damage ID and to `PerfectStorm.DamageId`, and sums the damage and
  count of each kick's hits, Perfect Storm's kick included.
- In a sim the hits land inside `LashingStormkick.Kick`, which heals `HealDamageShare` (0.5) × their damage after them.
- In a replay (`Meiko.FollowsLog`) the hits landed inside `Kick` are the kick's first, so `Kick` calls `GatherHeal`, as
  `Landed` does for a hit landing later. `GatherHeal` schedules one heal `ReplayHealGatherSeconds` (0.004) later over
  every hit landed by then.
- `LashingStormkick.Strike` records whether the cast consumed Stormfall before `Kick`, so Perfect Storm's kick 0.4 s
  later reports the same cast's Stormfall.
- `LashingStormkick.KickLanded` fires with each heal: the hits landed (a kick's own and Perfect Storm's) and whether the
  cast consumed Stormfall (Whipping Apex).
- `PerfectStormStrike` is ability 2310 so the log's casts of it have an ability. The Perfect Storm talent deals the
  hits, so `PerfectStormStrike.Execute` is empty. `PerfectStormStrike.CanCast` is false, so an action list never casts it:
  an instant cast with no cooldown, no cost and no global cooldown would repeat without end at one time of the fight. A
  replay casts by force.

## Code

- `src/FellowshipSim.Core/Heroes/Meiko/Abilities/LashingStormkick.cs`: `LashingStormkick.HealDamageShare`,
  `LashingStormkick.ReplayHealGatherSeconds`, `LashingStormkick.KickLanded`, `LashingStormkick.Landed`,
  `LashingStormkick.Strike`, `LashingStormkick.Kick`, `LashingStormkick.GatherHeal`
- `src/FellowshipSim.Core/Heroes/Meiko/Abilities/PerfectStormStrike.cs`: `PerfectStormStrike.Execute`,
  `PerfectStormStrike.CanCast`
