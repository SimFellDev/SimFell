# 0149. Casts, channels, auras and health in the replay

Status: Accepted

## Context

The replay takes its casts from the log. Server frames and latency put a logged cast before the end of the engine's
global cooldown at times. An enemy's arrival is known only from its first event in the log. A channel's stop is logged
shortly into its server frame, and that frame's tick does not happen: in 15 Rime fights of patch 0.5.0.0, Freezing
Torrent ticks the engine had within a frame before a logged stop have no log tick, and ticks earlier in the frame have
one. Events of one server tick are logged a few milliseconds apart, and an aura a proc applies appears in the log after
the roll.

Bursting Ice (1031) needs its target to pass the alignment filters at the cast's end. Otherwise the game cancels the
ability before the commit of its cooldown and its one application, 1395. In 15 Rime fights some completed Bursting Ice
casts apply no 1395 to their living target, and in some of them the next Bursting Ice begins inside its cooldown
(4Ln6PQZCRzc7Wpta fight 78 @ 252.915, D1fBhVPkwYKXWbpr fight 1 @ 123.825, GWChJ8P7tn6fHgV3 fight 22 @ 320.357).

The game swings an auto attack on a server frame, so a logged swing is up to one frame before or after the swing time
from the previous logged swing. Between swings at one Haste, in three Helena fights (1p7AXmHfwV9CYMxR fight 30,
Prvc4XmbdHBaVRKy fight 12, xkGbdm8aNDwTcgjF fight 17), the offset at the 1st percentile is 25-30 ms late and at the 98th
25-30 ms early. A server frame is 33.3 ms.

## Decision

- `ReplayOptions.FreeDiceSeed` selects free dice. The engine rolls its own crits, procs and damage spread with this
  seed, the log has only the casts, enemies and situational auras, and the replay compares nothing step by step
  (`FreeDiceReplay`).
- `ReplayOptions.ForceCasts` casts everything the log casts, one for one. A cast the engine would refuse (cooldown,
  resources, global cooldown, still casting) is made anyway and listed as forced, and the step does not fail.
- `ReplayOptions.CastProofDebuffIds` maps an ability to the log ID of the debuff a completed cast applies: Bursting Ice
  to `LogIds.Effect` of its debuff effect. A cast the log completes with no application of that debuff by the player
  within a server frame is cancelled at its completion.
- `ReplayOptions.GlobalCooldownToleranceSeconds` (0.1) lets a cast come this long before the engine's global cooldown
  ends.
- `ReplayOptions.SwingToleranceSeconds` (`PeriodicEffect.ServerFrameSeconds`, 1/30) lets an auto attack
  (`Ability.IsAutoAttack`) swing this long before the engine's swing time ends. `ReplayDriver.ReadyEarlySwing` readies the
  swing, so the next swing's time starts at the logged swing. An earlier swing is forced: it is evidence of Haste the
  replay misses.
- `ReplayOptions.EnemyAriseLeadSeconds` (0.1): enemies join this long before their first event in the log.
- `ReplayOptions.ChannelStopLeadSeconds` (0.010): a channel stops this long before its endchannel event.
- `ReplayOptions.SameTickSeconds` (0.005) is the most two events of one server tick are logged apart.
- `ReplayOptions.ProcAuraWindowSeconds` (0.1) lets an aura a proc applies appear this long after the roll.
- `ReplayOptions.AuraToleranceSeconds` (0.1) lets aura state differ from the log by event order within this window.
- `ReplayOptions.HealthCorrectionShare` (0.05): when the engine's health is further from the log's than this share of
  the log's max health, `HealthReplay` sets it to the log's and counts a correction. This share is the package's rule
  for the replay of damage taken (WP10).

## Code

- `src/FellowshipSim.Engine/Replay/ReplayModel.cs`: `ReplayOptions.FreeDiceSeed`, `ReplayOptions.ForceCasts`,
  `ReplayOptions.CastProofDebuffIds`, `ReplayOptions.GlobalCooldownToleranceSeconds`,
  `ReplayOptions.SwingToleranceSeconds`,
  `ReplayOptions.EnemyAriseLeadSeconds`, `ReplayOptions.ChannelStopLeadSeconds`, `ReplayOptions.SameTickSeconds`,
  `ReplayOptions.ProcAuraWindowSeconds`, `ReplayOptions.AuraToleranceSeconds`, `ReplayOptions.HealthCorrectionShare`
- `src/FellowshipSim.Engine/Replay/ReplayDriver.cs`: `ReplayDriver.ReadyEarlySwing`
- `src/FellowshipSim.Engine/Replay/HealthReplay.cs`: `HealthReplay`
