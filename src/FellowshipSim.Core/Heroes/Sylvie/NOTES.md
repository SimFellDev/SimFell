# Sylvie: what the combat logs and the game data show

The 21 Sylvie slices of `data/fights` (18 of the current patch's level; the three at level 82 are refused), and the 26
Sylvie slices of patch 0.5.1.0 of `docs/accuracy/sylvie-accuracy-v1.md`. Game data is of build 26320967
(game-data-authority, game-data-binary, Blueprints of `Game/Abilities/Heroes/Mosse/` and the shipping binary).

## Resources

- Mana is resource type 1 in hundredths: 144000 at 1440. In combat it rises 7.2 a second between casts
  (xkGbdm8aNDwTcgjF fight 17: 118903 to 119623 in 1.0 s at 21.4 s; the record's ManaRegenRate 0.0005 per 0.1 s).
- Her Spirit of Heroism is effect 2277, the healers' version (ability 1007, required tag `Character.Role.Healer`): Haste
  +0.3, ManaRegenRate x3, ManaRegenTickTime x0.5, 20 s. It is 1002277 in the logs (xkGbdm8aNDwTcgjF fight 17, 10
  applications; p8VJDcBdxa7ghqG3 fight 124).
- Under Spirit of Heroism (1002277: ManaRegenRate x3, ManaRegenTickTime x0.5) her Mana rises 2.16 every 2 server frames of
  1/30 s, about 32.4 a second, where the record's 0.05 s tick would give 43.2: a regeneration tick is a whole number of frames
  (a one-shot timer set again at each tick, fired in the first frame past its expiry; game-data-binary, hero tick 0x1453096E0,
  FTimerManager::Tick 0x144057ED0, NetServerMaxTickRate=30; kYCNMwGW6cRKngr2 fight 2: 762.45 at 118.376 to 797.01 at
  119.412, 16 ticks in 1.036 s; mThk4v1f8WGbBd7Q fight 1: 72.54 at 117.080 to 156.78 at 119.655, 39 ticks in 2.575 s).
  With it, of the 5,173 pre-cast checks under Spirit of Heroism, those with the engine's Mana above the log's by more than
  3 go from 3,974 to 41, and those below from 92 to 199. In these logs
  1002277 is an `applydebuff` of 38 s (XQHxvNmwRp8TcMJG fight 3: 133.513 to 171.520): Hero.Spirit.Buff.Duration 20 and
  GemBonus.HeroismDurationBonus.Medium 18 under the tag Gems.Heroism.DurationBonus.Medium
  (GEC_Shared_SpiritDurationCalculation).
- A Nettlebolt's Mana stays spent: its hit gives none back. No node of GA_Mosse_CastedSingleTargetProjectile, its damage
  effect 1480, its cost effect 1479 (Mana -5 x GMMC_Mosse_ManaCostScale: x0.8 under Fluttercall: Embrace), its projectile or
  the cost calculation gives Mana; the tooltip's "replenishes the Mana Cost it spends once it deals damage" has no data behind
  it. The cost is spent at the cast's end (FellowshipCommitHeroAbility, ubergraph 3842). The one Mana at its damage is Natural
  Knowledge's 0.01 x max Mana (ability 1580), 14.40 at 1440. Out of Spirit of Heroism and below full Mana, at 3,027 of
  3,352 Nettlebolt hits her Mana changes by whole regeneration ticks alone, and 117 show a gain of 4 or 5. With the cost
  given back at the hit, the replay's Mana is above the log's by more than 3 at 4,751 of 14,371 pre-cast checks out of
  Spirit of Heroism; without it, at 140.
- The Pink Flutterflies are resource type 5: 400 (4) at the pull, 0 once an overcharged Fluttercall: Heal sends four
  (xkGbdm8aNDwTcgjF fight 17 at 18.7 s). The count is the record's `HeroMaxResourcesTertiary`.
- The Blue Flutterfly is on Sylvie at the pull: Fluttercall: Embrace (1001486) is in her `combatantinfo` auras. Its x1.5
  is on the heals of Fluttercall: Heal and Restore Life alone; its x0.8 is on every Mana cost (game data). In a fight with
  no Fluttercall: Protect cast the log has no event of it (HrNZ6wQfFKGxybDR fight 1, kYCNMwGW6cRKngr2 fight 2): those
  fights' Flutterfly heals are 1.5 times the heals without it.

## Heals

- Fluttercall: Heal's ticks are 1001445. With Synchronized Fluttering a cast is two `cast` events about 0.9 s apart (the
  first at the begin of the overcharge) and four `applybuff` of 1001445. The ticks are 1.5 s / Haste for 12 s after each
  assignment and 3 s / Haste after it (xkGbdm8aNDwTcgjF fight 17, target 2: 1.0 s from 18.7 s to 30.5 s, then 1.7 s).
- A Fluttercall: Heal cast on members who all hold a Pink Flutterfly logs `applybuff` then `removebuff` of 1001445 on each in
  one millisecond, and the ticks go on: the removal ends the old instance (1,122 of 1,128 such pairs on the Sylvie player in 25
  of the 26 slices of patch 0.5.1.0; 3nm4cBv9ACQw7THd fight 7 at 27.116 and 45.881). The replay's aura state drops such a
  removal (`LogAuraTimeline`): the pre-cast checks of 1001445 on Sylvie that differ go from 1,164 to 82.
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
  dBgbn8wD1RxL7Kma fight 9). No pulse crits or spreads: 0 crits in 28,834 heals over the 21 slices. A pulse heals 3.74
  members on average. The pulses are 2.00 s apart with no haste (2.004 to 2.010 s in those three fights).
