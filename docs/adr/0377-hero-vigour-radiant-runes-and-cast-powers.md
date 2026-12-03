# 0377. Radiant Runes are whole runes gained in parts, and a cast takes its cast powers once

Status: Accepted

## Context

Combat logs have Radiant Runes as resource type 2 in hundredths: 300 of 600 at each fight's first cast (1cAfr4DvZKzMqV76
fight 10 @ 0.634, D1fBhVPkwYKXWbpr fight 1). Most rune sources gain a part of a rune.

Master of Triage triggers on "each time you generate a Radiant Rune". Harmonizing Refractions spends a stack on a cast of
Soulbrand, Rune of Renewal, Luminous Barrier or Dawnbreaker Orb.

## Decision

- `Vigour.RadiantRunes` has a maximum of `HeroMaxResources` and starts at `HeroResources`, in whole runes.
  `Vigour.GainRunes` adds parts of a rune.
- `Vigour.GainRunes` raises `Vigour.RunesGenerated` with the count of whole runes the gain completes.
- `Vigour.CastPowers` are multipliers a cast of Soulbrand, Rune of Renewal, Luminous Barrier or Dawnbreaker Orb takes once as
  it resolves, with the ability cast. `Vigour.TakeCastPower` is their product, called once by `RuneAbility.Power` and once
  by `DawnbreakerOrb.Execute`.

## Code

- `src/FellowshipSim.Core/Heroes/Vigour/Vigour.cs`: `Vigour.RadiantRunes`, `Vigour.GainRunes`, `Vigour.RunesGenerated`,
  `Vigour.CastPowers`, `Vigour.TakeCastPower`
