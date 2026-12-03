# 0086. Damage heroes' legendary powers follow the combat logs

Status: Accepted

## Context

- Astronomer's Hail is legendary power 516 (effect 1862, talent `IncreasedDurationAndExtension`
  `MainTargetDamageBonus` `DamageScaler`). Starfall Volley deals more damage to its main target and lasts longer, and each
  Multishot cast extends it. Combat logs fXyzwGcQkTrLD34R fight 4: the volley's target takes more damage than the other
  enemies.
- Bleeding Hearts' extra strike comes 0.23-0.30 s after the cast in the combat logs (Gunde's NOTES.md). The game data's
  `Constants.ChargesDoubleStrikeDelayBetweenStrikes` is later.
- Devouring Flame is legendary power 616: Engulfing Flames makes the afflicted target take more damage from the wearer per
  active Engulfing Flames. Combat logs Fc8v6yWxD14GQMnV fight 19 and YC861NTRgLbmw4Qa fight 31 show the wearer dealing more
  damage to enemies with Engulfing Flames. The user stated the bonus multiplies per Engulfing Flames.
- Drenched in Blood is legendary power 421: each Spirit Refund grants Drenched in Blood, increasing Expertise (effect 2262).
  Combat logs Fc8v6yWxD14GQMnV fight 19 (82 buffs) show it with Rising Spirit.
- Frostwyrm's Spite is legendary power 397. Each Freezing Torrent tick grants a stack. Cold Snap consumes all stacks for more
  damage per stack and hits one more enemy near the target per stack, with damage reduced beyond a target count. The user
  stated the extra hits are copies of that Cold Snap with all its bonuses and no Winter Orb. The log has them as effect 2265.
  Combat logs PCaMVTFbZzNLrfx3 fight 5 (21 casts): the main hit takes the full bonus. Each extra hit deals a share falling
  off with N, the extra enemies hit beyond the target count.
- Undulating Spirit is legendary power 398: Winter's Blessing grants stacks of effect 2171, and the next ability spending
  Winter Orbs consumes a stack and always triggers a Spirit Refund (tooltip: "Your next ability that spends Winter Orbs
  consumes a stack of Undulating Spirits and always triggers a Spirit Refund."). A patch removed the power's Spirit Points at the start of
  each dungeon. The game data's power 398 generates nothing.

## Decision

- `AstronomersHail.Bind` multiplies `StarfallVolley.MainTargetMultiplier`, adds to its duration and extends it at each
  Multishot cast.
- `BleedingHearts.ExtraStrikeDelaySeconds` is 0.23, from the logs.
- `DevouringFlame.Bind` adds a target damage multiplier of `Constants.BoostsIncomingDamageDamageMultiplier`^K, with K the
  Engulfing Flames on the target.
- `DrenchedInBlood.Bind` applies `DrenchedInBlood.Buff` at each `Hero.OnSpiritRefund`.
- `FrostwyrmsSpite.Bind` multiplies the Cold Snap cast by `FrostwyrmsSpite.DamageMultiplier` of the stacks consumed, then
  deals a copy of the hit to one more enemy per stack under effect 2265, each times sqrt(threshold / struck) beyond
  `Constants.StackBuffForInstantSingleDamageTargetCountThreshold`.
- `UndulatingSpirit.Bind` grants `UndulatingSpirit.StacksGranted` at each Winter's Blessing and consumes a stack in
  `Hero.GuaranteedSpiritRefunds`. It grants no Spirit Points.

## Code

- `src/FellowshipSim.Core/Customization/Legendaries/AstronomersHail.cs`: `AstronomersHail.Bind`
- `src/FellowshipSim.Core/Customization/Legendaries/BleedingHearts.cs`: `BleedingHearts.ExtraStrikeDelaySeconds`
- `src/FellowshipSim.Core/Customization/Legendaries/DevouringFlame.cs`: `DevouringFlame.Bind`
- `src/FellowshipSim.Core/Customization/Legendaries/DrenchedInBlood.cs`: `DrenchedInBlood.Bind`
- `src/FellowshipSim.Core/Customization/Legendaries/FrostwyrmsSpite.cs`: `FrostwyrmsSpite.Bind`, `FrostwyrmsSpite.DamageMultiplier`
- `src/FellowshipSim.Core/Customization/Legendaries/UndulatingSpirit.cs`: `UndulatingSpirit.Bind`
