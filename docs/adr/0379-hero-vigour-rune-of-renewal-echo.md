# 0379. Rune of Renewal's echo follows the heal and keeps the rune's scale

Status: Accepted

## Context

Game data (game-data-authority, build 26320967): the heals that echo are the heal effects of `Relevant Echo Trigger Effect
Array` of `GA_Vigor_Passive_Echo_Monitor`: Greater Heal, Circle of Light, Radiant Blast, Avatar of Light, Dawnbreaker Orb
and the rune's own direct heal. A heal tagged `DoNotTriggerEcho` gives no echo; the free Greater Heals of Master of Triage
and Dawn Strider have that tag. Master of Triage's and Dawn Strider's tooltip text: "preferring the player with lowest
health" and "The additional heals ... do not trigger Rune of Renewal healing".

Combat logs, 1cAfr4DvZKzMqV76 fight 10:

- @ 24.354: the echo is in the heal's millisecond.
- @ 25.355: a heal under Runic Proliferation on a rune of a cast before it echoes 5,517 of 12,609, 0.4375.

The hero's action-list vocabulary has the rune on a member as `member.buff.rune_of_renewal`.

## Decision

- `RuneOfRenewal.Echoes` is true for a heal of `GreaterHeal`, `CircleOfLight`, `RadiantBlast`, `AvatarOfLight`,
  `DawnbreakerOrb` or `RuneOfRenewal`, not periodic, not an echo, and not under `GreaterHeal.FreeHealing`.
- `GreaterHeal.FreeHeal` heals the living member with the least health share (`PartyTargets.LeastHealth`) and sets
  `GreaterHeal.FreeHealing` while the heal resolves.
- `RuneOfRenewal.Connect` schedules the echo at the heal's own time, after the heal's own handlers have run.
- `RuneOfRenewal.Echo` has the share `EchoShare` × the rune's scale from its cast (Runic Proliferation and the cast's
  `Vigour.CastPowers` then, kept by member in `_runeScales`) × `RuneAbility.PowerMultipliers` (Radiant Soul) ×
  `RuneOfRenewal.EchoMultipliers` (Shining Blast).
- `RuneOfRenewal.Connect` registers `RuneOfRenewal.Buff` with the hero, so the rune on a member is an aura of the hero's
  action-list vocabulary.

## Code

- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/RuneOfRenewal.cs`: `RuneOfRenewal.Echoes`, `RuneOfRenewal.Connect`,
  `RuneOfRenewal.Echo`, `RuneOfRenewal.Buff`
- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/GreaterHeal.cs`: `GreaterHeal.FreeHealing`, `GreaterHeal.FreeHeal`