- Unyielding Bloom (1002172) is half of each pulse's overheal added to what is left, up to 10 x Intellect x (1 + Expertise)
  (game data), times (1 + Expertise); xkGbdm8aNDwTcgjF fight 17 shows its applications grow pulse by pulse to 7062 to 7990.
  Over the 26 Sylvie slices of patch 0.5.1.0, 3,558 of 3,593 first absorbs are 0.5 x the overheal x (1 + Expertise) within 1%
  (`UnyieldingBloomLogTests`; 8vb2pTAhFQRcktaD fight 2 at 24.187 s: 1,734 of an overheal of 2,534 at Expertise 0.368).
- On the other members, whose hits the replay does not deal, the log's absorbed parts of Sylvie's absorbs lower them
  (`Sylvie.TakeLoggedMemberAbsorbed`): over the 26 slices of patch 0.5.1.0, 8,784 spans of 1002172 from an application to its
  removal on another member lose 0.359 of the parts absorbed (66.5 M applied, 67.9 M absorbed, 42.1 M left), between 0.25
  (each part a crit's 0.5 x 0.5) and 0.50 (the effect's 0.5); on Sylvie, 0.353. With it, Unyielding Bloom's absorb calibration
  goes from 1.058 to 1.014 (re-applications on other members carried their whole first amount: 1.265 of the log's).
- Natural Protector's shield (1002240, extraAbilityGameID 1059) from a Safe Haven goes on each member once a haven, at its
  first gain of the haven's buff 1002269: over the 310 Safe Haven casts of the 26 slices of patch 0.5.1.0, 1,188 member-havens
  have one each (263 with the member leaving and coming back), 1,023 at the cast and 190 later, each in the millisecond of
  that member's first 1002269 (3nm4cBv9ACQw7THd fight 7: cast 28.349, member 76 at 31.623). Its absorb calibration goes from
  0.869 (1,355 engine applications for the log's 1,506) to 0.998 (1,554).
- The Dune's Grace (1002855, magic damage taken × 0.5) comes with Hidden Trail, between her casts. Under the log's aura her
  magic hits read 1.000 of the log's damage after mitigation with the aura at the log's events, and 2.000 where the engine
  lacked it (`ProtectiveEnchantAuraLogTests`).
- The Dragon's Embrace (1002854) comes at each Hidden Trail, 0.10 of max health (game data: the row
  `Perk.MaxHealthBasedAbsorb.VigorMosse.MaxHealthPercentage` 0.1, named in Sylvie's entry (`CharacterID.Hero.Mosse`) of
  `GA_Perk_Passive_MaxHealthBasedAbsorb`'s "Hero To Data Map"):
  62 of the 91 applications in the 26 Sylvie slices of patch 0.5.1.0 have the engine's within 0.1 s and 1%
  (`DragonsEmbraceHealerLogTests`; 52 of 72 in the slices before them, each of whose 20 others is late in a fight, with the
  engine's absorb 5% and then 10% above the log's).

## Damage taken

- Bluey's Gambit's x0.95 on Sylvie (effect 2291) has no log event (none of 1002291 in the 26 slices of patch 0.5.1.0), so its
  aura has no log ID and the replay keeps it. Effect 1486 (Fluttercall: Embrace) links it to its target under talent 26's
  tag, tested once as 1486 becomes a new active effect, and 1486's removal removes it (CRLinkedEffectComponent). The pull's
  1486 comes from the butterfly passive before the talents grant their tags (PossessedBy before Restart), so it has no 2291;
  a Fluttercall: Embrace cast's 1486 has it. With the talent and no Embrace cast her hits read the log's with no x0.95
  (J7Pxa8tqcnzAThCB fight 7, 107 hits; v8rhNxVc3PwDqzBA fight 4, 157 hits), and from the Embrace cast every hit reads the
  log's with it (T2qLPpmMkrAtJ9B1 fight 18 from 68.434 s, 345 hits; za2QymCwxMcqfH16 fight 20 from 62.815 s, 266 hits;
  before, 1.053 of the log's).
- Tranquil Resolve (Diamond, 1001927 x0.92 and 1001928 x0.76 on magic damage taken) comes to her in 9 of the 26 slices of
  patch 0.5.1.0, 86 gains; in TV8Bqb42jdLnF1JY fight 5 and T2qLPpmMkrAtJ9B1 fight 18 only under Anomalous Residue: Diamond
  (1002708), which raises her Diamond power in the fight to a rank her build lacks. A gain comes with a magic hit of its
  server tick and leaves it unreduced; the removal comes 6.01 s later, after the hits of its own tick, which it reduces
  (T2qLPpmMkrAtJ9B1 fight 18: 1928 at 378.588, its tick mitigated 968 of 14,739 and the next 6,894 of 14,711;
  TV8Bqb42jdLnF1JY fight 5: 1927 from 354.526 to 360.538, a reduced tick at 360.537). The replay holds it at the log's
  events, each after the hits of its tick (`ReplayDriver.FollowTranquilResolve`): Calamity Rift's ticks under it had read
  1.316 and 1.087 of the log's, 1 / 0.76 and 1 / 0.92, and Calamity Rift reads 1.039 in place of 1.063.

## Damage

- Prickly Vine's throws are 1001440, the first 1.6 s after the spawn, then each 3 s, each vine at an enemy of its own.
  The damage is x(1 + Haste) at the spawn; the period has no haste (game data).
- A vine throws 10 times: its wither is 28 s after its first throw (`BP_Mosse_ProjectileTurret` `DespawnTimer` and
  `FireProjectileTimer`). xkGbdm8aNDwTcgjF fight 17: the vine cast at 15.704 hits 65.1 from 17.309 to 44.222.
- The vine is destroyed 2 s after its wither (`StartDespawn` `Delay(2)`). Nurtured Haven's second comes at the wither; the
  Boomshroom and the end of the vine's 3% Flutterfly Healing come at the destroy. With the 10 throws and the destroy,
  Fluttercall: Heal reads 0.958 to 0.999 of the log and Restore Life 0.954 to 0.997 and 0.943 to 0.984: the heals'
  common 5% was the vines counted for 27 s where they count for about 31.6 s.
- Each throw is one thorn at one enemy (`FireProjectile` calls `SpawnProjectile` once). The rows
  `Mosse.ProjectileTurret.MaxNumAdditionalTargets` 2 and `AdditionalTargetMaxDistance` 700 reach the vine and no Blueprint
  reads them. The logs agree: over the 21 slices, another enemy the hero hit within 1 s has a vine hit within 100 ms of a
  vine hit at 7% to 9% of pairs at any distance from 0 to 800, with no step at 700. Hits of two vines in one server frame
  are each a log group of their own (`ReplayOptions.SingleTargetHitIds`).
- Shroomsplosion's explosions are 1001474, each hitting every enemy near its target.
- Martial Initiative (1002174, x1.1 Main Stat and x0.85 damage taken) comes as the Twilight Skybolt cast resolves, before
  its hit or heal: GA_Trait_Passive_WeaponDamageReductionPrimaryStatIncrease applies it in WaitForAbilityCommit(
  AbilityType.Weapon), and Twilight Skybolt's graph commits (ubergraph 910) before it makes its spec (295); the cast, the
  `applybuff` and the hit share a millisecond (3nm4cBv9ACQw7THd fight 7 at 237.803). Its refresh lasts the duration and the
  time left, up to 0.3 x the duration (`EffectLogic.CarryOverDuration`, CRAbilitySystemGlobals
  `GameplayEffectRefreshDurationCarryOverLimit` 0.3; 3nm4cBv9ACQw7THd fight 7, 6.4 s: 8.192 s with 1.76 s left at 29.516,
  8.320 s with 2.59 s left at 119.510; kYCNMwGW6cRKngr2 fight 2: 7.321 s with 0.89 s left at 22.708). With both, Twilight
  Skybolt's damage calibration goes from 1.028 to 1.002 (crits 1.028 to 1.004), its heal from 0.914 to 0.985, and the
  pre-cast issues of 1002174 from 352 to 0.
- Twilight Skybolt's casts name target -1, and its hit strikes an enemy of its own: 81 of its 1,505 hits in the 26 slices of
  patch 0.5.1.0 strike another enemy than her target, each in the cast's millisecond (3nm4cBv9ACQw7THd fight 7 at 29.515,
  Cv2g1xmVtpGnjzL3 fight 13 at 499.113, CwmX2Tb8GA6hyc1v fight 8 at 91.500). The replay strikes the log's enemy
  (`TwilightSkybolt.StruckEnemy`): of the log's 1,505 hits, 1,423 matched with 81 engine-only hits before, all 1,505 matched
  with none after.

## Gear

- Seized Opportunity's counter (1002111) takes a stack at each crit of her damage and of her heals, direct or periodic, on
  any member, all-overheal ones too (GA_Trait_Passive_CritsToIncreasedCritRating, ubergraph 928; the crit event sender
  0x1452E4900). While the buff (1002110) is down, her damage crits and heal crits equal the counter's stacks in each of the
  14 slices with the sigil (3tM2NRFDCnhkqdx6 fight 7: 344 + 492 = 836; mThk4v1f8WGbBd7Q fight 1: 780 + 1,204 = 1,984).
  Pre-cast checks that differ: the counter 3,502 of 4,933 before, 1,184 of 4,607 after; the buff 638 of 10,383 before, 152 of
  10,200.
- Vengeful Soul (1002163) rolls its 3 procs a minute on her heal crits as on her damage crits, one roll state for both
  (GA_Trait_Passive_CritsToIncreasedPrimaryStatBuff, ubergraph 987 and 122): of its 799 gains, 294 share their millisecond
  with a Prickly Vine crit, 361 with a Fluttercall: Heal crit and 182 with a Life Petal crit. Pre-cast checks that differ:
  423 of 4,592 before, 126 of 4,499 after.
- Hunter's Focus (Trait : Focused Haste, 1002141) counts a Twilight Skybolt on the enemy it struck: a bolt striking another
  enemy than the focus logs `removebuff` and `applybuff` of 1002141 in the cast's millisecond (kYCNMwGW6cRKngr2 fight 2 at
  108.657). A Skybolt that heals a member gives it nothing: no stack, no refresh, no removal (the listener, ability 1481,
  returns at a friendly or neutral commit target, ubergraph 1227 to 1554; all 1,505 Skybolt casts that struck an enemy log
  an event of 1002141 within 50 ms, and none of the 659 that healed does, except 35 within 5 ms of a Nettlebolt, Prickly Vine
  or Shroomsplosion cast; gZdryvDb9th8XxqM fight 5 at 18.102, 18.769 and 552.945). Pre-cast checks that differ: 495 of
  25,349 before the struck enemy, 363 after it, 114 (in 23 slices) with the heals.
