# Meiko: what the logs showed

Meiko's mechanics as the combat logs showed them, beyond the tooltips.
Measured on the 16 Meiko players of patch 0.5.0.0 in the 15 fights `tools/fetch-fights.cs --hero Meiko` downloaded
(October 2026) unless noted. Game values are from game data build 26320967, and those of Everlasting Spirit and Forbidden
Technique from build 27271866.

## Combos

- **Finishers:** the first of the last two Combo Builders picks the technique, the second the finisher. Of 5,309
  finishers after 2 builders (the 27 downloaded fights with a Meiko): Wind Kick then Earth Fist is Lashing Stormkick
  (2,095), Wind Kick then Spirit Palm Rising Storm (856), Earth Fist then Wind Kick Earthfist Barrage (898), Earth Fist
  then Spirit Palm Rising Earth (397), Spirit Palm then Wind Kick Double Palm Strike (552), Spirit Palm then Earth Fist
  Spirited Vortex (511). After 3 builders in a row, the last two count (Wind Kick, Wind Kick, Earth Fist: Lashing
  Stormkick 49 times).
- **Stone Stomp** is cast on its 60 second cooldown alone: 54 of its 111 casts have no builder before them.
- **Combo Builders** are cast on the global cooldown alone, with no resource cost: the logs have them every global
  cooldown in runs of up to 46.

## Damage

- **Damage IDs:** Stone Shield's stones are logged as effect 1572, Shatter Earth's quake as effect 1556, the Sibling of
  Wind as effect 1548, Stone Stomp as effect 1542 and Forbidden Technique's eruption as effect 1509. Every hit of
  Earthfist Barrage, the uppercut too, is logged under 1112. Perfect Storm's extra kick is ability 2310.
- **Conclusive Strikes** raises Rising Storm, Rising Earth, Double Palm Strike, Lashing Stormkick and Spirited Vortex.
  Those finishers match within 1.2% with the 10%. Earthfist Barrage's hits came in at 0.83-0.93 of the engine's with the
  10% for the 11 players with the talent and Barrage hits, and 0.99-1.01 for the 4 without it (median log/engine per
  player).
- **Perfect Storm:** the extra kick strikes every enemy the kick struck, 0.40s later, at 1.01x the kick's hit at the
  median, each hit with a crit roll of its own. A chance of 25% x (1 + Haste) gives 725 procs expected against 738
  logged. The talent triggers the kick: its text is a chance on Lashing Stormkick, and 2,946 of the
  2,964 logged casts of 2310 are within 1 s after a Lashing Stormkick. The cause of the other 18 is unknown.
- **Tectonic Impact:** the uppercut's explosion is logged under 1112 on the other enemies, each hit with a crit roll of
  its own, sqrt(1/N) of the uppercut (3M2vWr8taxVfTQFY fight 53 @ 391.801: 1,821 on each of 4 enemies).
