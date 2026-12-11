# 0122. Weapon abilities: logged hit timing, area falloff, channels and a cooldown outside Cooldown Recovery

Status: Accepted

## Context

- A weapon ability's cooldown runs at normal speed, shortened by Cooldown Reduction. Twilight Skybolt's charges alone
  recharge with Haste (ADR 0119).
- Fated Strike is weapon ability 160 (weapon power 354). The cleave (effect 79) loses damage with the number of enemies
  beyond the cleave cap. Combat logs Y4wpb2f3gc8LqJDX fight 25 (Gunde): the cast is logged as instant, and the game
  data's cast time is the strike's travel, with the hits shortly after the cast. Cleave hits are logged as 160 too. Each
  cleave hit on 26 other enemies is the fraction of the target hit the coefficients and the falloff give.
- Fated Strike's Glorious Purpose aura (effect 80) raises Cooldown Acceleration for the hero's other abilities.
- Chronoshift is the weapon ability of Asha's Chronoshift Spire (ability 1558): a cast, then a channel pulsing on a
  hasted period at all nearby enemies. While channeling, Asha's Arcane Embrace (effect 2279) gives increased cooldown
  recovery. Combat logs: a pulse lands as the channel starts, then every hasted period, plus a partial final pulse.
- Sahril's Aegis is weapon ability 159 (weapon power 352), cooldown 90 s, castable during the global cooldown. The shield
  is effect 77 (18 seconds, "Explodes upon removal") and explodes as it expires, dealing 2241% fire damage within a 1000
  radius, with falloff sqrt(1/N) beyond 1 enemy (game data `targetCountFalloff`). UNVERIFIED: the explosion's damage ID
  is taken to be 159, as Sahril's Wrath's hits are logged as 157. The downloaded combat logs have this ability in none of
  their fights.
- Sahril's Wrath is weapon ability 157 (weapon power 351). Damage falls off with the number of enemies beyond the target
  cap (game data `targetCountFalloff`). Sundering Wrath is effect 75 (CritChance, stacking), one stack per enemy hit up to
  a maximum. Combat logs Fc8v6yWxD14GQMnV fight 19 (Mara): the hits are logged as 157, and 13 enemies hit give the
  maximum stacks.
- Zeraleth's Hunger is weapon ability 162 (weapon power 358): a 0.5 s cast shortened by Haste, then a 3 s channel ticking
  every 0.5 s (hasted), six ticks from 0.5 s into the channel. Cooldown 60 s; a 1.5 s global cooldown shortened by Haste.
  The damage is effect 84 (period 0.5) at 607% magic damage per tick. UNVERIFIED: the ticks' damage ID is taken to be
  162 and the tick count six. The downloaded combat logs have this ability in none of their fights.

## Decision

- `Ability` sets `IgnoresCooldownRecovery` for every `AbilityCategory.Weapon` and `AbilityCategory.Relic` ability, and leaves its
  cooldown unhasted. `TwilightSkybolt` sets `ChargesRechargeWithHaste`.
- `FatedStrike.Execute` deals the target hit and the cleave hits at the cast, each cleave hit at
  `CleaveCoefficient` / `Coefficient` of the target hit times the falloff past
  `Constants.CleaveDamageFalloffTargetCountThreshold`, all logged as the ability's ID.
- `FatedStrike.GloriousPurpose` raises `StatType.CooldownRecovery`, so the hero's other abilities recover faster.
- `Chronoshift` sets `ChannelTicksOnStart` and `ChannelPartialFinalTick`.
- `Chronoshift.Execute` applies `Chronoshift.Barrier`, and `Chronoshift.OnChannelEnd` removes it, both at the channel's
  end and at its stop. The barrier's `StatType.CooldownRecovery` belongs to the hero's recovery pool for that time.
- `SahrilsAegis.Execute` schedules the explosion at the shield's actual expiry, `shield.ExpiresAt`, with the server-frame
  lag in it. The explosion deals damage under the ability's ID, 159.
- `SahrilsWrath.Execute` applies the falloff past `Constants.DamageDamageFalloffTargetCountThreshold` and gives one stack
  of Sundering Wrath per enemy struck, up to `Constants.BuffMaxStacks`.
- `ZeralethsHunger` channels with `AbilityChannelTime` and `AbilityChannelTick` and deals its ticks under the ability's
  ID, 162.

## Code

- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.IgnoresCooldownRecovery`
- `src/FellowshipSim.Core/Customization/WeaponAbilities/FatedStrike.cs`: `FatedStrike.Execute`,
  `FatedStrike.GloriousPurpose`
- `src/FellowshipSim.Core/Customization/WeaponAbilities/Chronoshift.cs`: `Chronoshift.Barrier`, `Chronoshift.Execute`,
  `Chronoshift.OnChannelEnd`
- `src/FellowshipSim.Core/Customization/WeaponAbilities/SahrilsAegis.cs`: `SahrilsAegis.Execute`
- `src/FellowshipSim.Core/Customization/WeaponAbilities/SahrilsWrath.cs`: `SahrilsWrath.Execute`
- `src/FellowshipSim.Core/Customization/WeaponAbilities/ZeralethsHunger.cs`: `ZeralethsHunger`
