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
/// </list>
/// <see cref="Logged"/> has the values from the logs, each with its fights named; a fight's
/// <see cref="SimulationContext.EnemyTuning"/> reads them.
/// </summary>
public sealed class EnemyAbilityTuning(IReadOnlyDictionary<int, double>? hitShares = null,
    IReadOnlyDictionary<int, (double Share, double Seconds)>? stops = null, IReadOnlyDictionary<int, double>? pickedHitShares = null,
    IReadOnlyDictionary<(int AbilityId, int EffectId), double>? effectShares = null)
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
    };

    private static readonly Dictionary<int, (double Share, double Seconds)> LoggedStops = new()
    {
        // Empyrean Sands
        [1618] = (SinnarisWrathStopShare, SinnarisWrathStopSeconds),
        [2039] = (PiercingHowlStopShare, PiercingHowlStopSeconds),
        [2042] = (FrenzyStopShare, FrenzyStopSeconds),
        [2206] = (MaliceBoltStopShare, MaliceBoltStopSeconds),
        [2106] = (BloodBoltStopShare, BloodBoltStopSeconds),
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
    };

    /// <summary>The values from the logs.</summary>
    public static EnemyAbilityTuning Logged { get; } = new(LoggedHitShares, LoggedStops, LoggedPickedHitShares, LoggedEffectShares);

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
}