- Adrenaline Rush - II (1001940) comes with a non-crit direct hit or a non-crit direct heal of hers on a target at or below
  0.3 of its health before it, an enemy or a member (GA_GemBonus_HastePercentageBonusWhenTargettingUnhealthyTargetMedium,
  ubergraph 364 and 152-226; a crit or a tick has a child tag, which its exact wait does not take; LowHealth is Health <=
  MaxHealth x 0.3, LowHealthFractionTheshold, set in the target's next Tick). Of her heals on a member at or below 0.3
  before the heal, 355 of 587 non-crit direct ones come with a gain, 15 of 127 crits and 2 of 443 ticks; of her damage over
  time ticks on such an enemy, 22 of 14,834. Pre-cast checks that differ: 203 of 13,816 before, 77 of 13,694 after (81 with
  the target's health after the hit).

## Unverified

- Rowdy Rootsap's sphere ends with the Rootsap debuff, taken as export effect 2232 (10 s); the match of that ID to the
  Blueprint's debuff is unconfirmed.

- Petal Germination's Life Petal cooldown reductions are ability 1052's `CooldownReductionInSecondsDamage` 1.5 at each
  Nettlebolt damage event and `CooldownReductionInSecondsCrit` 3 at a crit.
- Saving Grace (talent 664) is effects 3133 (the buff) and 3134 (Saving Grace: Exhausted, 30 s) on the ally. No Sylvie in
  the logs has the talent; the values are game data alone.
- Sprouting Nettles (talent 659) rolls as ability 1049: 2 procs a minute times (1 + Haste). The proc is effect 1419,
  consumed by the next Nettlebolt. That Nettlebolt's two additional bolts follow 0.03 s apart.

## Not yet explained

- In xkGbdm8aNDwTcgjF fight 17 Heart Bloom's pulses are 0.0924 of the Flutterfly healing since the cast, not 0.0800.
- Heart Bloom reads 0.991 of the log over the 26 slices of patch 0.5.1.0, with 36,751 engine pulses for the log's 36,795
  (0.938 over the 21 slices before them).
- Life Petal reads 0.996 of the log over its 57,308 pairs in the 26 slices of patch 0.5.1.0, with 67,555 engine heals for
  the log's 66,054. In xkGbdm8aNDwTcgjF fight 17 the first ticks read 0.72 (21.672 s: log 3701, engine 2679). Its pairs mix
  the ticks of two petals and Symbiosis's ticks, and the vine's engine-only throws (4,137) give Symbiosis ticks the log
  does not have.
- Game data names a HealScale x1.25 on a target with `CharacterContext.LowHealth`
  (`GE_Mosse_Talent_IncreasedHealOnLowHealthTarget`, from `CAA_Talent_Mosse_PassiveTalent1`), whose threshold and talent
  are native and not built.
- Fluttercall: Heal has 92,059 engine ticks for the log's 89,076 in the 26 slices of patch 0.5.1.0, 59,534 of them paired.
- Shroomsplosion's x1.2 `Talent.IncreasedDamage` needs `CAA_Talent_Mosse_PassiveTalent9`, whose talent is not known; it is
  not built, and Shroomsplosion reads 1.005 of the log without it.
- Prickly Vine's hit counts (A2), over the 26 slices of patch 0.5.1.0: of the log's 89,796 hits 87,826 are matched (97.8%),
  1,970 missing, and the engine has 4,137 hits more (4.6%). In 3nm4cBv9ACQw7THd fight 7, 37 of 104 cast vines lack their
  first throw at 1.6 s in the log, and 43 of 240 vines of other sources lack throws spread over their 4th to 10th. Nine
  throws a vine give 80,706 matched, 9,090 missing and 2,564 engine-only; ticks paired only on the vine's own enemy give
  24,987 matched. Sources checked (game-data-authority): `BP_Mosse_ProjectileTurret`'s ubergraph has launch k at r + 1.3052
  + 3k s after the spawn (r = RandomFloatInRange(0, 0.4), 523; `AMT_Mosse_Vine_AttackRanged` CastEndMarker 0.3052; the
  looping FireProjectileTimer, 6708-6989) and the deactivation at r + 29.3052 s (DespawnTimer, 7017-7311): 10 launches, the
  10th 1 s before the end. A launch with no valid main target is lost (1527-1620). Cast, Spirit Refund and Jubilee vines
  share the spawner and the timers. A vine keeps one main target, the cast's enemy, and from 1 s after its spawn tests it
  each server frame from its own position (`CrApplyTransformTargetingFilters`, 2985): alive, in combat, not friendly, in line
  of sight, and within 6000 of the vine (`Mosse.ProjectileTurret.MaxRange`, `AddFilter_Distance`, set at
  `AC_Mosse_ProjectileTurretHandler` 354). On a fail it takes the closest HeroThreat candidate (`AcquireTargets_HeroThreat`,
  `ClosestActorSet`, 2108), or none. A Spirit Refund's vine starts with no target. The thorn homes, and fades with no hit when
  its target becomes invalid in flight (`BP_Mosse_ProjectileTurret_Projectile` 704). The test's states are Alive, Targetable
  (no Status.Untargetable or CharacterStatus.Untargetable), Hittable (no CharacterStatus.Unhittable) and the target's own
  CharacterContext.InCombat (game-data-binary, `AddFilter_CharacterContext` 0x148CA51D0, per-target test 0x1450F49C0). The
  new target is the enemy closest to Sylvie, not to the vine, among the enemies with her on their threat list, in range and
  line of sight of her (`AcquireTargets_HeroThreat` 0x1450FB130, `ClosestActorSet` 0x145103070); an enemy enters that set
  once an effect of hers lands on it or on a member it threatens (0x1452EFFC0). The log has no line of sight, threat list,
  targetable or combat state. No source gives 9 throws or a lost first throw. In XQHxvNmwRp8TcMJG fight 3 (one
  enemy), of 97 cast vines with a first hit 1.30 to 1.87 s after the cast, a hit within 0.12 s of first + 3k is there for
  k = 1 to 9 at 76, 69, 72, 61, 49, 50, 52, 51 and 54: throws go missing in the middle of a vine's life (cast at 605.861:
  throws 0, 1 and 3; at 613.674: 0 and 9). A launch with no valid main target gives such a gap. The engine throws at every
  one. Of the engine's 4,137 throws with no log hit (3.96 M damage, 0.8% of her log damage), 1,941 strike an enemy with no
  log damage of hers within 1.5 s, and 1,024 come with no log vine hit on any enemy within 1.5 s (XQHxvNmwRp8TcMJG fight 3:
  no vine hit from 617.381, the last on enemy 18.2, to 639.389, the first on enemy 22). Of her 3,393 vine casts at an
  enemy, 3,091 (91.1%) have a vine hit on that enemy 1.2 to 2.0 s after the cast, falling with her distance to it at the
  cast, in the log's position units: 97.2% under 500, 95.6% at 500 to 1,000, 92.5% at 1,000 to 1,500, 81% to 84% at 1,500
  to 3,000, with no step; 75.6% at an enemy she had not hit before.
- Mana (A4): 757 of the 19,544 pre-cast checks differ by more than 3 (the reviews' Mana findings: 3,028 of 78,176, four
  readings a check): out of Spirit of Heroism 55 high and 462 low, under it
  41 high and 199 low. The lows out of it are most often 10.4 and 9.7 (143), one Natural Knowledge gain (ability 1580, 0.01 x
  max Mana at each Nettlebolt damage) less a cost of 4, and 59.2 and 62.4 (58) (3tM2NRFDCnhkqdx6 fight 7 at 61.843: a gain of
  15.12 in the log at 61.075). 10.4 is also Prickly Vine's cost under the Blue Flutterfly less Nettlebolt's (14.4 - 4.0), and
  59.2 Life Petal's less Nettlebolt's (63.2 - 4.0): a Spirit Refund gives back the cost it rolled on 0.2 s later
  (`Hero.SpiritRefundDelaySeconds`). The replay's proof of one is a Rising Spirit (1003115) gain, and the first roll of its
  millisecond claims it (`LogOutcomeSource.ClaimAuraEvidence`). A Nettlebolt's cost is spent at its cast's end, before an
  instant cast of the same millisecond. In 3tM2NRFDCnhkqdx6 fight 7, Rising Spirit's gain at 60.809 shares its millisecond
  with a Nettlebolt's end and a Prickly Vine cast, and her Mana rises 14.40 beyond its regeneration by 61.075. Of the 533
  Rising Spirit gains sharing 5 ms with a Nettlebolt's end and one other cast, the Mana 0.25 s later rises by the other
  cast's cost at some (Prickly Vine's 14.4: 22) and by Nettlebolt's 4.0 at others (Prickly Vine: 11; Life Petal: 11). The
  frame rule of the regeneration tick has its source in the binary (Resources section). Sources checked (game-data-authority):
  the Spirit proc rolls on each Mana decrease and gives the decrease back 0.2 s later (`GA_Mosse_Passive_SpiritProcHandler`,
  ability 1063, 149 to 452; `Hero.SpiritProcRefundResource.Delay`); Natural Knowledge is 0.01 x MaxMana with no multiplier
  (`GA_Mosse_Passive_Talent_CastedSingleTargetProjectile_DamageToMana` 344 to 648); no Sylvie effect modifies MaxMana or a
  Mana gain (her 117 effects' modifiers).
- Seized Opportunity's counter (1002111, A6): 1,180 of 4,608 pre-cast checks differ, in 14 slices. The replay's heals are not the log's
  one for one (Fluttercall: Heal has 92,059 engine ticks for the log's 89,076), and an engine heal with no log heal rolls
  its own crit. Sources checked: GA_Trait_Passive_CritsToIncreasedCritRating and the crit event sender (Gear section).
- Fluttercall: Heal on Sylvie (1001445, A7): 82 of 14,109 pre-cast checks differ, in 13 slices (kYCNMwGW6cRKngr2 fight
  2: 27; n2vwhcAxbmtB4GNK fight 1: 13; v8rhNxVc3PwDqzBA fight 4: 11). 57 come after a Restore Life cast, 45 of them with
  the log's flutterfly on her and not the engine's, and 24 after a Fluttercall: Heal cast, each with the engine's and not
  the log's. In kYCNMwGW6cRKngr2 fight 2 the log has no aura event of 1001445 before 219.061, only ticks: all four members
  tick up to 210.946, a Restore Life on member 5 at 211.312 stops the ticks of members 2 and 5 and not hers (at full health,
  as member 5), and the overcharged Fluttercall: Heal cast at 219.060 sends four again; the engine calls hers away. Game
  data (game-data-authority): `AcquirePinkButterflies` scores an idle flutterfly -1, the cast's `IgnoreEffectHolder` 2 and
  any other holder 1 - Health / MaxHealth, health alone, and takes the lowest (728 to 1968); Restore Life passes no
  `IgnoreEffectHolder` (`GA_Mosse_PinkButterfly_Double` 188). Members at full health tie at 0, and the tie takes the
  flutterfly she applied first (game-data-binary: `CrGetLowestValueIndex` 0x1452213B0 keeps the earlier index on an equal
  value; `CROutgoingEffectCacheComponent`'s array is in application order, a new application at its end, 0x14527DBD0),
  as the engine's `FluttercallHeal` takes the earliest assignment. In kYCNMwGW6cRKngr2 fight 2 the four flutterflies were
  sent before the log begins, so their order is not in the log.
- Hunter's Focus (Trait : Focused Haste, 1002141, A9): 114 of 22,497 pre-cast checks differ, in 23 slices (gZdryvDb9th8XxqM
  fight 5: 16; mThk4v1f8WGbBd7Q fight 1: 10); 59 come after a Nettlebolt cast and 47 after a Prickly Vine cast. Sources
  checked: the listener, ability 1481, ubergraph 1227 to 1554 (Gear section).
- Seized Opportunity's buff (1002110, A8): 153 of 10,201 pre-cast checks differ, in 14 slices, 96 with the log's buff and
  not the engine's and 57 the reverse; 55 come after a Nettlebolt cast and 21 after a Prickly Vine cast. The buff comes
  with the counter (A6), and the counter's differences move it. Sources checked: GA_Trait_Passive_CritsToIncreasedCritRating
  and the crit event sender (Gear section).
- Vengeful Soul (1002163, A10): 123 of 4,498 pre-cast checks differ, in 6 slices, 91 with the log's buff and not the
  engine's and 32 the reverse; 57 come after a Nettlebolt cast. The log's gains at the checks the engine misses come with
  her Fluttercall: Heal crit ticks (CwmX2Tb8GA6hyc1v fight 8 at 26.783, on member 81; ZLF23DY8jh4Xb6mC fight 10 at 67.846
  and 560.369), and the replay's Fluttercall: Heal ticks pair with 59,534 of the log's 89,076. Sources checked:
  GA_Trait_Passive_CritsToIncreasedPrimaryStatBuff and the crit event sender (Gear section).
- Damage taken, the engine's after mitigation over the log's: Calamity Rift (1000928, A14) 1.039 (1.063 before Tranquil
  Resolve followed the log), Titanic Slam (1450, A16) 1.059, Winterbane (1816, A19) 1.080 and Shadow Lord's Aura (1530,
  A24) 1.028. Calamity Rift's ticks at 1.316 and 1.087 were Tranquil Resolve's 1928 and 1927 on her in the log and not in
  the replay (Damage taken section). Game data (game-data-authority): each 3 s tick's SetByCaller.DamageScale is the sum over
  every rift of the map of `Curve_FK_BossFreezingWaterlord_SpawnPuddle_DistanceDamageMultiplier` at her horizontal distance
  past the rift's 200 radius (1.0 inside, 0.6, 0.3 and 0.1 by 500 steps; `GA_FK_BossFreezingWaterlord_ExplodePuddles`
  945 to 1230), a source term the log's `unmitigatedAmount` has in it; the preset `EnemyMagicalArea` takes Avoidance, the
  incoming, magical and area multipliers and Magic Damage Reduction, and no Armor. Once the hits with an `absorbed` field
  above their `absorbed` events (Health corrections) are left out, Winterbane and Shadow Lord's Aura read 0.995 to 1.008 in
  each fight and Titanic Slam 1.000 to 1.081 (LZrvqD2WJaRwYkng fight 1, 2 hits); the hits left out read 1.13 to 1.33.
