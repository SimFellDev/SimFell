# 0341. Rend is a list of applications per enemy, with the game's bucket totals

Status: Accepted

## Context

- Rend is ability 2286, effect 3231, damage logged as 2286. Gunde never casts it; his abilities apply it.
- Combat logs (n7zxK8harZT2wjDB fight 9, Y4wpb2f3gc8LqJDX fight 25): each application deals its damage over
  `TicksPerApplication` equal ticks on the enemy's tick timer. The timer starts at the first application and keeps its
  rhythm (Chains#3: each tick is an equal share of all applications so far). An application ends after its own ticks
  (Bloodfang#4 @ 139.560). Ticks come every `TickSeconds`, not hasted. Deep Rend's ticks come faster, on whole server
  frames, and each application deals one more tick of equal share.
- Blueprint preset GundeRend (build 26320967): no crit and no spread. Rend ticks take no damage multipliers from Gunde,
  since the added damage is already dealt damage, and take the target's incoming-damage multipliers.
- Blueprint DotManager (build 26320967): the game keeps each enemy's Rend as buckets. Deep Rend makes 11, each tick
  dealing its bucket times Deep Rend's rate. `GetTotalDamage` is the buckets' sum.
- Blueprint UpdateDamageVisuals (build 26320967): the debuff's stacks are the bucket total in Strength, rounded, and at
  least one. Unreal's `Round` takes halves away from zero.
- Blueprint InstantAoeDot (build 26320967): `TotalAccumulatedStacks` is the sum of the Rend stacks the enemies had
  before Slaughter's consume. Massacre reads it.
- Sundered Flesh's hit has the preset Empty (GE_Gunde_Talent_InstantDeathFromDot_Damage, effect 3209, build 26320967):
  no incoming-damage multiplier. Blueprint GA_Gunde_Passive_Talent_InstantDeathFromDot logs the hit as Rend and runs
  its check after each Rend or Slaughter tick and at no other time. The bleed stays on the enemy.

## Decision

- `Rend` holds a `Bleed` per enemy: its `Application` list and the enemy's next tick. `Rend.Apply` adds an application
  of `TicksPerApplication x TickRate` ticks and starts the enemy's timer only when none runs.
- `Rend.TickPeriodSeconds` rounds `TickSeconds / TickRate` up to whole `PeriodicEffect.ServerFrameSeconds`.
- `Rend.Remaining` is the damage the applications have still to deal, Deep Rend's included (Exsanguinate, Slaughter).
  `Rend.RawTotal` is `Remaining / TickRate`, the buckets' sum; the debuff stacks and Sundered Flesh read it.
- `Rend.Tick` deals its damage with `canCrit: false`, no spread and `forcedCrit: false`, times
  `Hero.DamageMultiplierAgainst` of the target.
- `Rend.UpdateDebuff` sets the stacks of `Rend.Debuff` to `RawTotal` over Strength, rounded with
  `MidpointRounding.AwayFromZero`, and at least one.
- The `Gunde` constructor registers `Rend.Debuff` with the hero's auras, since `Rend` is outside the ability list. An
  action list reads its stacks on the target as `debuff.rend.stack`, the stacks of log debuff 1003231.
- `Slaughter.Consumed` gives the sum of the enemies' Rend stacks before `Rend.Consume`.
- `Gunde.CheckSunderedFlesh` runs after each Rend tick and each Slaughter tick alone. `SunderedFlesh.Bind`'s check deals
  the enemy's health plus one as Rend, with no crit and no spread, and skips an enemy with no health left. The bleed
  keeps ticking.

## Code

- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/Rend.cs`: `Rend.Apply`, `Rend.TickPeriodSeconds`, `Rend.Remaining`, `Rend.RawTotal`, `Rend.Tick`, `Rend.UpdateDebuff`, `Rend.Debuff`
- `src/FellowshipSim.Core/Heroes/Gunde/Gunde.cs`: `Gunde` constructor, `Gunde.CheckSunderedFlesh`
- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/Slaughter.cs`: `Slaughter.Consumed`, `Slaughter.Execute`
- `src/FellowshipSim.Core/Heroes/Gunde/Talents/SunderedFlesh.cs`: `SunderedFlesh.Bind`