- **Earthen Skin** is the 20% on Wind Kick, Rising Storm, Lashing Stormkick, the Sibling of Wind, Shatter Earth (slam and
  quake), Spirited Vortex and Stone Shield, all fight long. Rumbling Stone's 20% covers Shatter Earth's slam but not the
  quake (the game data's changes lists).

## Timing

- **Global cooldown:** 1s, not hasted (8,862 of the 11,816 gaps under 3s between builders and Shatter Earth are
  1.03-1.07s). Finishers, Stone Shield, Serenity and the Spirit ability are off it.
- **Earthfist Barrage:** no cooldown, though the game data gives it 45s: it is cast 2.4-11s apart (7Zmfx9gq6HjvThzc
  fight 2 @ 237.301, 239.672, 242.543). Its 5 hits come 0.04, 0.27, 0.54, 0.77 and 1.01s after the cast at every Haste,
  and the next builder comes 1.0s or more after it.
- **Stone Shield:** 5 hits on every enemy, 0.04, 0.27, 0.50, 0.77 and 1.00s after the cast, though the tooltip says 4.
- **Spirited Vortex:** a hit on every enemy at the cast, then every hasted 2s for 30s.
- **Shatter Earth:** the slam is 0.27-0.37s after the cast; the quake ticks every hasted second from there.
- **Twin Souls: Army of One:** the Sibling of Wind strikes one enemy at the cast and every 0.25s after, not hasted, for
  20s: 80 strikes, not the tooltip's 40 (7,649 strikes in 98 casts).
- **Auto attacks:** a 1.9s swing shortened by Haste. The logs record every swing as a cast of ability 1118, 1.37-1.47s
  apart in 7Zmfx9gq6HjvThzc fight 2. Each swing adds a Serenity stack.
- **Shatter Earth's quake** (effect 1556, logged as such) ticks first one hasted period after the slam: 0.77s at 30% Haste
  (7Zmfx9gq6HjvThzc fight 2 @ 17.331). The tooltip's quake lasts 6 seconds, and ability 1115's duration is 5.3. The game
  data gives the quake no target falloff.
- **Serenity:** a 10 second cooldown whose duration scales with Haste (game data `cooldownDurationScalesOff` Haste). The
  stacks it consumes count for Everlasting Spirit.

## Spirit Refunds

- A Spirit Refund comes on both charges. 544 of 2,232 Stormfall consumptions had Rising Spirit at the consumption and
  the Stormfall back 0.2s later; the engine's Spirit / (1 + Spirit) expects 552. Earthfist Barrage consumes Earthfall at
  the cast, and its refund is at the channel's end: 189 of 937 Earthfall consumptions had Rising Spirit 1.0s after the
  cast and the Earthfall back at 1.2s.
- The charge comes back 0.2s after the refund: in 7Zmfx9gq6HjvThzc fight 2 @ 25.479 Lashing Stormkick consumes the last
  Stormfall, and Stormfall returns at 25.681.
- A Spirit Refund gives 2 Spirit Points (game data `Meiko.SpiritProc.ResourceRefund.FlatSpiritPointGain` 2).
- **Stormfall** (effect 1530) and **Earthfall** (effect 1532) have maxStacks 2 and no duration. Each Rising Storm and
  Rising Earth cast applies its charge at 2 stacks.

## Defensives

Game values are from game-data-authority runs on build 26320967; the log counts are of 7Zmfx9gq6HjvThzc fight 2 (player 3)
unless noted.

- **Stone Shield's stones:** the log has 1001574 with a stack a stone: 37 casts put 3 stacks up, and 65 stacks went one by
  one. No event shows the 0.65 soak (effect 1571) or the stones' health. A hit's `mitigated` has the soak and the stones'
  armor in it.
- **Hits in a stone's state:** with 3 stones and Resonance of Earth up after a recast, every landed hit's (amount +
  absorbed) / unmitigated is 0.1017, for each enemy ability (21.540 s to 22.977 s). With 2 stones and no buff it is 0.338
  (13.694 s).
- **Lashing Stormkick's heal** is one heal of 0.5 of the kick's damage over every enemy it struck: 97 heals in this fight
  and 106 in GXFz3pZ94aQr2chV fight 3 at a median of 0.5000. Perfect Storm's kick (2310) heals 0.5 of its own damage under
  1106 (50 heals in GXFz3pZ94aQr2chV fight 3). The heals have no crit. A kick's hits straddle up to 3 ms, and the heal
  is at the last of them: over the Meiko slices of patch 5.2.0, 2,849 of the 2,890 heals are 0.5 of the kick hits of the
  4 ms up to the heal (× The Mystic's multiplier) within 1%, and 2,669 of those of the 2 ms up to it
  (`LashingStormkickHealLogTests`). On patch
  0.5.0.0, most of the 425 others were 1.15 of it.
- **The Mystic multiplies the heal too:** the heal of a Meiko with the glyph is 0.5 of the kick's damage × (1 + the rank's
  power per 3% Spirit × Spirit / 3%), with no rounding of the steps. With the replay's Spirit at each heal, 686 of 689 heals of
  5 slices at rank 1 (8N9xTJktWgZXKmwq fight 1, hxZfy4mp81XrqGQY fight 1, KXvaNWGpZqRVwQ6g fights 13 to 15) and 378 of 395
  at rank 4 (PFtrX9RZJxmv1QfT fight 2) are within 0.2% of it. None of them is within 0.2% of 0.5.
- **Earthfist Barrage's heal** is a heal of 0.5 of each punch and the uppercut, 182 and 223 heals at 0.4996 to 0.5005.
- **The Sibling of Earth** takes 0.300 of each hit's unmitigated amount on it. Its max health is 149,055 against Meiko's
  45,307, her max health × (1 + 2 × her secondary stats). While it lives, Meiko takes 0.05 hits a second against 2.17
  without it. It lives 57 s of the fight over 8 casts.
- **Twin Souls: Bulwark** is cast 0.71 to 0.80 times a minute, though its cooldown is 180 s. Earthbourne takes 36 s
  (20% of 180) off it at each Shatter Earth: casts at 14.33 s and 87.86 s, with Shatter Earth at 16.96, 54.16 and 86.49 s.
- **Earthen Skin** (legendary 665, effect 3139, Armor × 1.8 for 60 s) follows each Sibling's end: 7 applications against 8
  casts.
- **Spirit Armor** (effect 2420, Armor × 1.2 for 12 s) comes with each Spirit Refund: 38 events of it against 38 of Rising
  Spirit.
- **The Dragon** puts its absorb up at each Stone Shield cast: 37 absorbs of 1002854, each 2,718, 0.0600 of her 45,307 max
  health, at 37 Stone Shield casts. The share is row `Perk.MaxHealthBasedAbsorb.Tanks.MaxHealthPercentage` 0.06 of her
  `CharacterID.Hero.Meiko` entry of `GA_Perk_Passive_MaxHealthBasedAbsorb`'s Hero To Data Map. Her entry of the protective
  enchants' Hero To Data Map (`GA_Perk_Passive_DamageToHeal` offset 721, `GA_Perk_Passive_MaxHealthBasedAbsorb` offset 997)
  has the tag `CustomAssetTags.Meiko.DamageSoakBuff.Ability`, and Stone Shield alone has that tag.
- **Enfeebled** (2487) is on every enemy the vortex hits: 107 applications and 3,079 refreshes, each 5 s, all from ability
  1120. It multiplies the enemy's DamageScale by tuning `Enfeeble.TargetDamageScaleMultiplier` of ability 1120
  (MultiplyCompound) for `Enfeeble.Duration`. A damage pattern's hit takes its enemy's DamageScale, Enfeebled's included.
- **Spirited Vortex's buff** is effect 1570 on Meiko for the vortex's time: DodgeChance + 0.15 (Additive) for 30 s (game
  data `GE_Meiko_DurationalAoeDamageBuff_BuffIcon`, SetByCaller.DodgeChance, row
  `Meiko.DurationalAoeDamageBuff.DodgeChanceIncrease`). The vortex's hits are logged under 1120.
- **Spirited Strikes** (effect 1534, from Double Palm Strike, ability 1105): incoming magical damage × 0.75
  (row `Meiko.MeleeDamageImmediateSelfBuff.Buff.IncomingMagicDamageMultiplier`, compounding) and parry chance + 0.05 (row
  `Meiko.MeleeDamageImmediateSelfBuff.Buff.ParryChanceIncrease`, additive) for 30 s (row
  `Meiko.MeleeDamageImmediateSelfBuff.Buff.Duration`). The tooltip's 25% matches the row. 14 applications and 7 refreshes
  of 1001534, each 30 s, from ability 1105.
- **Resonance of Earth** (talent 90) puts effect 1512 on Meiko at a Stone Shield cast: IncomingDamageMultiplier ×
  `Constants.IncomingDamageMultiplierDamageMultiplier` (MultiplyCompound) for 8 s. 35 applications of 1001512 of 8 s from
  ability 1122, one at each of the 37 Stone Shield casts but two refreshes.
- **Stagger** (ability 1116) has all of Meiko's interrupts: 10 in this fight (Frenzy 2039 among them) and 13 in
  GXFz3pZ94aQr2chV fight 3 (Sinnari's Wrath 1618 among them).
- **Warden of the Temple's** 2447 goes at the Palm finisher it enhances (@ 38.902).
- **Serenity** is cast at full health at the median cast in the three fights, 8 to 13 auto attacks apart.
- **Serenity's stacks** at a cast are in Earthwell's 2449, at 0.1 s a stack. They are the heal's own: its log heal over
  2.2 × Agility × (1 + 0.4 × stacks) is 1 at the median. Under 50 stacks they are the auto attacks + 5 a kick + 1 an
  Earthfist Barrage hit (+ 25 of a Warden-enhanced Double Palm Strike) at 79 of 96 casts in the three fights
  (7Zmfx9gq6HjvThzc fight 2, GXFz3pZ94aQr2chV fight 3, Hzc78X3TFPvMVnhb fight 3). A kick is
  Lashing Stormkick's own or Perfect Storm's (2310), and each hits 5 enemies or more there (Whipping Apex's cap).
- **Spirited Vortex's dodge,** over the 16 fights: 23.4% of the dodgeable hits under a plain vortex (2,882 hits, 20.0%
  expected), 29.8% under a Warden-enhanced one (20,587 hits, 35.0% expected), 5.1% under none (1,785 hits, 5.0%). Warden's
  1002447 goes at the cast of 449 of 555 vortexes and 399 of 583 Double Palm Strikes.
- **Double Palm Strike** is cast about as often as Spirited Vortex (583 against 555 over the 16 fights), 21 to 33 s apart in
  the three fights: Spirited Strikes runs 30 s.

- **Spirited Vortex's dodge needs no talent** on patch 5.2.0. Build 27271866's records name Warden of the Temple beside its
  0.15. In 11 fights of players with no 1002447, 19.0% of 7,263 dodgeable hits under a vortex were dodged, and 4.5% of 1,749
  under none.

## Everlasting Spirit

Sources: the graphs of `GA_Meiko_InstantSelfDefensive` and
`GA_Meiko_Talent_Passive_InstantSelfDefensive_DamageReductionLessHeal_AoeDamage`, and the logs of two players on patch 5.2.0.

- **The pulse comes at each Serenity cast:** every one of 934 hits of 1002450 is within 10 ms of 1001510's application
  (gaLC2c3qKvhAxBtp fight 1, KXvaNWGpZqRVwQ6g fights 13 and 15).
- **The pulse is 0.35 of Agility × (1 + 0.4 × stacks):** the graph sets its DamageScale to 1 + 0.4 × stacks (417 to 509). An
  exact replay matches all 934 hits, at a log/engine ratio of 1.018, 0.977 and 0.990 for the three fights.
- **Each stack is 0.5%**, to 25% at Serenity's 50 stacks, for every school. The effect multiplies with Stone Shield's 0.65,
  Resonance of Earth's 0.8 and Twin Souls: Army of One's 0.6.
- **Effect 1510** multiplies IncomingDamageMultiplier (MultiplyCompound) by 1 - 0.005 × stacks for 9 s. Serenity removes the
  effect before it applies the next, at 0 stacks too (1990 to 2523).

## Forbidden Technique

Sources: the graph of `GA_Meiko_Passive_Talent_MeleeDamageImmediateSelfBuff_DamageBuilder_Active`, and
ZX3zLJKp4fYc6yHF fight 27 (patch 5.2.0). 150 of its 151 eruption hits are in the engine's spread, at 0.999 of the engine's
damage. In 3M2vWr8taxVfTQFY fight 53 (patch 0.5.0.0), 545 of 549 eruption hits match, 530 of them in the spread.

- **The mark** starts at 1 stack. Each Earthfist Barrage hit on the marked enemy adds one, to 50 (1112's tag
  `CustomAssetTags.Meiko.ChanneledHeavyDamage.Ability`). Its duration never refreshes.
- **The reduction** (effect 3140) is on Meiko and covers every enemy's damage. At each eruption it adds 0.012 × the mark's
  highest stacks to PhysicalDamageReduction and MagicDamageReduction for 18 s. Its sum with others on those attributes is
  one factor, clamp(1 - sum, 0, 1), that multiplies with Everlasting Spirit's. The eruption leaves the mark at 1 stack
  (3372 to 4046). The mark's end applies the reduction again without counting the stacks added since the last eruption
  (4071 to 4492).
- **A refresh keeps the value:** while 3140 is up, an eruption or a mark's end restarts its 18 s alone. In
  86f3dQAv4zZnG7bt fight 28 (an earlier build), 6 stacks then 11 stayed 7.2%, and 4 then 6 stayed 4.8%.
- **A Double Palm Strike** puts the mark on before its hit, so the mark accumulates 18% of that hit (1001508 is 1 ms ahead
  of 1105's damage).
- **Damage that counts** is the final hit, after crit, of an ability Meiko holds as it lands. Auto attacks, damage over time
  and trait procs count (graph 4623 to 5132).
- **Damage left out:** the eruption's own, a proc's that the eruption sets off, and every hit of the weapon ability,
  Al'zerac's Shackle's 1000063 and 1000065 too (`Tags To Avoid` has `AbilityType.Weapon`, 4786 to 4909).
- **Spirited Vortex** counts at its cast's hit. Meiko holds one finisher at a time, so a later hit counts only while the
  vortex is the primed finisher (Spirit Palm, then Earth Fist). The logs show the vortex's share, and the graph does not name it.
- **Falloff** counts the enemies beside the marked one: sqrt(5 / others) above 5 others (2391 to 2552).
- **Heal:** the graph never applies its Heal Effect, so `DamageToHealingScaler` 0.25 has no use.

## Game values

Each hand-written coefficient is a game data placeholder of the ability's tooltip, as a share of Agility.

| Ability | Placeholder | Coefficient |
|---|---|---|
| Double Palm Strike | DoublePalmDmg | 12.532 |
| Rising Earth | RisingEarthDmg | 4.8544 |
| Rising Storm | RisingStrmDmg | 2.4256 |
| Shatter Earth's slam (effect 1557, logged under 1115) | ShatterEarthAoeDmg | 7.46 |
| Shatter Earth's quake (effect 1556) | ShatterEarthTickDmg (Dot.AgilityCoefficient) | 1.42 |
| Sibling of Wind | ArmyOneDmg (`Meiko.DurationalMultipleTeleportDamage.AgilityCoefficient`) | 1.316 |

- **Rising Storm's** damage falls off beyond 5 enemies (game data targetCountFalloff of effect 1531).
- **Twin Souls: Army of One** (ability 1110) costs 100 Spirit Points and grants Spirit of Heroism (+30% Haste). Its buff is
  effect 1547.

## Replay matches

| Fight | Hits matched | Damage of log |
|---|---|---|
| 2NwV9b6jdhFnzXJk fight 2 | 97.6% | 99.8% |
| 3M2vWr8taxVfTQFY fight 53 | 99.0% | 100.6% |
| 7Zmfx9gq6HjvThzc fight 1 | 97.9% | 99.9% |
| 7Zmfx9gq6HjvThzc fight 2 | 99.2% | 100.8% |
| BWFTRPJkz24QLjxM fight 2 | 99.1% | 99.9% |
| DYL3Ph6Fkgp8jVbw fight 1 | 98.3% | 100.6% |
| fXyzwGcQkTrLD34R fight 4 | 96.9% | 98.0% |
| GXFz3pZ94aQr2chV fight 3 | 98.6% | 101.9% |
| gZdryvDb9th8XxqM fight 5 | 98.8% | 100.2% |
| Hzc78X3TFPvMVnhb fight 3 | 98.9% | 99.9% |
| kYCNMwGW6cRKngr2 fight 2 | 98.6% | 100.2% |
| P1yMmDGAWhnHNXTQ fight 16 | 99.1% | 101.5% |
| PFtrX9RZJxmv1QfT fight 2 | 99.2% | 100.3% |
| PrW4639VM7hYFD2g fight 13 | 99.6% | 101.4% |
| VTghN4MvYn73PW9k fight 1 | 98.7% | 99.6% |
| xPntaRwjmCWcqVfg fight 3 | 98.0% | 99.6% |

## Known gaps

- **The quake** ticks on a timer of its own on each enemy the slam struck: 19,066 of the 21,392 logged ticks match an
  engine tick (92.6% of its damage in an exact replay).
- **Free dice** come in at 94.4% of the logs' damage, from free-dice variance in the game's own mechanics. The players
  time Rising Storm and Lashing Stormkick to the Stormfall their refunds gave back. With the refunds at random on the
  logged casts, a free-dice run consumes 12% fewer Stormfall charges (1,942 against 2,208 over 16 fights), and Warden
  of the Temple enhances 21% fewer Double Palm Strikes (315 against 397). The exact replay's Spirit Refunds are 733 of
  3,145 rolls against 769 expected. Lashing Stormkick (87.9%) and Spirited Vortex (91.3%) have most of the gap.
- **Shattering Obelisk:** its pulses come from damage the Sibling of Earth takes, so they are a defensive proc. The proc
  fires in a replay only, at the log's pulses, with the log's amount. No log has the talent.

## Unverified

Will of Stone is built from its tooltip and the game data. No log has confirmed it. Will
of Stone's Shatter Earth applies Spirited Strikes and a vortex (game data
`GA_Meiko_Passive_Talent_MoveToLocationAoeDamage_ApplyBuffs` 659 to 1939).
Tectonic Impact is in 3M2vWr8taxVfTQFY fight 53 alone. There, a Double Palm Strike
while Forbidden Technique is active erupts the active one at once (33 times within 0.05s of the strike), so the mark is
on one target at a time.
Forbidden Technique's fifth eruption at 30 s is taken as the mark's end, so the stacks gained since the fourth are lost. The
game may erupt before the mark expires. The effect of Meiko's death on a live mark is unknown.
Will of Stone's vortex counts for the mark while the vortex is the primed finisher alone, and a proc that an eruption sets
off is lost: both are inferred from the graphs. The game's eruption has no damage spread, and the sim's has the spread of
every hit.