- Spirit (A5): the pre-cast checks with the engine's Spirit off the log's by more than 2 are 182 of 19,544, 105 low and 77
  high (the reviews' Spirit findings: 202 of 18,295 checks in 24 slices, 111 low and 91 high); 85 of them are off by a
  whole number of points. 36 of the 156 checks going off after an agreeing one have an enemy
  death since that check, against 1,890 of 19,180 agreeing checks (the shared `Hero.EarnSpiritPoints` gives the Spirit of an
  enemy's health lost, and the rest at its death). Sources checked (game-data-authority): the Spirit proc on each Mana
  decrease gives 1 point (`Mosse.SpiritProc.ResourceRefund.FlatSpiritPointGain`, `GA_Mosse_Passive_SpiritProcHandler` 629),
  a whole point the engine gives with each Spirit Refund; every gain is x4 once the dungeon timer has expired
  (`GEC_Shared_SpiritPointGainCalculation`, `Hero.SpiritPointGain.DungeonTimerExpiredMultiplier`); her rows
  `Mosse.Passive.IncreasedSpiritGenerationDamage.Scale` 1 and `Mosse.Passive.IncreasedSpiritGenerationHeal.Scale` 1.5 and the
  attributes SpiritGenerationDamage and SpiritGenerationHeal (0.04 each on hero 14) have no reader in the binary or in the
  shared graphs read (game-data-binary). Each hit of any member gives every living member SpiritPointValue x
  min(MaxHealth, |TotalHealthChange|) / MaxHealth x 0.25 (`GA_Shared_Passive_SpiritMechanic`, ability 1007, 15 to 1188),
  TotalHealthChange with the absorbed part; no graph gives Spirit for healing or at a death (a search of the build's
  packages for the Spirit grant's imports and names, game-data-binary); the other grants are a committed weapon ability
  under `GA_Trait_Passive_WeaponAndSpiritPoints` (1027 to 1611) and a dungeon modifier's; the regeneration tick
  (0x145309990) and the clamp to MaxSpiritPoints with no rounding (0x1450F0BA0) are native; the refund chance is s / (s + 1)
  + SpiritRefundChanceFlatIncrease, s = Spirit x SpiritRefundChanceScale (0x145311670). The engine gives no Spirit for
  healing.
- Adrenaline Rush - II (1001940, A12): with the trigger of the Gear section, 77 of 13,694 pre-cast checks differ, 18 with
  the engine's and not the log's and 59 the reverse. 6,687 of the log's 31,328 gains share their millisecond with hits of
  hers whose `targetResources` the log leaves out, so the target's health there is not known (3nm4cBv9ACQw7THd fight 7 at
  46.985, Shroomsplosion). The tag is the state of the target's last server frame, where the engine reads the health before
  the one hit. Sources checked: ability 1325's
  graph, the crit event sender and CRCharacterBase::Tick (game-data-authority, game-data-binary).
- Health corrections (A30): 1,234 of 7,737 hits taken (15.9%). Of the corrections, 394 come at a hit, 225 at one of her own
  heals and 604 at other events. 342 hits in 25 slices have an `absorbed` field above the sum of their `absorbed` events by 50
  or more with no pool left after (kYCNMwGW6cRKngr2 fight 2 at 44.516: 19,380 against 15,164). Where some parts are logged,
  her next health reading follows the parts 40 times and the field 0 times; where none are, the field 178 times and the parts
  43 times. The replay's health loss of a hit (`HitTakenPair`) takes the field. Game data (game-data-authority, the damage
  driver 0x1450DCF40): the field is A + R, A the absorb effects' parts (each with a DAMAGE_ABSORBED line, 0x1450E4ECC) and R
  the reductions of the damage modification hooks after them (0x1450DD48D), which write no line and do not come off her
  health; health loses max(T - A, 0) - R. Her hooks of that kind are Against All Odds (protective enchant 52 The Beetle,
  ability 1951: a hit over 0.4 x MaxHealth loses 0.25 to 0.4 by rank, then its cooldown 2714 of 20 or 15 s) and Ancestral
  Intervention (The Mountain, ability 1950: a lethal hit's rest, with 2712 and 2713). Of the 339 hits with an extra of 50 or
  more and no pool left, 45 have no `absorbed` line and a field of 0.25 of amount + field (41 with 2714 within 5 ms), 4 a
  field of 0.30, rank 2's share (none with 2714), 61 have lines (55 with 2714), and 229 have no line and another share (223
  with no 2714). Of the four at 0.25 with no 2714 line, none has a stasis or immunity aura on her, and one comes under
  2714's cooldown (XQHxvNmwRp8TcMJG fight 3 at 397.476). The DAMAGE_ABSORBED writer (0x1452959F0) drops no line for an
  effect's reasons (no NoLogging test, every reader path true; game-data-binary), so an extra with no line is a hook's: a
  death prevention (0x14527E150), a damage modification task (0x145114290), or a Stagger component with no entry
  (0x1452C85F0). None of her own abilities, traits or talents has one beside the two enchants; a hook another character
  puts on her is outside this work.

## Rowdy Rootsap

Rowdy Rootsap (talent 196): Enfeebling Rootsap gives the target and every enemy within 700 radius of it 50% reduced
Attack Speed and 50% reduced Movement Speed while active (`AttackSpeedDivider` 2, `MovementSpeedDivider` 2,
`TalentRadius` 700). Effect 2309 is Infinite, with child 3129 (AttackSpeed Division 2) and child 3128 (MoveSpeed). A
Continuous 700-radius sphere on the Enfeebling Rootsap target applies it, and the sphere ends when the target loses the
Rootsap debuff (Blueprint and binary reads, build 27319798). Effect 3129 is no crowd control, so it slows a boss with
effect 142.

The engine puts `RowdyRootsap.Debuff` (Division 2, so AttackSpeed 0.5) on every active enemy at each Enfeebling
Rootsap, for the Rootsap debuff's 10 s, since the engine has no positions and a trash pack is stacked within 700.
It comes off every enemy when the Rootsap target dies with no other enemy under the Rootsap debuff. It lowers the
auto-attack lines of the damage pattern.

The logs have effect 2309 as log ID 1002309, applied by Sylvie to each enemy in the sphere and removed as it leaves:
6,563 applications and 6,545 removals over 57 files of `data/fights` (3M2vWr8taxVfTQFY fight 53 the first). The pattern
reader counts each auto-attack swing of an enemy under it twice in its line's rate.
