# 0161. A replay pairs each logged hit on the hero with its absorbed events

Status: Accepted

## Context

- An `absorbed` event's `extraAbilityGameID` is the game ID. A hit of an effect has its log ID, the effect's ID +
  1,000,000 (`LogIds.EffectOffset`). Example: 3ZFzwxmn4JaYqR12 fight 1 at 380,774 ms, a hit 1000703 on Aeona with absorbed
  parts of Aura of Deferred Fate and Aura of Solace for 703.
- The log writer truncates each part. The parts of one hit straddle a millisecond: 1p7AXmHfwV9CYMxR fight 30 at
  719.237 s has a hit of 2,302 absorbed with one part of 575 at its time and three of 575 a millisecond before it.
- Two logged effects have an absorbed part from a hook after the absorbs, not from an absorb (driver 0x1450DCF40's hook
  maps at 0x1450DD441 and 0x1450DD475): Aeona's Aura of Deferred Fate (effect 2739, Stagger: H x 0.3 of the hit's health
  damage, listener 0x1452C85F0) and Xavian's Aura of Solace (effect 2666, the damage redirect, listener 0x14527DD90).
- Aeona's Stagger of her own hits is an absorbed event of 1002739 with Aeona as source. H is the hit's amount less its
  absorbed damage alone.
- A hit from a player is another hero's Stagger tick, an Aura of Solace transfer or a reflected hit.
- A reflected hit (Wicked Thorns, ADR 0289) has neither `absorbed` nor `unmitigatedAmount`, and is at the time of a hit of the
  player on an enemy. Its `amount` has the meaning of any other hit's.
- The White Witch's Boon: Shield (effect 2492) is a Winter Rune absorb with no engine model. Its applications have the
  dungeon modifier as source and its absorbed parts have the player as source (7Zmfx9gq6HjvThzc fight 1 at 563,818 ms).

## Decision

- `HealthReplay.Prepare` gives each hit the absorbed events of the hit's attacker and ability within `pairSeconds` of it
  that no earlier hit took, nearest first, while their sum stays within the hit's `absorbed` (`HealthReplay.PairAbsorbed`).
  The limit is the absorbs' parts and the hooks' parts (answer.md (b)) plus 1 per event, for the truncated parts.
- Logged hits come before heals at one time, each kind in the log's order.
- `HealthReplay.PairAbsorbed` reads `ReplayObservations.HitsFromPlayers` together with `HitsTaken`, so a hit from a player
  has its attacker's absorbed events paired the same way as an enemy's hit.
- `HealthReplay.IsReflected` reads a reflected hit: the player's own, with `LogHitTaken.MitigationUnlogged`, within
  `ReflectedSeconds` of the player's damage on an enemy, and of no hook's effect. It takes one absorbed event of each
  absorb and caster, with no limit. Every other hit keeps its limit.
- For a hit with `MitigationUnlogged`, `TakeFromPlayer` reads the sum of its absorbed events as its `absorbed`, so the hero's
  shields lose it.
- `HealthReplay.HitKey` maps an absorbed event to its hit. An ID the attacker's hits have as it is stays as it is;
  otherwise the effect offset is added.
- `HealthReplay.HookEffects` (1002739, 1002666) are the hooks' effects. `HealthReplay.HookParts` sums the hit's logged
  parts of them, the hero's own included.
- `HealthReplay.BoonShieldLogId` is Boon: Shield. The replay takes its parts from the log as another caster's absorb.
- `HealthReplay.TakeFromPlayer` handles a logged hit from a player. The log's damage after mitigation (its absorbed plus
  H, `HitTakenPair.LogAfterMitigation`), less the log's parts of other casters' absorbs, goes to the hero's own absorbs,
  and the rest goes to health. Its mitigation is the log's, so it reads no engine term.

## Code

- `src/FellowshipSim.Engine/Replay/HealthReplay.cs`: `HealthReplay.Prepare`, `HealthReplay.PairAbsorbed`,
  `HealthReplay.HitKey`, `HealthReplay.HookEffects`, `HealthReplay.HookParts`, `HealthReplay.BoonShieldLogId`,
  `HealthReplay.TakeFromPlayer`, `HealthReplay.IsReflected`
