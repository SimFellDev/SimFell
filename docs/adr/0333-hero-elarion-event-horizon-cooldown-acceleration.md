# 0333. Event Horizon's Cooldown Acceleration multiplies the acceleration bonuses, and its cooldown reductions count hits

Status: Accepted

## Context

- Event Horizon is ability 1584. Its cast time is its global cooldown. A cast cannot start inside another cast.
- Effect 2314 of Event Horizon is `MultiplyCompound` on the Cooldown Recovery attribute, by the Haste attribute.
- Event Horizon gives Spirit of Heroism (30% Haste). During it the hero's Haste h is his gear Haste + 30%.
- The game's formula of a cooldown's acceleration, datamined from build 26320967: (1 + the acceleration bonuses) x
  (1 + h) + the haste of hasted charges. Chronoshift's 7 and Strand of Eternity's 0.1 are acceleration bonuses: they add
  up, and Event Horizon multiplies them. Highwind Arrow's hasted charges (game data `cooldownTimeRateScalesOff` Haste),
  The Monarch's acceleration and Skylit Grace's acceleration add after Event Horizon's multiplication. The Monarch is an
  ability's own acceleration (datamined).
- Under Event Horizon, every Highwind Arrow damage event takes time off Heartseeker Barrage's cooldown, with no bounce
  test and no per-cast test. Each ricochet is one damage event, and a crit is one.
- Under Event Horizon, a Heartseeker Barrage arrow's first hit takes time off Starfall Volley's cooldown. The game data
  gives the Piercing Seekers ricochet the `Bounce` asset tag, and Event Horizon's manager excludes that tag.

## Decision

- `EventHorizon`'s constructor sets `GlobalCooldownSeconds` to `AbilityCastTime`, scaled by Haste.
- `EventHorizon`'s constructor adds 1 + Haste to `Hero.CooldownRecoveryCompounds` while `EventHorizon.Buff` is up. `Hero`
  multiplies the Cooldown Recovery sum by each compound, and adds `Hero.CooldownAccelerations` (The Monarch, Skylit Grace)
  and the haste of hasted charges after that multiplication.
- `EventHorizon.Connect` reduces Heartseeker Barrage's cooldown by `HeartseekerReductionSeconds` on every
  `HighwindArrow.Hit`, ricochets and crits included.
- `HeartseekerBarrage.ArrowLanded` is raised from the `onLanded` of an arrow's first hit alone, for a hit with damage
  above zero. `EventHorizon.Connect` reduces Starfall Volley's cooldown by `StarfallReductionSeconds` on each.
- `ElarionEventHorizonCooldown` checks each duration by the ability being not ready 0.1 s before its end and ready 0.1 s
  after, and reads an acceleration with `AccelerationRate`.
- `ElarionEventHorizonCooldown.Event_Horizon_Multiplies_Strand_Of_Eternitys_Acceleration` wears Starstriker's Ascent for
  its Strand of Eternity (10% Cooldown Acceleration) alone. The legendary's power needs a Spirit Refund, and the bare hero
  has no Spirit.
- `ElarionEventHorizonCooldown.Three_Highwind_Arrows_Recharge_Faster_During_Chronoshift_And_Event_Horizon` takes a fixed
  3 s channel in its expected time. The charges recharge one after another from the first arrow, so the Chronoshift
  channel is inside the three-charge recharge time wherever it starts.

## Code

- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/EventHorizon.cs`: `EventHorizon` constructor, `EventHorizon.Connect`
- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/HeartseekerBarrage.cs`: `HeartseekerBarrage.ArrowLanded`,
  `HeartseekerBarrage.OnChannelTick`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.CooldownRecoveryCompounds`, `Hero.CooldownAccelerations`,
  `Hero.SpiritOfHeroismHaste`
- `tests/FellowshipSim.Tests/Functional/Elarion/Specific/ElarionEventHorizonCooldown.cs`: `ElarionEventHorizonCooldown`,
  `Highwind_Arrow_Haste_Recharge_Adds_To_Event_Horizons_Acceleration`,
  `Event_Horizon_Multiplies_Strand_Of_Eternitys_Acceleration`, `The_Monarchs_Acceleration_Adds_To_Event_Horizons`,
  `Three_Highwind_Arrows_Recharge_Faster_During_Chronoshift_And_Event_Horizon`
