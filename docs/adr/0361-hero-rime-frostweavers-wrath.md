# 0361. Frostweaver's Wrath: a roll per Winter Orb gain and refund, used up as the spender strikes

Status: Accepted

## Context

- Frostweaver's Wrath is talent 191 (effect 2305). Tooltip: "Each time you generate Winter Orbs".
- Combat logs (D1fBhVPkwYKXWbpr fight 1) have gains with no Winter Orb gained, each shortly after a spend whose Spirit
  Refund applied Rising Spirit, as the refunded orbs arrive.
- Combat logs (D1fBhVPkwYKXWbpr fight 1) remove the buff with every grievous Ice Comet impact. A gain after the cast still
  makes the impact grievous (at 181.610, 248.592, 441.337).
- Combat logs (D1fBhVPkwYKXWbpr fight 1, ZPTw4tmBJnK7hCb1 fight 4) remove the buff with every Glacial Blast hit it was up
  for, each grievous. Some had the buff gained after the cast completed (D1fBhVPkwYKXWbpr 343.768: cast 343.134, gained
  343.335; ZPTw4tmBJnK7hCb1 520.400: cast 519.698, gained 519.833).

## Decision

- `FrostweaversWrath.Bind` rolls `FrostweaversWrath.ProcKey` on `Hero.OnResourceGained` and on
  `Hero.OnResourceRefunded` for `Rime.WinterOrbsResource`.
- Every `IceComet` of the hero, Rising Talons and free comets included, gets an `ImpactCritChanceBonuses` entry. The
  entry uses a stack and adds the crit chance as the impact strikes, whenever the comet was cast.
- Glacial Blast gets a `HitCritChanceBonuses` entry, and its damage handler uses the stack as the projectile strikes.
- Talon Strike and Rising Talons use the talent because they derive from `GlacialBlast` and `IceComet`. A Talon Strike
  uses a stack on its first spike alone, and a Rising Talons on its first wave alone.

## Code

- `src/FellowshipSim.Core/Heroes/Rime/Talents/FrostweaversWrath.cs`: `FrostweaversWrath.Bind`
- `src/FellowshipSim.Core/Heroes/Rime/Abilities/IceComet.cs`: `IceComet.ImpactCritChanceBonuses`
