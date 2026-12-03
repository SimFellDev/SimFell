# 0162. Hit matching windows of the exact replay

Status: Accepted

## Context

The exact replay pairs each engine hit with a log hit. The game's server frames, server tick quantization and projectile
travel put a log hit's time and amount off the engine's.

- The game's damage spread is uniform, plus or minus 0.10 of the average roll.
- A partial final tick's fraction depends on where the game's server frames fall.
- Small hits are rounded to integers.
- A pulse on many enemies is logged over a few milliseconds, and separate pulses land at least a server frame apart
  (Y4wpb2f3gc8LqJDX fight 25, Gunde).
- A Multishot's arrows land over a longer window, and its casts come a global cooldown apart (fXyzwGcQkTrLD34R fight 4,
  pWmcV42K39GHTLQX fight 23).
- Prickly Vine's throw is one projectile at one enemy: game data `BP_Mosse_ProjectileTurret` `FireProjectile` 1527 to
  1620 calls `SpawnProjectile` once, and the projectile applies effect 1440 to its one target handle. In the 21 Sylvie
  slices, 1,889 groups of two enemies and 38 of three fall within `HitGroupSeconds`. Over the 18 current-patch fights
  with each hit a group of its own, the exact replay pairs 66,780 vine hits in place of 66,144, with 2,020 engine-only
  hits in place of 2,636.
- Chain Lightning lands at the engine's time, and a free Chain Lightning's chain a fixed delay later
  (q3y7pWgXrjN2dftw fight 12).
- Mara's Arachnid Assault has no travel (23 Mara fights). A shadowy clone's next sweep starts shortly after its last
  hit, and a sweep skips a frame at times. With `HitLateSeconds`, a clone's last hit took the next sweep's or the next
  cast's hit (3M2vWr8taxVfTQFY fight 53 @ 172.949, T2qLPpmMkrAtJ9B1 fight 18 @ 182.831).
- Mara's Skittering Blades has no travel (23 Mara fights). Its latest hit lands shortly after its cast. With
  `HitLateSeconds`, a cast with no hit took the next cast's hits (T2qLPpmMkrAtJ9B1 fight 18 @ 1139.361).
- Rime's Frost Bolt (1029) has completed casts with no hit on a living target, and the counter of The Vehement (effect
  3194) skips them (4Ln6PQZCRzc7Wpta fight 77 @ 116.780, fight 78 @ 1311.371, GWChJ8P7tn6fHgV3 fight 22 @ 597.179,
  Rzg1nQNHpm2fhYtB fight 23 @ 981.460; 15 Rime fights). Aeona's Time Shard (1889) is the same: 3ZFzwxmn4JaYqR12 fight 1
  has 11 of 403 completed casts with no hit on a living target, and zgxBpVKw2m71cDdk fight 5 has them @ 52.188 and
  404.531.
- In 1cAfr4DvZKzMqV76 fight 10, of the absorbed events on the Xavian player (107), 5,761 have a hit of their attacker
  and ability at their timestamp and 428 within 50 ms. On the Vigour player (106), the counts are 2,238 and 207.

## Decision

- `ReplayOptions.DamageSpread` is 0.10, the game's uniform spread.
- `ReplayOptions.PartialTickFractionTolerance` (0.1) lets a partial final tick's damage differ from the engine's by this
  fraction of a full tick on top of the spread.
- `ReplayOptions.DamageAbsoluteTolerance` (1.0) is absolute slack for the integer rounding of small hits.
- `ReplayOptions.HitEarlySeconds` (0.15) lets a log hit land this long before the engine hit, for server tick
  quantization. `ReplayOptions.HitLateSeconds` (2.0) lets it land this long after, for projectile travel.
- `ReplayOptions.HitLateSecondsById` gives damage IDs with no travel a late window of 0.25 in place of `HitLateSeconds`:
  Chain Lightning's damage effect, Arachnid Assault, Skittering Blades and Stealth Skittering Blades. A longer window
  lets an engine hit with no log hit of its own take a later cast's. Any window from the latest landing to the next
  cast's hits keeps such a cast off them, and Arachnid Assault's window is the same as Skittering Blades'.
  `ReplayOptions.LateSecondsOf` reads the window of an ID.
- `ReplayOptions.DefaultTravelSeconds` (0.5) is the travel time until matched hits give the ID's typical travel time. A
  hit picking its own target takes the free log hit landing closest to its release plus the ID's typical travel time.
  A log hit on the hero's current target counts this much further away, so it stays for hits with no other target:
  Cascading Blitz swallows share the Frost Swallows ID.
- `ReplayOptions.PartialTickRatio` (0.6): a group dealing under this fraction of the median of the previous hits looks
  like a partial tick. A partial tick matching a full-looking group, or the reverse, counts
  `PartialMismatchPenaltySeconds` (0.05) further away.
- `ReplayOptions.HitGroupSeconds` (0.010): log hits with the same damage ID landing within this window are one
  multi-target hit.
- `ReplayOptions.HitGroupSecondsById` gives Multishot a window of 0.2. `ReplayOptions.GroupSecondsOf` reads the window
  of an ID.
- `ReplayOptions.SingleTargetHitIds` has Prickly Vine's vine effect. Each log hit of such an ID is a group of its own, so
  hits of two sources in one server frame are two groups.
- `ReplayOptions.UnmatchedHitsMissIds` has Frost Bolt and Time Shard. Their hits with no log hit landing hit nothing on
  any target: no damage, procs or counters. With these casts missing, the exact replay pairs each log eruption of The
  Vehement with an engine eruption.
- `ReplayOptions.SettleSeconds` (2.1): a log hit still unmatched this long after it landed is reported as missing from
  the engine.
- `ReplayOptions.AbsorbedPairSeconds` (0.05): an absorbed event with no hit at its timestamp pairs with the hit of its
  attacker and ability this far from it.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayModel.cs`: `ReplayOptions.DamageSpread`,
  `ReplayOptions.PartialTickFractionTolerance`, `ReplayOptions.DamageAbsoluteTolerance`,
  `ReplayOptions.HitEarlySeconds`, `ReplayOptions.HitLateSeconds`, `ReplayOptions.HitLateSecondsById`,
  `ReplayOptions.LateSecondsOf`, `ReplayOptions.DefaultTravelSeconds`, `ReplayOptions.PartialTickRatio`,
  `ReplayOptions.PartialMismatchPenaltySeconds`, `ReplayOptions.HitGroupSeconds`, `ReplayOptions.HitGroupSecondsById`,
  `ReplayOptions.GroupSecondsOf`, `ReplayOptions.SingleTargetHitIds`, `ReplayOptions.UnmatchedHitsMissIds`,
  `ReplayOptions.SettleSeconds`, `ReplayOptions.AbsorbedPairSeconds`
