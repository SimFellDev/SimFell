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
    IReadOnlyDictionary<int, (double Share, double Seconds)>? stops = null, IReadOnlyDictionary<int, double>? pickedHitShares = null)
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

    /// <summary>The values from the logs.</summary>
    public static EnemyAbilityTuning Logged { get; } = new(LoggedHitShares, LoggedStops, LoggedPickedHitShares);

    private readonly IReadOnlyDictionary<int, double> _hitShares = hitShares ?? new Dictionary<int, double>();
    private readonly IReadOnlyDictionary<int, (double Share, double Seconds)> _stops = stops ?? new Dictionary<int, (double, double)>();
    private readonly IReadOnlyDictionary<int, double> _pickedHitShares = pickedHitShares ?? new Dictionary<int, double>();

    /// <summary>The chance of a cast of ability <paramref name="abilityId"/> hitting each other member in its area; 1 where no value is set.</summary>
    public double HitShare(int abilityId) => _hitShares.GetValueOrDefault(abilityId, 1.0);

    /// <summary>True when ability <paramref name="abilityId"/> has a <see cref="HitShare"/> value set.</summary>
    public bool HasHitShare(int abilityId) => _hitShares.ContainsKey(abilityId);

    /// <summary>The chance of a cast of area ability <paramref name="abilityId"/> hitting each member it picked; null where no value is set.</summary>
    public double? PickedHitShare(int abilityId) => _pickedHitShares.TryGetValue(abilityId, out double share) ? share : null;

    /// <summary>The share of ability <paramref name="abilityId"/>'s interruptible casts the party's DPS heroes stop; 0 where no value is set.</summary>
    public double StopShare(int abilityId) => _stops.TryGetValue(abilityId, out var stop) ? stop.Share : 0.0;

    /// <summary>The seconds into a cast of ability <paramref name="abilityId"/> at which the party's DPS heroes stop it; 0 where no value is set.</summary>
    public double StopSeconds(int abilityId) => _stops.TryGetValue(abilityId, out var stop) ? stop.Seconds : 0.0;
}
