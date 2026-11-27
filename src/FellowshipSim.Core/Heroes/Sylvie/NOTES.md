# Sylvie: what the combat logs and the game data show

The 21 Sylvie slices of `data/fights` (18 of the current patch's level; the three at level 82 are refused). Game data is
of build 26320967 (game-data-authority, Blueprints of `Game/Abilities/Heroes/Mosse/`).

## Resources

- Mana is resource type 1 in hundredths: 144000 at 1440. In combat it rises 7.2 a second between casts
  (xkGbdm8aNDwTcgjF fight 17: 118903 to 119623 in 1.0 s at 21.4 s; the record's ManaRegenRate 0.0005 per 0.1 s).
- The Pink Flutterflies are resource type 5: 400 (4) at the pull, 0 once an overcharged Fluttercall: Heal sends four.
- The Blue Flutterfly is on Sylvie at the pull: Fluttercall: Embrace (1001486) is in her `combatantinfo` auras. Its x1.5
  is on the heals of Fluttercall: Heal and Restore Life alone; its x0.8 is on every Mana cost (game data). In a fight with
  no Fluttercall: Protect cast the log has no event of it (HrNZ6wQfFKGxybDR fight 1, kYCNMwGW6cRKngr2 fight 2): those
  fights' Flutterfly heals are 1.5 times the heals without it.

## Heals

- Fluttercall: Heal's ticks are 1001445. With Synchronized Fluttering a cast is two `cast` events about 0.9 s apart (the
  first at the begin of the overcharge) and four `applybuff` of 1001445. The ticks are 1.5 s / Haste for 12 s after each
  assignment and 3 s / Haste after it (xkGbdm8aNDwTcgjF fight 17, target 2: 1.0 s from 18.7 s to 30.5 s, then 1.7 s).
- Restore Life's direct heal is 1061, 2 s / Haste after the cast; its heal over time is 1001448.
- A Restore Life cast removes 1001445 from two members at the cast, or from none while two Pink Flutterflies are idle
  (xkGbdm8aNDwTcgjF fight 17: 27 of 46 casts remove two, 19 none; p8VJDcBdxa7ghqG3 fight 124: 37 of 63 two, 1 one, 25
  none). 1001445 comes back only with a Fluttercall: Heal cast.
- An Enfeebling Rootsap's debuff 1002232 is 10.03 s (xkGbdm8aNDwTcgjF fight 17 at 64.540). The logs do not name a hit's
  vine; game data has the commanded vine throw no more and wither at the debuff's end.
- Life Petal's ticks are 1072. Most of its heals are Symbiosis's extra ticks at 25% power on each Prickly Vine hit (73,446
  heals for 1,062 casts).
- Heart Bloom's pulses (1075) heal each member in range the same amount: 0.0800 of the `amount + overheal` of the Flutterfly
  heals since the cast, the store kept from pulse to pulse (mThk4v1f8WGbBd7Q fight 1, v8rhNxVc3PwDqzBA fight 4,
  dBgbn8wD1RxL7Kma fight 9). No pulse crits. A pulse heals 3.74 members on average.
- Unyielding Bloom (1002172) is half of each pulse's overheal added to what is left, up to 10 x Intellect x (1 + Expertise)
  (game data), times (1 + Expertise); xkGbdm8aNDwTcgjF fight 17 shows its applications grow pulse by pulse to 7062 to 7990.
  Of 2,316 first absorbs, 2,286 are 0.5 x the overheal x (1 + Expertise) within 1% (8vb2pTAhFQRcktaD fight 2 at 24.187 s:
  1,734 of an overheal of 2,534 at Expertise 0.368; `UnyieldingBloomLogTests`).
- The Dragon's Embrace (1002854) comes at each Hidden Trail, 0.10 of max health (game data, the perk's `VigorMosse` row):
  51 of the 62 applications in the Sylvie slices have the engine's within 0.1 s and 1%.

## Damage

- Prickly Vine's throws are 1001440, the first 1.6 s after the spawn, then each 3 s, each vine at an enemy of its own.
  The damage is x(1 + Haste) at the spawn; the period has no haste (game data).
- Shroomsplosion's explosions are 1001474, each hitting every enemy near its target.

## Not yet explained

- In xkGbdm8aNDwTcgjF fight 17 Heart Bloom's pulses are 0.0924 of the Flutterfly healing since the cast, not 0.0800.
- Fluttercall: Heal and Restore Life read 0.95 of the log, the crit heals and the others alike (the replay pairs no log
  crit with an engine hit). The first heals of a fight, at one vine, read 1.00, and the ratio falls a little as vines
  grow (HrNZ6wQfFKGxybDR fight 1: 0.93 to 0.98 at 11 to 14 vines). Game data names a HealScale
  x1.25 on a target with `CharacterContext.LowHealth` (`GE_Mosse_Talent_IncreasedHealOnLowHealthTarget`, from
  `CAA_Talent_Mosse_PassiveTalent1`), whose threshold and talent are native and not built.
- Fluttercall: Heal has 63,354 engine ticks against 61,299 logged, 42,566 of them paired.
- Shroomsplosion's x1.2 `Talent.IncreasedDamage` needs `CAA_Talent_Mosse_PassiveTalent9`, whose talent is not known; it is
  not built, and Shroomsplosion reads 1.005 of the log without it.
