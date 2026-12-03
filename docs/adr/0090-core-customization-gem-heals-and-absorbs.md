# 0090. Gem heals and absorbs start at the hero's first health change and name their node

Status: Accepted

## Context

Reaper's Reprieve's heal over time is effect 1930 at rank I and effect 1931 at rank II (`EffectType.Hot`). A replay
restores the log's heals of effect 1930 under log ID 1001930. UNVERIFIED: a new effect replaces the running one.

Sentinel's Bastion's absorb effects are 1968 (rank I) and 1969 (rank II): `AbsorbMagnitude` coefficient 0.05 and 0.15 of
MaxHealth, duration 60. The tooltip of ability 136 says 40%. Effect 1969, gem ability 347 and the node's `ShieldPercent`
say 15%. Effects 1968 and 1969 have the modifier `AbsorbConsumptionScaler` 0.5: "Damage dealt to the shield is reduced by
50%". UNVERIFIED: the first absorb at the fight's start.

Unyielding Vitality heals every 2 seconds. UNVERIFIED: the first tick at 2 s and a period Haste leaves unchanged. Its heal
is game data effect 1932 at rank I and effect 1933 at rank II (Unyielding Vitality - II). Rogue's Resurgence's heal is
game data effect 1966 at rank I and effect 1967 at rank II (Rogue's Resurgence - II). A combat log ID is the game ID plus
the effect offset 1,000,000 (`Domain/LogIds.cs`).

The ticks of a hero at full health restore nothing. Every event on the queue is a decision point of the hero's action list.
An absorb nothing hits changes nothing.

## Decision

- `Amethyst.ReapersReprieveEffectId` (1930) and `Amethyst.ReapersReprieveIIEffectId` (1931) name the heal over time.
- `Amethyst.BindReapersReprieve` starts the heal over time when an enemy is defeated, replacing the one running. Its ticks
  go on the queue from the hero's first health change on, each at its time from the start.
- `Ruby.UnyieldingVitalityEffectId` (1932) and `Ruby.UnyieldingVitalityIIEffectId` (1933) name Unyielding Vitality's
  heal, and `Topaz.RoguesResurgenceEffectId` (1966) and `Topaz.RoguesResurgenceIIEffectId` (1967) name Rogue's
  Resurgence's heal. Each is a game ID, without the effect offset.
- `Ruby.BindUnyielding` heals every 2 seconds on the grid of the fight's start. Its `GridChain` starts at the hero's first
  health change.
- `Emerald.SentinelsBastionEffectId` (1968) and `Emerald.SentinelsBastionIIEffectId` (1969) give the absorb with
  `ShieldPercent` 15% at rank II. `Emerald.SentinelsBastionConsumptionScaler` is 0.5.
- `Emerald.BindSentinelsBastion` gives each rank's absorb its gem ability (346 for rank I, 347 for rank II) as the source,
  so a result's row has the node's name. Its `GridChain` starts at the first hit on the hero.
- `GemAbility` is a gem node's ability (`GemNode.Id`, `GemNode.Name`) as the source of a heal or absorb the node gives, so
  a result's healing row has the node's name. It has no cast.

## Code

- `src/FellowshipSim.Core/Customization/Gems/Amethyst.cs`: `Amethyst.ReapersReprieveEffectId`,
  `Amethyst.ReapersReprieveIIEffectId`, `Amethyst.BindReapersReprieve`, `Amethyst.ScheduleReprieveTicks`
- `src/FellowshipSim.Core/Customization/Gems/Ruby.cs`: `Ruby.UnyieldingVitalityEffectId`,
  `Ruby.UnyieldingVitalityIIEffectId`, `Ruby.BindUnyielding`
- `src/FellowshipSim.Core/Customization/Gems/Topaz.cs`: `Topaz.RoguesResurgenceEffectId`,
  `Topaz.RoguesResurgenceIIEffectId`
- `src/FellowshipSim.Core/Customization/Gems/Emerald.cs`: `Emerald.SentinelsBastionEffectId`,
  `Emerald.SentinelsBastionIIEffectId`, `Emerald.SentinelsBastionConsumptionScaler`, `Emerald.BindSentinelsBastion`
- `src/FellowshipSim.Core/Customization/Gems/GemAbility.cs`: `GemAbility`
