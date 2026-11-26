namespace FellowshipSim.Core.Engine;

/// <summary>
/// The damage pattern of a training fight (<see cref="DamagePatternHits"/>): settings for the hits a healer's party or a
/// tank takes, with no enemy casting. Each kind of hit repeats each of its intervals for the fight's length, its first hit
/// one interval after the fight's start. A kind with an amount or a <see cref="Scale"/> of 0 has no hit.
/// <para>A healer's three kinds are shares of the hit member's max health: <see cref="TankHit"/> on the first living member
/// with role <see cref="Role.Tank"/>, <see cref="PartyPulse"/> on every living member at once, and <see cref="MemberHit"/>
/// on one random living member with another role. A tank's three kinds are base amounts on the hero, each times the
/// <see cref="Dungeons.DifficultyLevel.Damage"/> of the fight's <see cref="FightOptions.EnemyDifficulty"/>:
/// <see cref="AutoAttack"/>, <see cref="PhysicalHit"/> and <see cref="MagicHit"/>.</para>
/// <para>Each default is measured over the boss seconds of the 52 whole-fight files of 11 dungeons that
/// <c>DungeonReader.FromFight</c> reads (<c>tools/measure-damage-pattern.cs</c>; each value's fights are listed in its
/// output, <c>data/research/tank-healer/wp24/defaults.txt</c>), among them 1cAfr4DvZKzMqV76 fight 10 (Ruins of Regath),
/// qrdKLXWa4yR81gHk fight 2 (Cithrel's Fall), xPntaRwjmCWcqVfg fight 3 (Stormwatch) and VTghN4MvYn73PW9k fight 1
/// (Wraithtide Vault). A hit's share is its health loss plus the part other players' absorbs took, over the member's max
/// health. A hit's health loss is its <c>amount</c> less min(<c>absorbed</c>, <c>amount</c>) (WP20: the damage driver
/// 0x1450DCF40 takes max(T − A, 0) of health). A hit's base amount is its <c>unmitigatedAmount</c> over the fight's
/// <c>DifficultyDamageScale</c>, and an avoided hit has none. Hits of one
/// source instance and ability within 100 ms are one cast.</para>
/// <para>Each amount but <see cref="TankHit"/> is the median of its hits. Each interval but <see cref="TankHitInterval"/> is
/// that median over the logs' amount a second of the kind in the same seconds, so a default pattern has the logs' damage a
/// second. The casts cluster (a damage over time ticks on every member each second), so the median seconds between casts is
/// a fifth to a half of the mean, and median amounts at median intervals give two to five times the logs' damage.</para>
/// </summary>
public sealed record DamagePattern
{
    /// <summary>Every setting at its default.</summary>
    public static readonly DamagePattern Default = new();

    // ------------------------------------------------------------------ a healer's pattern

    /// <summary>
    /// The tank's net damage a second over its max health, 0.050481 over 18,252 boss seconds of 52 fights of 11 dungeons, among them 1cAfr4DvZKzMqV76 fight 10 (Ruins of Regath) and 1p7AXmHfwV9CYMxR fight 30 (Cithrel's Fall), (the README's net
    /// damage of a tank with WP20's health loss: its hits' amount less min(absorbed, amount), plus the part other players'
    /// absorbs took, less its own heals), ×
    /// <see cref="DefaultTankHitInterval"/>.
    /// </summary>
    public const double DefaultTankHit = 0.08430;

    /// <summary>The median seconds between the tank's hits of a share of 0.05 or more: 5,444 intervals of 52 fights of 11 dungeons, among them 1cAfr4DvZKzMqV76 fight 10 (Ruins of Regath) and 1p7AXmHfwV9CYMxR fight 30 (Cithrel's Fall).</summary>
    public const double DefaultTankHitInterval = 1.670;

