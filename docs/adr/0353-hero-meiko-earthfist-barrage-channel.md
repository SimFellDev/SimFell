# 0353. EarthfistBarrage is a fixed-period channel with no cooldown that holds the global cooldown

Status: Accepted

## Context

- Earthfist Barrage is ability 1112, a 1 second channel. Combat logs (7Zmfx9gq6HjvThzc fight 2) have it cast 2.4 to 11
  seconds apart (237.301, 239.672, 242.543, 250.895), against the game data's 45 second cooldown.
- Combat logs (27 fights) put its 5 hits 0.04, 0.27, 0.54, 0.77 and 1.01 seconds after every cast, at every Haste. All
  5 are logged under 1112.
- Combat logs (27 fights) have the next Combo Builder 1.0 s or more after the cast.
- Hero 13's Spirit text: a Spirit Refund on a charge's consumption gives the charge back and Rising Spirit. Combat logs
  (16 fights): 544 of 2,232 Stormfall consumptions came back with Rising Spirit at the consumption, and 189 of 937
  Earthfall consumptions came back with Rising Spirit 1.0 s after the Earthfist Barrage cast (its channel's end).

## Decision

- `EarthfistBarrage` sets a channel of `AbilityChannelTime` and `AbilityChannelTick` and no cooldown.
- `EarthfistBarrage.ChannelTickPeriodFor` returns `AbilityChannelTick` × (1 + Haste), undoing the channel's hasted period
  so the punches keep `AbilityChannelTick` at every Haste.
- `EarthfistBarrage.Strike` moves `GlobalCooldownEndTime` to the channel's end when it ends earlier.
- `Meiko.ConsumeCharge` rolls the Spirit Refund `refundAfterSeconds` after the consumption. `EarthfistBarrage.Strike`
  passes `AbilityChannelTime`, and `LashingStormkick.Strike` uses the default 0.

## Code

- `src/FellowshipSim.Core/Heroes/Meiko/Abilities/EarthfistBarrage.cs`: `EarthfistBarrage.ChannelTickPeriodFor`,
  `EarthfistBarrage.Strike`
- `src/FellowshipSim.Core/Heroes/Meiko/Meiko.cs`: `Meiko.ConsumeCharge`
