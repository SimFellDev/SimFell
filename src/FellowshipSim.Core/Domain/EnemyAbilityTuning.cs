namespace FellowshipSim.Core.Domain;

/// <summary>
/// The values of a creature ability that no game data has, by ability ID:
/// <list type="bullet">
/// <item><see cref="HitShare"/>: the chance of a cast of an area ability (<see cref="CreatureAbilitySlot.Area"/> or
/// <see cref="CreatureTargetAcquisition.SphereAoe"/>) hitting each living member other than its picked ones; 1 where no
/// value is set. An area ability with a target rule hits no other member where no value is set.</item>
/// <item><see cref="PickedHitShare"/>: the chance of such a cast hitting each member it picked: its target rule's members,
/// or the enemy's threat target for an ability with no rule. Null where no value is set: the rule's members are hit, and
/// with no rule the threat target is one of the other members.</item>
/// <item><see cref="StopShare"/>: the share of the ability's interruptible casts the party's DPS heroes stop; 0 where no
/// value is set. <see cref="StopSeconds"/> is the time into the cast of such a stop.</item>
/// <item><see cref="CrowdControlStopShare"/>: the share of the ability's casts the party's crowd control (a stun, a root, a
/// pull) stops, with no interrupt; 0 where no value is set. <see cref="CrowdControlStopSeconds"/> is the time into the cast of
/// such a stop.</item>
/// <item><see cref="EndDelaySeconds"/>: the seconds the ability stays active after its hits (after its cast, or its channel)
/// before its end: a <c>Delay</c> of its graph before <c>K2_EndAbility</c>, which the export does not have. The enemy casts
/// nothing in them, its auto attack included (binary: no slot is selected while another non-passive slot is active,
/// 0x14514D680). 0 where no value is set.</item>
/// </list>
/// <see cref="Logged"/> has the values from the logs, each with its fights named; a fight's
/// <see cref="SimulationContext.EnemyTuning"/> reads them.
/// </summary>
public sealed class EnemyAbilityTuning(IReadOnlyDictionary<int, double>? hitShares = null,
    IReadOnlyDictionary<int, (double Share, double Seconds)>? stops = null, IReadOnlyDictionary<int, double>? pickedHitShares = null,
    IReadOnlyDictionary<(int AbilityId, int EffectId), double>? effectShares = null,
    IReadOnlyDictionary<int, (double Share, double Seconds)>? crowdControlStops = null,
    IReadOnlyDictionary<int, double>? endDelays = null)
{
    // ------------------------------------------------------------------ Empyrean Sands
    // The 7 whole-fight files of Empyrean Sands at difficulties 33, 46 and 48 (7Zmfx9gq6HjvThzc fight 2, b649dhNptyW132Tm
    // fight 5, d1LvbCpBWXRM8Hcm fight 14, dBgbn8wD1RxL7Kma fight 9, GXFz3pZ94aQr2chV fight 3, WcTBrQNX46m9axqP fight 12,
    // xkGbdm8aNDwTcgjF fight 2). A share is the hits over the chances: casts, or a channel's ticks, times the members.

    /// <summary>
    /// Tombguard Reaver's Whirlwind (781), the tank on each of its 8 channel ticks. Logs: 214 of 280 ticks over the 7 files;
    /// b649dhNptyW132Tm fight 5 70 of 80, d1LvbCpBWXRM8Hcm fight 14 48 of 48.
    /// </summary>
    public const double WhirlwindPickedHitShare = 0.764;

    /// <summary>
    /// Whirlwind (781), each non-tank on each channel tick. Logs: 17 of 840 over the 7 files; b649dhNptyW132Tm fight 5 10 of
    /// 240, d1LvbCpBWXRM8Hcm fight 14 0 of 144.
    /// </summary>
    public const double WhirlwindHitShare = 0.020;

    /// <summary>
    /// Tombguard Reaver's Charge (780), its cast's target. Logs: 3 of 45 casts over the 7 files, no other member hit;
    /// b649dhNptyW132Tm fight 5 1 of 12, 7Zmfx9gq6HjvThzc fight 2 0 of 5.
    /// </summary>
    public const double ChargePickedHitShare = 0.067;

    /// <summary>
    /// Sin-Magir's Penumbra (460), the tank. Logs: 1 of 58 casts over the 7 files, no other member hit (0 of 174);
    /// d1LvbCpBWXRM8Hcm fight 14 1 of 12, GXFz3pZ94aQr2chV fight 3 0 of 12.
    /// </summary>
    public const double PenumbraPickedHitShare = 0.017;

    /// <summary>Penumbra (460), each non-tank. Logs: 0 of 174 over the 7 files; d1LvbCpBWXRM8Hcm fight 14 0 of 36, GXFz3pZ94aQr2chV fight 3 0 of 36.</summary>
    public const double PenumbraHitShare = 0;

    /// <summary>
    /// Gravebreaker Brute's Decimate (1641), the tank. Logs: 13 of 14 casts over the 7 files; xkGbdm8aNDwTcgjF fight 2 5 of
    /// 6, GXFz3pZ94aQr2chV fight 3 3 of 3.
    /// </summary>
    public const double DecimatePickedHitShare = 0.93;

    /// <summary>
    /// Decimate (1641), each non-tank. Logs: 18 of 42 over the 7 files; xkGbdm8aNDwTcgjF fight 2 8 of 18, GXFz3pZ94aQr2chV
    /// fight 3 4 of 9.
    /// </summary>
    public const double DecimateHitShare = 0.43;

    /// <summary>
    /// Gravebreaker Brute's Crescent Cleave (785), its target. Logs: 0 of 13 casts over the 7 files, no member hit;
    /// xkGbdm8aNDwTcgjF fight 2 0 of 6, GXFz3pZ94aQr2chV fight 3 0 of 3.
    /// </summary>
    public const double CrescentCleavePickedHitShare = 0;

    /// <summary>
    /// Crimson Zealot's Twisting Slice (2192), its cast's target. Logs: 41 of 235 casts over the 7 files;
    /// d1LvbCpBWXRM8Hcm fight 14 16 of 54, GXFz3pZ94aQr2chV fight 3 10 of 45.
    /// </summary>
    public const double TwistingSlicePickedHitShare = 0.174;

    /// <summary>
    /// Twisting Slice (2192), each other member. Logs: 21 of 705 over the 7 files; d1LvbCpBWXRM8Hcm fight 14 5 of 162,
    /// GXFz3pZ94aQr2chV fight 3 4 of 135.
    /// </summary>
    public const double TwistingSliceHitShare = 0.030;

    /// <summary>
    /// Ghorn the Avalanche's Winter Cataclysm (1834), the tank on each of its 8 channel ticks. Logs: 12 of 48 ticks over the
    /// 6 files with Ghorn; b649dhNptyW132Tm fight 5 8 of 8, WcTBrQNX46m9axqP fight 12 2 of 16.
    /// </summary>
    public const double WinterCataclysmPickedHitShare = 0.25;

    /// <summary>
    /// Winter Cataclysm (1834), each non-tank on each channel tick. Logs: 6 of 144 over the files with Ghorn;
    /// b649dhNptyW132Tm fight 5 1 of 24, WcTBrQNX46m9axqP fight 12 3 of 48.
    /// </summary>
    public const double WinterCataclysmHitShare = 0.042;

    /// <summary>
    /// Ghorn the Avalanche's Freezing Sleet (1833), each member besides its target. Logs: 40 hits of the non-tanks in 13 casts
    /// (39 chances) over the files with Ghorn; 7Zmfx9gq6HjvThzc fight 2 12 of 12, WcTBrQNX46m9axqP fight 12 12 of 12.
    /// </summary>
    public const double FreezingSleetHitShare = 1;

    /// <summary>
    /// The DPS heroes' interrupts of Acolyte of Sinnari's Sinnari's Wrath (1618) over its begun casts, and their median
    /// seconds into the cast. Logs: 24 of 74, median 1.23 s over the 7 files; 7Zmfx9gq6HjvThzc fight 2 9 of 18 at 1.10 s,
    /// b649dhNptyW132Tm fight 5 4 of 12 at 1.23 s.
    /// </summary>
    public const double SinnarisWrathStopShare = 0.324, SinnarisWrathStopSeconds = 1.23;

    /// <summary>
    /// The DPS heroes' interrupts of Stalking Grim's Piercing Howl (2039). Logs: 30 of 81, median 1.60 s over the 7 files;
    /// b649dhNptyW132Tm fight 5 9 of 16 at 1.50 s, d1LvbCpBWXRM8Hcm fight 14 6 of 12 at 1.63 s.
    /// </summary>
    public const double PiercingHowlStopShare = 0.370, PiercingHowlStopSeconds = 1.60;

    /// <summary>
    /// The DPS heroes' interrupts of Crimson Zealot's Frenzy (2042). Logs: 58 of 242, median 1.80 s over the 7 files;
    /// d1LvbCpBWXRM8Hcm fight 14 12 of 58 at 2.07 s, xkGbdm8aNDwTcgjF fight 2 13 of 38 at 1.67 s.
    /// </summary>
    public const double FrenzyStopShare = 0.240, FrenzyStopSeconds = 1.80;

    /// <summary>
    /// The DPS heroes' interrupts of Ascended Bloodweaver's Malice Bolt (2206). Logs: 9 of 34, median 1.40 s over the 7 files;
    /// GXFz3pZ94aQr2chV fight 3 3 of 3 at 1.87 s, WcTBrQNX46m9axqP fight 12 2 of 7 at 1.73 s.
    /// </summary>
    public const double MaliceBoltStopShare = 0.265, MaliceBoltStopSeconds = 1.40;

    /// <summary>
    /// The DPS heroes' interrupts of Sanguine Echo's Blood Bolt (2106). Logs: 7 of 35, median 1.49 s over the 7 files;
    /// d1LvbCpBWXRM8Hcm fight 14 3 of 11 at 1.70 s, 7Zmfx9gq6HjvThzc fight 2 2 of 5 at 1.27 s.
    /// </summary>
    public const double BloodBoltStopShare = 0.200, BloodBoltStopSeconds = 1.49;

    /// <summary>
    /// Ravenous Brood's Rabid Leap: effects 3064 (Gushing Wounds, the moving bleed) and 3063 (its damage) are never applied.
    /// Game data: no node of <c>GA_MC_BloodGrunt_Jump</c> reads its <c>DoT If Moving Debuff</c> (3064), 3063 is reached only
    /// through 3064's linked effect, and row <c>MC_BloodGrunt.Jump.Debuff.Duration</c> reads "OLD NO LONGER USED". Logs: no log
    /// ID 1003063 or 1003064 in the 7 files (b649dhNptyW132Tm fight 5, d1LvbCpBWXRM8Hcm fight 14 among them).
    /// </summary>
    public const double RabidLeapMovingBleedEffectShare = 0;

    /// <summary>
    /// Rabid Leap's dot, effect 3355 (6 ticks of 0.75 s), removed when its member is at full health
    /// (<c>GE_MC_BloodGrunt_Jump_Dot</c> <c>RemovalTagRequirements</c> <c>CharacterContext.FullHealth</c>): its ticks a landing
    /// over the 6 of a whole dot. Logs: 235 ticks of 1003355 over 607 landing hits (2197) in the 7 files, 0.387 a landing;
    /// d1LvbCpBWXRM8Hcm fight 14 102 over 158, GXFz3pZ94aQr2chV fight 3 15 over 144.
    /// </summary>
    public const double RabidLeapDotEffectShare = 0.065;

    /// <summary>
    /// Tombguard Reaver's Charge: Bleeding (958) and Stun (956) are never applied. Game data: no function of
    /// <c>GA_DD_DesertWarrior_Charge</c> reads its <c>BleedEffect</c> or <c>StunEffect</c>, and the hit 957 has no conditional
    /// effect. Logs: no 1000958 or 1000956 in the 7 files (b649dhNptyW132Tm fight 5, WcTBrQNX46m9axqP fight 12 have a Charge hit).
    /// </summary>
    public const double ChargeStunEffectShare = 0;

    /// <summary>
    /// Acolyte of Sinnari's Collapsing Star: Wither (1015) is never applied. Game data: no asset of the acolyte names 1015
    /// (<c>GA_DD_WitheringMagi_CastedRangedProjectileDOT</c>, its projectile, <c>AIBC_DD_WitheringMagi</c>); its rows are
    /// <c>DR_CultistCaster.*</c>. Logs: no 1001015 in the 7 files (7Zmfx9gq6HjvThzc fight 2, d1LvbCpBWXRM8Hcm fight 14 among them).
    /// </summary>
    public const double WitherEffectShare = 0;

    /// <summary>
    /// Collapsing Star's dot, effect 946 (6 ticks of 3 s, the first 3 s after it lands), which the party dispels before its first
    /// tick: its ticks an application over 6. Logs: 7 ticks of 1000946 over 54 applications in the 7 files (removed about 0.8 s
    /// after each); 7Zmfx9gq6HjvThzc fight 2 2 over 13, GXFz3pZ94aQr2chV fight 3 1 over 12.
    /// </summary>
    public const double CollapsingStarEffectShare = 0.022;

    /// <summary>
    /// Sin-Magir's Lunar Soulsear: effect 2442 hits Ruinous Stars alone, never a member. Game data:
    /// <c>GA_UB_BossArchbishop_FollowingCylinderAOE</c> applies <c>DamageToOrbEffect</c> (2442) to the targets of
    /// <c>CreateOrbTargetingFilters</c> (class <c>BP_NPC_UB_BossArchbishop_SpawnOrbs_Orb</c>), ubergraph 5005 and 5087. Logs: no
    /// 1002442 in the 7 files (dBgbn8wD1RxL7Kma fight 9, xkGbdm8aNDwTcgjF fight 2 among them).
    /// </summary>
    public const double LunarSoulsearOrbEffectShare = 0;

    /// <summary>
    /// Ruinous Star's Darkstar Ruin: Orb Corruption (526) is never applied. Game data: no statement of
    /// <c>GA_UB_BossArchbishop_SpawnOrbs_Orb_Erupt</c> or the star's Blueprint reads its <c>Boss Debuff Effect</c>. Logs: no
    /// 1000526 in the 7 files (dBgbn8wD1RxL7Kma fight 9, GXFz3pZ94aQr2chV fight 3 among them).
    /// </summary>
    public const double OrbCorruptionEffectShare = 0;

    // ------------------------------------------------------------------ Cithrel's Fall
    // The 10 whole-fight files of Cithrel's Fall at difficulties 29 to 47 (1p7AXmHfwV9CYMxR fight 30, D1fBhVPkwYKXWbpr
    // fight 1, Fc8v6yWxD14GQMnV fight 19, Hzc78X3TFPvMVnhb fight 3, p8VJDcBdxa7ghqG3 fight 124, PFtrX9RZJxmv1QfT fight 2,
    // Prvc4XmbdHBaVRKy fight 12, qrdKLXWa4yR81gHk fight 2, xkGbdm8aNDwTcgjF fight 17, YC861NTRgLbmw4Qa fight 31).

    /// <summary>
    /// Blade of Cithrel's Ice Breaker names Enraged (effect 894, Haste +0.35), Enrage's buff on the Blade itself
    /// (<see cref="Dungeons.CithrelsFall.BladeOfCithrelScript"/>): never on a member. Logs: every 1000894 application in the
    /// 10 files is on a Blade of Cithrel (1p7AXmHfwV9CYMxR fight 30 16, Prvc4XmbdHBaVRKy fight 12 17), none on a player.
    /// </summary>
    public const double IceBreakerEnragedEffectShare = 0;

    /// <summary>
    /// Al'zerac Corruptor's Freezing Blood names its Burst (effect 900, 3.4 × Intellect): no member takes it. Logs: no 1000900
    /// damage event in the 10 files against 18 casts and 35 ticks of 1000899 (Hzc78X3TFPvMVnhb fight 3 5 casts, 7 ticks;
    /// D1fBhVPkwYKXWbpr fight 1 4 casts, 5 ticks).
    /// </summary>
    public const double FreezingBloodBurstEffectShare = 0;

    /// <summary>
    /// Dire Wolf's Hunt Prey (2088) hit (effect 2879): 2 of its 14 completed casts hit a member over the 10 files
    /// (stops.txt; Hzc78X3TFPvMVnhb fight 3 1 of 2, qrdKLXWa4yR81gHk fight 2 1 of 3).
    /// </summary>
    public const double HuntPreyHitEffectShare = 0.143;

    /// <summary>
    /// Eldrin Chronomancer's Temporal Manipulation names its buff, effect 833 (Haste +0.2), on the enemies around it: never on
    /// a member. Logs: the 1000833 applications of the 10 files are on NPCs alone (YC861NTRgLbmw4Qa fight 31 15, each on an enemy;
    /// none in the other 9, Prvc4XmbdHBaVRKy fight 12 among them).
    /// </summary>
    public const double TemporalManipulationEffectShare = 0;

    // A cast's picked member is its cast event's target (the tank for an ability with no rule), and a share is the member's
    // hits over the casts, or over the casts x ticks of a channel (data/research/tank-healer/wp16-cithrels-fall/hitshare.cs,
    // tickshare.cs, hitshare_cf.txt).

    /// <summary>
    /// Ancient Koros's Calamitous Fracture (754), the tank, its hits up to 6 s after the cast. Logs: 50 of 84 casts over the 10
    /// files; Fc8v6yWxD14GQMnV fight 19 12 of 13, Prvc4XmbdHBaVRKy fight 12 5 of 10.
    /// </summary>
    public const double CalamitousFracturePickedHitShare = 0.595;

    /// <summary>
    /// Calamitous Fracture (754), each other member. Logs: 16 of 252 over the 10 files; Prvc4XmbdHBaVRKy fight 12 4 of 30,
    /// Hzc78X3TFPvMVnhb fight 3 3 of 24.
    /// </summary>
    public const double CalamitousFractureHitShare = 0.063;

    /// <summary>
    /// Raging Ice Elemental's Ice Spike (720), each member its rule picks, its hits up to 6 s after the cast. Logs: the cast's
    /// target 14 of 216 casts over the 10 files; Prvc4XmbdHBaVRKy fight 12 2 of 26, Hzc78X3TFPvMVnhb fight 3 2 of 13.
    /// </summary>
    public const double IceSpikePickedHitShare = 0.065;

    /// <summary>
    /// Ice Spike (720), each other member. Logs: 11 of 648 over the 10 files; Prvc4XmbdHBaVRKy fight 12 3 of 78,
    /// Hzc78X3TFPvMVnhb fight 3 2 of 39.
    /// </summary>
    public const double IceSpikeHitShare = 0.017;

    /// <summary>
    /// Blade of Cithrel's Ice Breaker (738), its cast's target. Logs: 145 of 472 casts over the 10 files; D1fBhVPkwYKXWbpr
    /// fight 1 16 of 40, Prvc4XmbdHBaVRKy fight 12 13 of 38.
    /// </summary>
    public const double IceBreakerPickedHitShare = 0.307;

    /// <summary>
    /// Ice Breaker (738), each other member. Logs: 23 of 1,416 over the 10 files; D1fBhVPkwYKXWbpr fight 1 2 of 120,
    /// Prvc4XmbdHBaVRKy fight 12 5 of 114.
    /// </summary>
    public const double IceBreakerHitShare = 0.016;

    /// <summary>
    /// Noor, The Betrayer's Cold-blooded Twist (747), the tank. Logs: 31 of 239 casts over the 10 files; D1fBhVPkwYKXWbpr fight
    /// 1 4 of 24, qrdKLXWa4yR81gHk fight 2 7 of 33.
    /// </summary>
    public const double ColdBloodedTwistPickedHitShare = 0.130;

    /// <summary>
    /// Cold-blooded Twist (747), each other member. Logs: 12 of 717 over the 10 files; D1fBhVPkwYKXWbpr fight 1 4 of 72,
    /// Fc8v6yWxD14GQMnV fight 19 2 of 108.
    /// </summary>
    public const double ColdBloodedTwistHitShare = 0.017;

    /// <summary>
    /// Ancient Koros's Volatile Orb (757), its cast's target, its hits up to 3 s after the cast. Logs: 3 of 108 casts over the
    /// 10 files; D1fBhVPkwYKXWbpr fight 1 0 of 9, Prvc4XmbdHBaVRKy fight 12 0 of 13.
    /// </summary>
    public const double VolatileOrbPickedHitShare = 0.028;

    /// <summary>
    /// Volatile Orb (757), each other member. Logs: 2 of 324 over the 10 files; Fc8v6yWxD14GQMnV fight 19 1 of 51,
    /// Prvc4XmbdHBaVRKy fight 12 0 of 39.
    /// </summary>
    public const double VolatileOrbHitShare = 0.006;

    /// <summary>
    /// Tundra Stalker's Rapid Fire (724), the tank on each of its 10 channel ticks. Logs: 350 of 1,380 ticks over the 10 files;
    /// Fc8v6yWxD14GQMnV fight 19 67 of 220, Prvc4XmbdHBaVRKy fight 12 68 of 180.
    /// </summary>
    public const double RapidFirePickedHitShare = 0.254;

    /// <summary>
    /// Rapid Fire (724), each other member on each tick. Logs: 77 of 4,140 over the 10 files; Fc8v6yWxD14GQMnV fight 19 22 of
    /// 660, Prvc4XmbdHBaVRKy fight 12 11 of 540.
    /// </summary>
    public const double RapidFireHitShare = 0.019;

    /// <summary>
    /// Deceitful Scholar's Rune of Detonation (730), each member on each of its 6 channel ticks. Logs: 28 of 576 over the 10
    /// files; Fc8v6yWxD14GQMnV fight 19 4 of 72, Hzc78X3TFPvMVnhb fight 3 4 of 72.
    /// </summary>
    public const double RuneOfDetonationHitShare = 0.049;

    // The values below are over the same 10 Cithrel's Fall files (data/research/tank-healer/healer-sim-deaths/stops.txt,
    // HealerDeathMeasureTests.Stops_And_Members_Hit_Of_Creature_Abilities): a completed cast's members hit within its cast
    // end, its channel and 1 s; the picked member is the cast's target, else the tank.

    /// <summary>
    /// Elder Glacial Bear's Glacial Slam (2086), its threat target (the tank). Logs: 5 of 9 completed casts over the 10 files;
    /// 1p7AXmHfwV9CYMxR fight 30 2 of 2, D1fBhVPkwYKXWbpr fight 1 0 of 4.
    /// </summary>
    public const double GlacialSlamPickedHitShare = 0.556;

    /// <summary>
    /// Glacial Slam (2086), each other member. Logs: 6 of 27 over the 10 files; 1p7AXmHfwV9CYMxR fight 30 3 of 6,
    /// D1fBhVPkwYKXWbpr fight 1 1 of 12.
    /// </summary>
    public const double GlacialSlamHitShare = 0.222;

    /// <summary>
    /// The DPS heroes' interrupts of Glacial Slam (2086) over its begun casts, and their median seconds into the cast. Logs: 18 of
    /// 36, median 1.00 s with the other players' 7, over the 10 files; PFtrX9RZJxmv1QfT fight 2 7 of 9, Hzc78X3TFPvMVnhb
    /// fight 3 3 of 7.
    /// </summary>
    public const double GlacialSlamStopShare = 0.500, GlacialSlamStopSeconds = 1.00;

    /// <summary>
    /// Elder Glacial Bear's Arctic Wail (2085), its threat target. Logs: 2 of 26 completed casts over the 10 files;
    /// Fc8v6yWxD14GQMnV fight 19 1 of 2, Hzc78X3TFPvMVnhb fight 3 0 of 5.
    /// </summary>
    public const double ArcticWailPickedHitShare = 0.077;

    /// <summary>
    /// Arctic Wail (2085), each other member. Logs: 4 of 78 over the 10 files; Fc8v6yWxD14GQMnV fight 19 1 of 6,
    /// Hzc78X3TFPvMVnhb fight 3 1 of 15.
    /// </summary>
    public const double ArcticWailHitShare = 0.051;

    /// <summary>
    /// The DPS heroes' interrupts of Coldbrine Fiend's Icy Annihilation (218). Logs: 13 of 48 begun, median 1.53 s with the
    /// other players' 8, over the 10 files; Hzc78X3TFPvMVnhb fight 3 5 of 13, D1fBhVPkwYKXWbpr fight 1 3 of 8.
    /// </summary>
    public const double IcyAnnihilationStopShare = 0.271, IcyAnnihilationStopSeconds = 1.53;

    /// <summary>
    /// Cithrel's Path to Oblivion (764), its picked member: the soak circle sits on it. Logs: 68 of 68 completed casts over
    /// the 10 files; Hzc78X3TFPvMVnhb fight 3 6 of 6, Fc8v6yWxD14GQMnV fight 19 9 of 9.
    /// </summary>
    public const double PathToOblivionPickedHitShare = 1.0;

    /// <summary>
    /// Path to Oblivion (764), each other member in the soak circle. Logs: 201 of 204 over the 10 files; Hzc78X3TFPvMVnhb
    /// fight 3 18 of 18, Fc8v6yWxD14GQMnV fight 19 27 of 27.
    /// </summary>
    public const double PathToOblivionHitShare = 0.985;

    /// <summary>
    /// Path to Oblivion's pool (effect 938, 6.02 × Intellect, 3.35 s after the cast at the circle's spot): the members leave it.
    /// Logs: 1 hit of 1000938 against 68 casts over the 10 files (p8VJDcBdxa7ghqG3 fight 124 1 of 8, Hzc78X3TFPvMVnhb fight 3 0 of 6).
    /// </summary>
    public const double PathToOblivionPoolEffectShare = 0.015;

    // The values from the logs, by ability ID. Each dungeon's rows are a block under a comment naming it.
    private static readonly Dictionary<int, double> LoggedHitShares = new()
    {
        // Empyrean Sands
        [781] = WhirlwindHitShare,
        [460] = PenumbraHitShare,
        [1641] = DecimateHitShare,
        [2192] = TwistingSliceHitShare,
        [1834] = WinterCataclysmHitShare,
        [1833] = FreezingSleetHitShare,
        // Cithrel's Fall
        [754] = CalamitousFractureHitShare,
        [720] = IceSpikeHitShare,
        [738] = IceBreakerHitShare,
        [747] = ColdBloodedTwistHitShare,
        [757] = VolatileOrbHitShare,
        [724] = RapidFireHitShare,
        [730] = RuneOfDetonationHitShare,
        [2086] = GlacialSlamHitShare,
        [764] = PathToOblivionHitShare,
        [2085] = ArcticWailHitShare,
    };

    private static readonly Dictionary<int, double> LoggedPickedHitShares = new()
    {
        // Empyrean Sands
        [781] = WhirlwindPickedHitShare,
        [780] = ChargePickedHitShare,
        [460] = PenumbraPickedHitShare,
        [1641] = DecimatePickedHitShare,
        [785] = CrescentCleavePickedHitShare,
        [2192] = TwistingSlicePickedHitShare,
        [1834] = WinterCataclysmPickedHitShare,
        // Cithrel's Fall
        [754] = CalamitousFracturePickedHitShare,
        [720] = IceSpikePickedHitShare,
        [738] = IceBreakerPickedHitShare,
        [747] = ColdBloodedTwistPickedHitShare,
        [757] = VolatileOrbPickedHitShare,
        [724] = RapidFirePickedHitShare,
        [730] = RuneOfDetonationHitShare,
        [2086] = GlacialSlamPickedHitShare,
        [764] = PathToOblivionPickedHitShare,
        [2085] = ArcticWailPickedHitShare,
    };

    private static readonly Dictionary<int, (double Share, double Seconds)> LoggedStops = new()
    {
        // Empyrean Sands
        [1618] = (SinnarisWrathStopShare, SinnarisWrathStopSeconds),
        [2039] = (PiercingHowlStopShare, PiercingHowlStopSeconds),
        [2042] = (FrenzyStopShare, FrenzyStopSeconds),
        [2206] = (MaliceBoltStopShare, MaliceBoltStopSeconds),
        [2106] = (BloodBoltStopShare, BloodBoltStopSeconds),
        // Cithrel's Fall
        [2086] = (GlacialSlamStopShare, GlacialSlamStopSeconds),
        [218] = (IcyAnnihilationStopShare, IcyAnnihilationStopSeconds),
    };

    // The effect shares of the effects a slot names that the game applies under a condition or never, by ability and effect ID, each
    // until the export leaves them out.
    private static readonly Dictionary<(int, int), double> LoggedEffectShares = new()
    {
        // Empyrean Sands
        [(2197, 3063)] = RabidLeapMovingBleedEffectShare,
        [(2197, 3064)] = RabidLeapMovingBleedEffectShare,
        [(2197, 3355)] = RabidLeapDotEffectShare,
        [(780, 956)] = ChargeStunEffectShare,
        [(780, 958)] = ChargeStunEffectShare,
        [(772, 1015)] = WitherEffectShare,
        [(772, 946)] = CollapsingStarEffectShare,
        [(458, 2442)] = LunarSoulsearOrbEffectShare,
        [(455, 526)] = OrbCorruptionEffectShare,
        [(456, 526)] = OrbCorruptionEffectShare,
        // Cithrel's Fall
        [(738, 894)] = IceBreakerEnragedEffectShare,
        [(64, 833)] = TemporalManipulationEffectShare,
        [(743, 900)] = FreezingBloodBurstEffectShare,
        [(2088, 2879)] = HuntPreyHitEffectShare,
        [(764, 938)] = PathToOblivionPoolEffectShare,
    };

    /// <summary>
    /// The party's crowd control stops of Stalking Grim's Piercing Howl (2039): its casts ended with no cast and no interrupt
    /// before the instance's next begincast, over its begun casts the DPS heroes' interrupt (<see cref="PiercingHowlStopShare"/>,
    /// at 1.60 s, before these) left, and the median seconds into the cast of the first stun, root (Web Crack), pull (Grappling
    /// Arrow) or freeze of a player's on the instance. Logs: 19 of 81 begun, 1.80 s, over the 7 Empyrean Sands files, so
    /// 0.235 / (1 − 0.370) of the casts left (the next begincast 25.8 s or more later, its CcCooldown 25); 7Zmfx9gq6HjvThzc
    /// fight 2 3 of 8, b649dhNptyW132Tm fight 5 3 of 16.
    /// </summary>
    public const double PiercingHowlCrowdControlStopShare = 0.373, PiercingHowlCrowdControlStopSeconds = 1.80;

    /// <summary>
    /// The party's crowd control stops of Crimson Zealot's Frenzy (2042), as for Piercing Howl. Logs: 58 of 242 begun, 1.94 s,
    /// over the 7 files, so 0.240 / (1 − <see cref="FrenzyStopShare"/> 0.240) of the casts left (the next begincast 9.1 s or more
    /// later, its CcCooldown 9); d1LvbCpBWXRM8Hcm fight 14 12 of 58, GXFz3pZ94aQr2chV fight 3 19 of 51.
    /// </summary>
    public const double FrenzyCrowdControlStopShare = 0.316, FrenzyCrowdControlStopSeconds = 1.94;

    private static readonly Dictionary<int, (double Share, double Seconds)> LoggedCrowdControlStops = new()
    {
        // Empyrean Sands
        [2039] = (PiercingHowlCrowdControlStopShare, PiercingHowlCrowdControlStopSeconds),
        [2042] = (FrenzyCrowdControlStopShare, FrenzyCrowdControlStopSeconds),
        // Cithrel's Fall
        [218] = (IcyAnnihilationCrowdControlStopShare, IcyAnnihilationCrowdControlStopSeconds),
        [2088] = (HuntPreyCrowdControlStopShare, HuntPreyCrowdControlStopSeconds),
        [737] = (SlicingBladesCrowdControlStopShare, SlicingBladesCrowdControlStopSeconds),
    };

    /// <summary>
    /// The party's crowd control stops of Coldbrine Fiend's Icy Annihilation (218), as for Piercing Howl: the median seconds
    /// into the cast of the first debuff of a player's on the instance. Logs: 19 of 48 begun, 1.33 s, over the 10 Cithrel's
    /// Fall files, so 0.396 / (1 − <see cref="IcyAnnihilationStopShare"/> 0.271) of the casts left; Hzc78X3TFPvMVnhb fight 3 4 of
    /// 13, PFtrX9RZJxmv1QfT fight 2 4 of 9.
    /// </summary>
    public const double IcyAnnihilationCrowdControlStopShare = 0.543, IcyAnnihilationCrowdControlStopSeconds = 1.33;

    /// <summary>
    /// The party's crowd control stops of Dire Wolf's Hunt Prey (2088), which no player interrupts. Logs: 27 of 61 begun,
    /// 1.78 s, over the 10 Cithrel's Fall files; Hzc78X3TFPvMVnhb fight 3 8 of 15, Prvc4XmbdHBaVRKy fight 12 5 of 8.
    /// </summary>
    public const double HuntPreyCrowdControlStopShare = 0.443, HuntPreyCrowdControlStopSeconds = 1.78;

    /// <summary>
    /// The party's crowd control stops of Blade of Cithrel's Slicing Blades (737) in its channel: the casts with a player's stun,
    /// Web Crack, Intimidate, Grappling Arrow or Al'zerac's Shackle: Freeze on the Blade in the channel's 3.5 s and no death, and
    /// the median seconds from the cast's start (1.5 s, then the stun 1.40 s into the channel). Each such channel ticks no more
    /// after the stun (0 hits after it in 93 of 93). Logs: 93 of 524 casts over the 10 Cithrel's Fall files; qrdKLXWa4yR81gHk
    /// fight 2 23 of 68, Prvc4XmbdHBaVRKy fight 12 14 of 43.
    /// </summary>
    public const double SlicingBladesCrowdControlStopShare = 0.177, SlicingBladesCrowdControlStopSeconds = 1.5 + 1.40;

    // ------------------------------------------------------------------ End delays
    // Each from the ability's graph (build 26320967): a WaitDelayCR of a class default before K2_EndAbility. The export has
    // none. The logs' next auto attack after the ability, where the auto attack was ready, is the check: the delay sits at its
    // 10th percentile, and the later ones are the enemy's turn and move back to its target, which the sim does not model.

    /// <summary>
    /// Raging Ice Elemental's Ice Spike (720): <c>GA_FK_IceGolem_SpikeAOE</c> <c>AbilityEndDelay</c> 1.3 s, <c>WaitDelayCR</c> at
    /// ubergraph 765 after the cast's <c>OnFinished</c> (932), <c>K2_EndAbility</c> at 15. Logs: the next auto attack 3.31 s
    /// (10th percentile) and 3.67 s (median) after the cast's start, 209 casts over the 10 Cithrel's Fall files.
    /// </summary>
    public const double IceSpikeEndDelaySeconds = 1.3;

    /// <summary>
    /// Icewyrm Sentinel's Shattering Barrier (734): <c>GA_FK_Elf_Guard_ShatteringBarrier</c> <c>EndAbilityDelay</c> 0.6 s,
    /// <c>WaitDelayCR</c> at ubergraph 347 after the cast's <c>OnFinished</c> (29), <c>K2_EndAbility</c> at 10. Logs: the next
    /// auto attack 0.60 s (10th percentile) and 1.11 s (median) after the cast's end, 16 casts over the 10 Cithrel's Fall files.
    /// </summary>
    public const double ShatteringBarrierEndDelaySeconds = 0.6;

    /// <summary>
    /// Blade of Cithrel's Ice Breaker (738): <c>GA_FK_Elf_Duelist_IceBreaker</c> leaps at the cast's end with <c>Leap Time</c>
    /// 0.25 s (<c>AILeapToLocation</c> at ubergraph 913), then on arrival waits <c>WaitInAbilityDelay</c> 1 s (<c>WaitDelayCR</c>
    /// at 646) before <c>K2_EndAbility</c> (3204). UNVERIFIED: the leap's arrival at <c>Leap Time</c> is native. Logs: the next
    /// auto attack 1.27 s (10th percentile) and 2.70 s (median) after the cast's end, 161 casts over the 10 Cithrel's Fall
    /// files.
    /// </summary>
    public const double IceBreakerEndDelaySeconds = 0.25 + 1.0;

    /// <summary>
    /// Noor's Razor Trap (748), instant: <c>GA_FK_BossRangerCaptain_IceTrap</c> waits <c>Spawn Delay</c> 0.4 − 0.05 s
    /// (<c>WaitDelayCR</c> at ubergraph 1471), spawns the trap, then waits <c>PostCastDelay</c> 0.95 s (809) before
    /// <c>K2_EndAbility</c> (746). Logs: the next auto attack 1.34 s (10th percentile) and 1.37 s (median) after the cast, 40
    /// casts over the 10 Cithrel's Fall files.
    /// </summary>
    public const double RazorTrapEndDelaySeconds = 0.35 + 0.95;

    /// <summary>
    /// Noor's Betrayer's Arrow (750), instant: <c>GA_FK_BossRangerCaptain_ExplosiveShot</c> waits <c>ProjectileSpawnDelay</c>
    /// 0.5 s (<c>WaitDelayCR</c> at ubergraph 638), spawns the arrow, then waits <c>EndAbilityDelay</c> 0.7 s (209) before
    /// <c>K2_EndAbility</c> (142). Logs: the next auto attack 1.24 s (10th percentile) and 2.58 s (median) after the cast, 22
    /// casts over the 10 Cithrel's Fall files.
    /// </summary>
    public const double BetrayersArrowEndDelaySeconds = 0.5 + 0.7;

    /// <summary>
    /// Coldheart Assassin's Coldheart Poison (66): <c>GA_IC_Assassin_PoisonDagger</c> waits <c>ProjectiletDelay</c> 0.17 s
    /// (<c>WaitDelayCR</c> at ubergraph 352) after the cast's end, spawns the dagger, then waits <c>WaitInAbilityDelay</c> 0.7 s
    /// (53) before <c>K2_EndAbility</c> (10). Logs: the next auto attack 0.91 s (10th percentile) and 1.44 s (median) after the
    /// cast's end, 62 casts over the 10 Cithrel's Fall files.
    /// </summary>
    public const double ColdheartPoisonEndDelaySeconds = 0.17 + 0.7;

    /// <summary>
    /// Ancient Koros's Calamitous Fracture (754), instant: <c>GA_FK_BossFreezingWaterLord_IceSoak</c> waits
    /// <c>CastFrameDelay</c> 0.5 s (<c>WaitDelayCR</c> at ubergraph 1719), spawns the fall, then waits <c>PostCastDelay</c> 0.7 s
    /// (960) before <c>K2_EndAbility</c> (10). Logs: the next auto attack 1.20 s (10th percentile) and 1.60 s (median) after the
    /// cast, 20 casts over the 10 Cithrel's Fall files.
    /// </summary>
    public const double CalamitousFractureEndDelaySeconds = 0.5 + 0.7;

    /// <summary>
    /// Ancient Koros's Shatterstrike (756): <c>GA_FK_BossFreezingWaterLord_FreezingCone</c> waits
    /// <c>PostConeBeforeEndAbilityDelay</c> 1.5 s (<c>WaitDelayCR</c> at ubergraph 370) after the cast's <c>OnFinished</c> (4002),
    /// then <c>K2_EndAbility</c> (659). Logs: the next auto attack 1.50 s (10th percentile) and 1.90 s (median) after the cast's
    /// end, 46 casts over the 10 Cithrel's Fall files.
    /// </summary>
    public const double ShatterstrikeEndDelaySeconds = 1.5;

    /// <summary>
    /// Ancient Koros's Volatile Orb (757), instant: <c>GA_FK_BossFreezingWaterLord_ExplosiveOrb</c> spawns the orb's indicator,
    /// then waits <c>WaitInAbilityDelay</c> 0.7 s (<c>WaitDelayCR</c> at ubergraph 44) before <c>K2_EndAbility</c> (211). Logs:
    /// the next auto attack 1.03 s (10th percentile) and 1.30 s (median) after the cast, 5 casts over the 10 Cithrel's Fall files.
    /// </summary>
    public const double VolatileOrbEndDelaySeconds = 0.7;

    /// <summary>
    /// Ravenous Brood's Rabid Leap (2197), instant: the landing hit 0.80 s after the cast (logs: the first hit's median 0.80 s
    /// after the cast in d1LvbCpBWXRM8Hcm fight 14, 158 casts, and GXFz3pZ94aQr2chV fight 3, 144 casts; 0.80 s in 6 of the 7
    /// Empyrean Sands files; the leap's flight is native, and the sim hits at the cast), then
    /// <c>GA_MC_BloodGrunt_Jump</c> <c>StayInAbilityDelay</c> 1.0 s (a <c>Delay</c> node at ubergraph 105 after the landing hit
    /// at 412) before <c>K2_EndAbility</c> (15). Logs: the next auto attack 2.03 s (10th percentile) and 3.14 s (median) after
    /// the cast, 65 casts.
    /// </summary>
    public const double RabidLeapEndDelaySeconds = 0.8 + 1.0;

    /// <summary>
    /// Crimson Zealot's Twisting Slice (2192): <c>GA_MC_BloodGuard_BladeProjectile</c> <c>WaitInAbilityDelay</c> 0.3 s,
    /// <c>WaitDelayCR</c> at ubergraph 29 after the blade actor's spawn at the cast's end (228), <c>K2_EndAbility</c> at 1500.
    /// Logs: the next auto attack 0.33 s (10th percentile) and 0.90 s (median) after the cast's end, 110 casts over the 7
    /// Empyrean Sands files.
    /// </summary>
    public const double TwistingSliceEndDelaySeconds = 0.3;

    private static readonly Dictionary<int, double> GameDataEndDelays = new()
    {
        // Cithrel's Fall
        [66] = ColdheartPoisonEndDelaySeconds,
        [720] = IceSpikeEndDelaySeconds,
        [734] = ShatteringBarrierEndDelaySeconds,
        [738] = IceBreakerEndDelaySeconds,
        [748] = RazorTrapEndDelaySeconds,
        [750] = BetrayersArrowEndDelaySeconds,
        [754] = CalamitousFractureEndDelaySeconds,
        [756] = ShatterstrikeEndDelaySeconds,
        [757] = VolatileOrbEndDelaySeconds,
        // Empyrean Sands
        [2192] = TwistingSliceEndDelaySeconds,
        [2197] = RabidLeapEndDelaySeconds,
    };

    /// <summary>The values from the logs, and the end delays from the abilities' graphs.</summary>
    public static EnemyAbilityTuning Logged { get; } =
        new(LoggedHitShares, LoggedStops, LoggedPickedHitShares, LoggedEffectShares, LoggedCrowdControlStops, GameDataEndDelays);

    private readonly IReadOnlyDictionary<int, double> _hitShares = hitShares ?? new Dictionary<int, double>();
    private readonly IReadOnlyDictionary<int, (double Share, double Seconds)> _stops = stops ?? new Dictionary<int, (double, double)>();
    private readonly IReadOnlyDictionary<int, double> _pickedHitShares = pickedHitShares ?? new Dictionary<int, double>();
    private readonly IReadOnlyDictionary<(int AbilityId, int EffectId), double> _effectShares = effectShares ?? new Dictionary<(int, int), double>();

    /// <summary>The chance of a cast of ability <paramref name="abilityId"/> hitting each other member in its area; 1 where no value is set.</summary>
    public double HitShare(int abilityId) => _hitShares.GetValueOrDefault(abilityId, 1.0);

    /// <summary>True when ability <paramref name="abilityId"/> has a <see cref="HitShare"/> value set.</summary>
    public bool HasHitShare(int abilityId) => _hitShares.ContainsKey(abilityId);

    /// <summary>The chance of a cast of area ability <paramref name="abilityId"/> hitting each member it picked; null where no value is set.</summary>
    public double? PickedHitShare(int abilityId) => _pickedHitShares.TryGetValue(abilityId, out double share) ? share : null;

    /// <summary>
    /// The chance of a hit or an applied effect of effect <paramref name="effectId"/> of ability <paramref name="abilityId"/>
    /// landing on a member a cast hit; 1 where no value is set. 0 for an effect a slot names that the game never applies. Another
    /// ability with the same effect keeps its own share.
    /// </summary>
    public double EffectShare(int abilityId, int effectId) => _effectShares.GetValueOrDefault((abilityId, effectId), 1.0);

    /// <summary>The share of ability <paramref name="abilityId"/>'s interruptible casts the party's DPS heroes stop; 0 where no value is set.</summary>
    public double StopShare(int abilityId) => _stops.TryGetValue(abilityId, out var stop) ? stop.Share : 0.0;

    /// <summary>The seconds into a cast of ability <paramref name="abilityId"/> at which the party's DPS heroes stop it; 0 where no value is set.</summary>
    public double StopSeconds(int abilityId) => _stops.TryGetValue(abilityId, out var stop) ? stop.Seconds : 0.0;

    private readonly IReadOnlyDictionary<int, (double Share, double Seconds)> _crowdControlStops =
        crowdControlStops ?? new Dictionary<int, (double, double)>();

    /// <summary>The share of ability <paramref name="abilityId"/>'s casts the party's crowd control stops; 0 where no value is set.</summary>
    public double CrowdControlStopShare(int abilityId) => _crowdControlStops.TryGetValue(abilityId, out var stop) ? stop.Share : 0.0;

    /// <summary>The seconds into a cast of ability <paramref name="abilityId"/> at which the party's crowd control stops it; 0 where no value is set.</summary>
    public double CrowdControlStopSeconds(int abilityId) => _crowdControlStops.TryGetValue(abilityId, out var stop) ? stop.Seconds : 0.0;

    private readonly IReadOnlyDictionary<int, double> _endDelays = endDelays ?? new Dictionary<int, double>();

    /// <summary>The seconds ability <paramref name="abilityId"/> stays active after its hits, before its end; 0 where no value is set.</summary>
    public double EndDelaySeconds(int abilityId) => _endDelays.GetValueOrDefault(abilityId, 0.0);
}
