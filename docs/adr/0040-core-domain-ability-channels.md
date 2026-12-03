# 0040. Ability channel ticks and the cast after a channel

Status: Accepted

## Context

A channel's tick period is unhasted in game data, and haste at the channel's start shortens it. Freezing Torrent's partial
final tick comes even when less than a server frame of a period is left. A cast pressed during Hammer Storm's channel fires
as the channel ends, as after a cast time. Every other channel ends with nothing queued, and the player reacts.

## Decision

- `Ability.ChannelTickPeriodSeconds` is the unhasted seconds between channel ticks. Haste at the channel's start shortens it.
- `Ability.HasChannelTicks` is true for a channel with ticks. An action list's `ticks` of a channel counts them.
- `Ability.ChannelFinalTickAlways` makes the partial final tick come with less than a server frame of a period left
  (Freezing Torrent).
- `Ability.ChannelQueuesNextCast` lets a cast queue during the channel and fire as it ends (Hammer Storm). Without it the
  next cast waits for the player's reaction (`Engine.ReactionDelays`).

## Code

- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.ChannelTickPeriodSeconds`, `Ability.HasChannelTicks`,
  `Ability.ChannelFinalTickAlways`, `Ability.ChannelQueuesNextCast`
