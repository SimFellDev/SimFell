# 0087. The Dragon, The Viper and The Tower follow the hero's defensive ability

Status: Accepted

## Context

- The Dragon is protective enchant 61: Shields Up grants an absorb of 6% of max health for up to 12 seconds, with damage to
  the shield reduced by 50% (Helena's description; each hero's description names its own ability). Its ability 2074
  (`GA_Perk_Passive_MaxHealthBasedAbsorb`, ubergraph offset 997) waits for the commit of the ability of the hero's row
  (Helena: Shields Up, tag `CustomAssetTags.Warmaster.DefenceBuff.Ability`). Each commit applies effect 2854 with the row's
  share of max health, with no Expertise term (`UseAbsorptionMultipliers` false), replacing the earlier absorb (offset 49).
- The Dragon's consumption scaler 0.5 is row `Perk.MaxHealthBasedAbsorb.ConsumptionScaler`, the same as effect 2854's
  `AbsorbConsumptionScaler`.
- The Tower is protective enchant 59. Its ability is 2077. For Ardeos, Elarion, Gunde, Mara, Rime and Tariq the defensive
  ability's duration is increased by 4 s. For the other heroes the cooldown of an ability is reduced: Aeona's Unfolding
  Doom by 5 s, Sylvie's Ironleaf Ward and Vigour's Lightshaper's Ward by 6 s, Helena's Shields Up, Meiko's Stone Shield
  and Xavian's Shining Halo by 3 s, and the healers' dispels Revert Magic, Cure Ailment and Remove Magic by 1 s. Each
  reduction is a `CooldownPostAdditives` entry of the ability's Blueprint (ADR 0041), with the required tag
  `Perks.IncreasedDurationOrReducedCooldown`. Rime's Frost Ward lasts longer with it in
  PCaMVTFbZzNLrfx3 fight 5.
- The Viper is protective enchant 57: Shields Up heals the hero for 30% of all damage dealt for 8 seconds (Helena's
  description; each hero's description names its own ability). Its ability 2080 applies the buff of effect 2861.
- The Viper's 0.3 is effect 2861's placeholder "30% of your damage heals you". Combat logs: heals' amount + overheal over
  Helena's damage inside the buff is 0.2998 in HrNZ6wQfFKGxybDR fight 1 (12,148 heals) and v8rhNxVc3PwDqzBA fight 4 (10,576
  heals). Each heal over the hit of its timestamp has the median 0.2999 (v8rhNxVc3PwDqzBA fight 4) and 0.3000
  (WcTBrQNX46m9axqP fight 7).

## Decision

- `TheDragon.Bind` and `TheViper.Bind` trigger on `Hero.PerkRow`'s `TriggerAbilityId`. A hero with no row read has no
  trigger.
- `TheDragon.Bind` applies an absorb of effect 2854 of `row.DragonMaxHealthShare` x max health with
  `TheDragon.ConsumptionScaler` 0.5, with no Expertise term.
- `TheTower.Bind` adds `TheTower.ShadowWardBonusSeconds` to Mara's Shadow Ward, and reduces the cooldowns of the other
  heroes' abilities with `Ability.AddCooldownPostAdditive`.
- While `TheViper.Buff` is up, each hit heals the hero for `TheViper.DamageHealShare` 0.3 of the hit's damage, a heal of
  effect `TheViper.HealEffectId` 2860 with no crit and no spread (`Ability.HealAmount`).

## Code

- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheDragon.cs`: `TheDragon.Bind`, `TheDragon.ConsumptionScaler`
- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheTower.cs`: `TheTower.Bind`
- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheViper.cs`: `TheViper.Bind`, `TheViper.DamageHealShare`
