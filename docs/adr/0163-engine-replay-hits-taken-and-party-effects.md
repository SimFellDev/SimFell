# 0163. A replay script's hits taken and party effects follow the player's hero

Status: Accepted

## Context

- Party mechanics are logged as a player damaging themselves or another player: another hero's Stagger ticks, Aura of
  Solace's transfer, a dungeon's damage.
- A hero's resources come with its `Initialize`, so every hero's hits have the resource types.
- An enemy's `cast` event on the player comes after its hit's `absorbed` events. It has the player's resources after the
  hit: 1cAfr4DvZKzMqV76 fight 10 at 20,476,117 has absorb 0 and the hit's `hitPoints`.
- An absorb's application logs its absorb amount. A refresh logs none.

## Decision

- The damage observations hold the player's damage to enemies alone. Xavian's Stagger is the player hurting themselves
  and is no damage of the player's.
- A player's damage on the player is a hit taken with `from_player`, except the hero's own member effects
  (`Hero.MemberEffectLogIds`). The hero's replay measures those itself.
- `Builder._memberEffectIds` holds `Hero.MemberEffectLogIds` of the player's hero. Each member's damage on itself from
  these effects goes into the self-damage observations.
- `Builder._memberAuraIds` holds `Hero.MemberAuras` of the player's hero: its auras on other party members with presence
  from the log.
- `Builder` writes the first `dungeonstart`'s level for a hero with `Hero.ReplayReadsDifficulty`, when it is an Eternal
  level (`LoggedDifficulty.RowOf`, ADR 0388).
- `Builder` takes the hit resource types from the `LogResources.All` entries with `AtHitsTaken`. The replay reads its own
  hero's.
- `Builder._playerAbsorbBefore` is the player's absorb pool at the latest event with the player's resources before the
  event being read. A hit taken has it as `absorb_before`.
- `Builder.FollowPlayerAbsorb` keeps no resources from an enemy's `cast` event.
- `Builder._absorbAuras` holds each absorb with an absorb amount at an application, by log ID, source and target, so its
  refresh is written as an absorb aura.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayScriptBuilder.cs`: `Builder.Build`, `Builder.AddAuraDamageResources`,
  `Builder.WriteHealthEvent`, `Builder.WriteHitTaken`, `Builder.FollowPlayerAbsorb`, `Builder.IsAbsorbAura`,
  `Builder._memberEffectIds`, `Builder._memberAuraIds`, `Builder._playerAbsorbBefore`, `Builder._absorbAuras`,
  `Builder._hitResourceTypes`, `Builder._level`