    /// <summary>The median share of the hits of the casts hitting three members or more: 7,409 hits of 50 fights of 11 dungeons, among them 1cAfr4DvZKzMqV76 fight 10 (Ruins of Regath) and 1p7AXmHfwV9CYMxR fight 30 (Cithrel's Fall).</summary>
    public const double DefaultPartyPulse = 0.16616;

    /// <summary>
    /// <see cref="DefaultPartyPulse"/> over the logs' rate in the 18,252 boss seconds of the 52 fights, 0.02150 share a second a member of those casts (0.1600 casts a second;
    /// median gap 1.038 s, mean gap 6.248 s).
    /// </summary>
    public const double DefaultPartyPulseInterval = 7.729;

    /// <summary>The median share of the hits of the casts hitting one or two members other than the tank: 1,787 hits of 51 fights of 11 dungeons, among them 1cAfr4DvZKzMqV76 fight 10 (Ruins of Regath) and 1p7AXmHfwV9CYMxR fight 30 (Cithrel's Fall).</summary>
    public const double DefaultMemberHit = 0.25253;

    /// <summary>
    /// <see cref="DefaultMemberHit"/> over the logs' 0.03339 share a second of those casts (0.1489 casts a second; median gap
    /// 1.137 s, mean gap 6.718 s).
    /// </summary>
    public const double DefaultMemberHitInterval = 7.563;

    // ------------------------------------------------------------------ a tank's pattern

    /// <summary>The median base amount of the tank's hits of an auto attack slot of the source's creature: 7,242 hits of 50 fights of 11 dungeons, among them 1p7AXmHfwV9CYMxR fight 30 (Cithrel's Fall) and 2NwV9b6jdhFnzXJk fight 2 (Silken Hollow).</summary>
    public const double DefaultAutoAttack = 174.360;

    /// <summary>
    /// <see cref="DefaultAutoAttack"/> over the logs' 196.254 base amount a second of auto attacks on the tank, an avoided one at the mean of its ability's landed hits (0.5631 casts a
    /// second; median gap 0.668 s, mean gap 1.776 s).
    /// </summary>
    public const double DefaultAutoAttackInterval = 0.888;

    /// <summary>The median base amount of the tank's other physical hits: 1,437 hits of 47 fights of 11 dungeons, among them 1cAfr4DvZKzMqV76 fight 10 (Ruins of Regath) and 1p7AXmHfwV9CYMxR fight 30 (Cithrel's Fall).</summary>
    public const double DefaultPhysicalHit = 341.026;

    /// <summary>
    /// <see cref="DefaultPhysicalHit"/> over the logs' 35.434 base amount a second of those hits (0.0764 casts a second; median
    /// gap 2.237 s, mean gap 13.084 s).
    /// </summary>
    public const double DefaultPhysicalHitInterval = 9.624;

    /// <summary>The median base amount of the tank's magic hits: 4,108 hits of 50 fights of 11 dungeons, among them 1cAfr4DvZKzMqV76 fight 10 (Ruins of Regath) and 1p7AXmHfwV9CYMxR fight 30 (Cithrel's Fall).</summary>
    public const double DefaultMagicHit = 116.892;

    /// <summary>
    /// <see cref="DefaultMagicHit"/> over the logs' 45.501 base amount a second of those hits (0.2265 casts a second; median gap
    /// 1.004 s, mean gap 4.415 s).
    /// </summary>
    public const double DefaultMagicHitInterval = 2.569;

    // ------------------------------------------------------------------ both patterns

    /// <summary>Each hit's spread and each interval's: <see cref="IncomingRolls.Spread"/>, from 0.9 to 1.1 of the value at 0.2, the presets' <c>DefaultSpread</c>.</summary>
    public const double DefaultSpread = 0.2;

    /// <summary>The multiplier of the three amounts with no <c>damage_scale</c> line.</summary>
    public const double DefaultScale = 1;

