# 0193. A replay script is built in one pass over the raw fight's UTF-8 bytes

Status: Accepted

## Context

- A raw fight has every log event of one fight. A replay script for one player is hero-agnostic: abilities are log IDs.
- FellowshipLogs' pages are in time order and overlap at their boundary timestamp. A duplicate event therefore has the
  timestamp of the event it repeats.
- The character is in the player's `combatantinfo` event. A fight downloaded in part can lack that event.
- Buffs other players give scale with the giver's augmentation rank.
- The combat log hit types are FellowshipAnalyzer's `HitType`: 0 a miss, 1 a normal hit, 2 a critical strike, 7 a dodge,
  22 a grievous critical strike (crit chance beyond 100%). A miss and a dodge deal no damage.

## Decision

- The script has two parts. Its `commands` are the engine's inputs in time order: `begin_cast`, `complete_cast`,
  `cancel_cast`, `cast`, `stop_channel`, `enemy_arise`, `enemy_demise`, `enemy_health`, `player_death`,
  `player_revive`, `external_aura` (buffs and debuffs other actors put on the player or on enemies), `member_health`,
  `member_death` and `member_revive`. Its observations check the engine alone: the player's damage to enemies, the
  player's own auras, resource snapshots, channel markers, hits taken, heals, absorbs and the absorbed parts of hits.
- `ReplayScriptBuilder.Builder` decodes each event once as a `RawEvent` and writes the script as UTF-8. Its memory is
  the script's own size plus a fixed amount.
- `ScriptBuffer` holds a script part as UTF-8 in chunks. Each chunk doubles the last one's size, up to 1 MB
  (`ScriptBuffer.MaxChunk`). A chunk is never copied to a larger one, so a part allocates its own length plus at most one
  chunk.
- `ReplayScriptBuilder.Build(ReadOnlyMemory<byte>, int)` throws `ArgumentException` for a raw fight without the
  player's events, for events out of time order, and for a fight with no `combatantinfo` event of the player.
- `ReplayScriptBuilder.Build(RawFightHolder, int)` empties the holder through `RawFightHolder.Take`. Once the script is
  built, nothing keeps the raw fight in memory.
- `Builder.ReadEvents` drops an event byte-equal to an earlier event at its timestamp.
- `Builder.PlayersNode` writes every player's augmentation ranks, talents and weapon traits.
- `ReplayScriptBuilder.HitTypeMiss`, `HitTypeCrit`, `HitTypeDodge` and `HitTypeGrievousCrit` are the log's hit types.
  A damage observation is a crit for hit type 2 or 22.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayScriptBuilder.cs`: `ReplayScriptBuilder.Build`, `ReplayScriptBuilder.HitTypeMiss`,
  `ReplayScriptBuilder.HitTypeCrit`, `ReplayScriptBuilder.HitTypeDodge`, `ReplayScriptBuilder.HitTypeGrievousCrit`,
  `Builder.Build`, `Builder.ReadEvents`, `Builder.PlayersNode`
- `src/FellowshipSim.Engine/Replay/ScriptBuffer.cs`: `ScriptBuffer`, `ScriptBuffer.MaxChunk`
