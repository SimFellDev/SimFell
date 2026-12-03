# 0360. Frost Swallows: one attack under two log IDs, Flight of the Navir's five circling swallows, and their targets

Status: Accepted

## Context

- Ability 1033 text: "Rime commands Frost Swallows to attack her target." Every Winter Orb sends these swallows, as does
  Cascading Blitz, and each hit scales with Spirit.
- Flight of the Navir's circling swallows are the same attack. Combat logs report their hits under effect 1365.
- Combat logs: a sent circling swallow comes back when it hits. A Cold Snap cast while a Freezing Torrent swallow is
  still flying sends one fewer (yMAZVJL9hTpFjqbC fight 7 @ 51.956).
- Combat logs: every Freezing Torrent tick, the partial one too, sends a circling swallow at an enemy of its choosing
  (yMAZVJL9hTpFjqbC fight 7 @ 49.522: a hit per tick; @ 34.229: one per tick until Flight of the Navir ends).
- Tooltip: Ice Blitz's duration is extended each time a Frost Swallow hits an enemy, Flight of the Navir's swallows
  included.
- Cascading Blitz tooltip: you conjure a Frost Swallow to attack your target. In a replay the player briefly had another
  target at times, and the log's swallow follows that target.

## Decision

- `FlightOfTheNavir.CirclingSwallows` derives from `FrostSwallows`, with `LogIds.Effect(FlightOfTheNavir.SwallowDamageEffectId)`
  (1365) as its damage log ID.
- `CirclingSwallows.Available` is `FlightOfTheNavir.SwallowCount` (5) less the swallows in flight. A swallow's
  `onLanded` returns it.
- `FlightOfTheNavir.CommandSwallows` (Cold Snap) reads `Swallows.Available` once before its loop. A swallow that lands at
  once is not sent again by the same command.
- `FreezingTorrent.OnChannelTick` calls `FlightOfTheNavir.CommandSwallow` on every tick, before the tick's damage. The
  swallow's target comes from `IOutcomeSource.ChooseTarget`.
- `IceBlitz.Connect` extends `IceBlitz.Buff` by `IceBlitz.ExtensionPerSwallowSeconds` on each `Hit` of both the
  `FrostSwallows` ability and `FlightOfTheNavir.Swallows`.
- `CascadingBlitz.Bind` picks each swallow's target through `IOutcomeSource.ChooseTarget` with the Anima's source as
  `preferred`.

## Code

- `src/FellowshipSim.Core/Heroes/Rime/Abilities/FrostSwallows.cs`: `FrostSwallows`
- `src/FellowshipSim.Core/Heroes/Rime/Abilities/FlightOfTheNavir.cs`: `FlightOfTheNavir.SwallowDamageEffectId`,
  `FlightOfTheNavir.CommandSwallows`, `FlightOfTheNavir.CommandSwallow`, `FlightOfTheNavir.CirclingSwallows`
- `src/FellowshipSim.Core/Heroes/Rime/Abilities/FreezingTorrent.cs`: `FreezingTorrent.OnChannelTick`
- `src/FellowshipSim.Core/Heroes/Rime/Abilities/IceBlitz.cs`: `IceBlitz.Connect`
- `src/FellowshipSim.Core/Heroes/Rime/Talents/CascadingBlitz.cs`: `CascadingBlitz.Bind`
