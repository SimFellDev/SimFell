# 0372. Hammer Storm's spins

Status: Accepted

## Context

- Combat logs (3 Tariq fights, 229 channels): the first spin comes one server frame after the cast, and there are
  `HammerStorm.MaxSpins` (3) spins in all.
- Combat logs (fXyzwGcQkTrLD34R fight 4 @ 23.36): each later spin comes on the server frame after the cast plus one
  hasted spin period per spin. The period counts from the cast, not from the first spin.
- Combat logs (`tests/ReactionTimeTests`, 16 Tariq fights, 378 channels): the next cast comes shortly after the channel
  ends, mostly within a server frame, as after a cast time. After Rime's Freezing Torrent the next cast comes later.
- The spins come after the cast has resolved, and they keep the cast's Focused Wrath and Schism bonuses and its crit
  chance.

## Decision

- `HammerStorm` sets `ChannelTicksOnStart`: the channel's first tick is the first spin.
- `HammerStorm.OnChannelTick` spins on the first tick alone and schedules each later spin at the cast time plus k
  hasted spin periods. `HammerStorm.Execute` fixes the period as `AbilityChannelTick / (1 + haste)`. A spin of a
  clipped channel or an earlier channel does nothing.
- `HammerStorm` sets `ChannelQueuesNextCast`.
- `HammerStorm.Execute` keeps the cast's damage multiplier (`FocusedWrath.Spend` times `CastDamageMultiplier`) and the
  cast's crit chance, and `HammerStorm.Spin` deals every spin with them.

## Code

- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/HammerStorm.cs`: `HammerStorm` constructor, `HammerStorm.Execute`,
  `HammerStorm.OnChannelTick`, `HammerStorm.OnChannelEnd`, `HammerStorm.Spin`