    /// <summary>The name of each kind's row in a result's damage taken: its setting's key.</summary>
    public const string TankHitName = "tank_hit", PartyPulseName = "party_pulse", MemberHitName = "member_hit",
        AutoAttackName = "auto_attack", PhysicalHitName = "physical_hit", MagicHitName = "magic_hit";

    /// <summary>The ability ID of each kind's hit: none, since no game record has the pattern.</summary>
    public const int AbilityId = 0;

    /// <summary>A healer's hits: school <see cref="DamageSchool.Magic"/> and a preset of no flag, so the member's Armor and avoidance leave them as they are.</summary>
    public const DamageSchool HealerSchool = DamageSchool.Magic;

    /// <summary>The preset of an auto attack, a creature's auto attack: 5,942 of the 7,242 auto attack hits on the tank.</summary>
    public static EffectCalculationPreset AutoAttackPreset => EffectCalculationPresets.EnemyPhysicalAutoAttack;

    /// <summary>The preset of the most of the tank's other physical hits: 611 of 1,437, EnemyPhysicalDirect next with 389.</summary>
    public static EffectCalculationPreset PhysicalHitPreset => EffectCalculationPresets.EnemyPhysicalArea;

    /// <summary>The preset of the most of the tank's magic hits: 2,014 of 4,108, EnemyMagicalOT next with 1,571.</summary>
    public static EffectCalculationPreset MagicHitPreset => EffectCalculationPresets.EnemyMagicalArea;

    /// <summary>The setting <c>tank_hit</c>: the share of the tank member's max health of each hit on it.</summary>
    public double TankHit { get; init; } = DefaultTankHit;

    /// <summary>The setting <c>tank_hit_interval</c>, in seconds.</summary>
    public double TankHitInterval { get; init; } = DefaultTankHitInterval;

    /// <summary>The setting <c>party_pulse</c>: the share of each member's max health of each pulse's hit on it.</summary>
    public double PartyPulse { get; init; } = DefaultPartyPulse;

    /// <summary>The setting <c>party_pulse_interval</c>, in seconds.</summary>
    public double PartyPulseInterval { get; init; } = DefaultPartyPulseInterval;

    /// <summary>The setting <c>member_hit</c>: the share of the member's max health of each hit on one member other than a tank.</summary>
    public double MemberHit { get; init; } = DefaultMemberHit;

    /// <summary>The setting <c>member_hit_interval</c>, in seconds.</summary>
    public double MemberHitInterval { get; init; } = DefaultMemberHitInterval;

    /// <summary>The setting <c>auto_attack</c>: the base amount of each auto attack on a tank.</summary>
    public double AutoAttack { get; init; } = DefaultAutoAttack;

    /// <summary>The setting <c>auto_attack_interval</c>, in seconds.</summary>
    public double AutoAttackInterval { get; init; } = DefaultAutoAttackInterval;

    /// <summary>The setting <c>physical_hit</c>: the base amount of each physical hit on a tank.</summary>
    public double PhysicalHit { get; init; } = DefaultPhysicalHit;

    /// <summary>The setting <c>physical_hit_interval</c>, in seconds.</summary>
    public double PhysicalHitInterval { get; init; } = DefaultPhysicalHitInterval;

    /// <summary>The setting <c>magic_hit</c>: the base amount of each magic hit on a tank.</summary>
    public double MagicHit { get; init; } = DefaultMagicHit;

    /// <summary>The setting <c>magic_hit_interval</c>, in seconds.</summary>
    public double MagicHitInterval { get; init; } = DefaultMagicHitInterval;

    /// <summary>The setting <c>damage_spread</c>: each hit's spread.</summary>
    public double Spread { get; init; } = DefaultSpread;

    /// <summary>The setting <c>damage_interval_spread</c>: each interval's spread.</summary>
    public double IntervalSpread { get; init; } = DefaultSpread;

    /// <summary>The setting <c>damage_scale</c>: the multiplier of the three amounts.</summary>
    public double Scale { get; init; } = DefaultScale;
}
