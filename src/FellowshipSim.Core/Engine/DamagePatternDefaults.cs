namespace FellowshipSim.Core.Engine;

/// <summary>
/// The built-in default list of a <see cref="DamagePattern"/>: the pattern reader's lines (<c>PatternReader</c>) over the 41
/// whole-fight files of data/fights of patch 0.5.1.0 (<c>GamePatch.Current.Covers</c>), 11 dungeons (Cithrel's Fall 7,
/// Wraithtide Vault 5, Godfall Quarry 5, Ruins of Regath 4, Scryer's Peak 4, Urrak Markets 4, Empyrean Sands 3, Stormwatch 3,
/// Crown of the Wild 2, Silken Hollow 2, Xul, The Blood Monolith 2), 14,570 boss seconds and 25,435 trash seconds, from
/// <c>tools/measure-damage-pattern.cs</c> (its output: data/research/tank-healer/pattern-spikes/defaults.txt, with each line's
/// fights). A group under 1% of its phase's base amount folds into a line of its target first (<c>PatternReading.Hosts</c>).
/// Each line's hits and casts below count the groups folded into it. A line's amount is the mean of those landed hits, its
/// <c>spread</c> 2 sqrt 3 × their coefficient of variation (at most 2) and its <c>interval_sigma</c> sqrt(ln(1 + c²)) of the
/// coefficient of variation c of the gaps between its casts in each fight's phase time, each over its fight's mean gap; each comment has both coefficients
/// (PatternSpikeDecompositionTests, pattern-spikes/decomposition-before.txt). The list's base amount a second is 515.03
/// against the logs' 515.39 over the same seconds.
/// </summary>
public static class DamagePatternDefaults
{
    // ------------------------------------------------------------------ boss phase

    /// <summary>9,869 hits, 9,550 casts of 38 fights; the auto attacks on the tank, with 346 ticks on the tank folded in. Amounts CV 1.012, gaps CV 3.723.</summary>
    public static readonly IncomingHitKind BossAutoAttack =
        new("auto_attack", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 285.3, 1.391, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.64);

    /// <summary>112 hits, 112 casts of 22 fights: hits on the tank alone of a base amount of 1000 or more. Amounts CV 0.120, gaps CV 0.632.</summary>
    public static readonly IncomingHitKind BossTankBuster =
        new("tank_buster", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalArea", 1218.8, 130.092, Phase: IncomingHitPhase.Boss, Spread: 0.41, IntervalSigma: 0.58);

    /// <summary>1,652 hits, 1,534 casts of 36 fights. Amounts CV 0.740, gaps CV 2.481.</summary>
    public static readonly IncomingHitKind BossPhysicalHitOnTank =
        new("physical_hit", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 323.8, 9.596, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.4);

    /// <summary>443 hits, 430 casts of 34 fights. Amounts CV 0.494, gaps CV 1.605.</summary>
    public static readonly IncomingHitKind BossPhysicalHit =
        new("physical_hit", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalDirect", 264.3, 32.97, Phase: IncomingHitPhase.Boss, Spread: 1.71, IntervalSigma: 1.13);

    /// <summary>889 hits, 833 casts of 34 fights. Amounts CV 0.632, gaps CV 1.862.</summary>
    public static readonly IncomingHitKind BossSpellOnTank =
        new("spell", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalArea", 315.7, 16.391, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.22);

    /// <summary>794 hits, 757 casts of 35 fights, with 81 auto attacks on the others folded in. Amounts CV 0.984, gaps CV 1.993.</summary>
    public static readonly IncomingHitKind BossSpell =
        new("spell", IncomingHitTarget.NotTank, DamageSchool.Magic, "EnemyMagicalDirect", 223.7, 18.5, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.27);

    /// <summary>11,245 hits, 2,604 casts of 39 fights, with 1,126 ticks on every member folded in. Amounts CV 2.906, gaps CV 2.003.</summary>
    public static readonly IncomingHitKind BossAoe =
        new("aoe", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalArea", 121.6, 5.226, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.27);

    /// <summary>1,144 ticks, 234 casts of 30 fights. Amounts CV 0.869, gaps CV 1.314.</summary>
    public static readonly IncomingHitKind BossDot =
        new("dot", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalOT", 76, 50.94, Period: 1.2, Duration: 5, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1);

    // ------------------------------------------------------------------ trash phase

    /// <summary>67,308 hits, 66,524 casts of 41 fights; the auto attacks on the tank, with 1,102 ticks and 11 tank busters on the tank folded in. Amounts CV 0.491, gaps CV 1.925.</summary>
    public static readonly IncomingHitKind TrashAutoAttack =
        new("auto_attack", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 173.2, 0.379, Phase: IncomingHitPhase.Trash, Spread: 1.7, IntervalSigma: 1.24);

    /// <summary>7,802 hits, 7,378 casts of 41 fights. Amounts CV 0.560, gaps CV 2.208.</summary>
    public static readonly IncomingHitKind TrashPhysicalHitOnTank =
        new("physical_hit", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 253.6, 3.426, Phase: IncomingHitPhase.Trash, Spread: 1.94, IntervalSigma: 1.33);

    /// <summary>6,870 hits, 5,763 casts of 41 fights, with the others' auto attacks (966), spells (2,440) and ticks (1,174) folded in. Amounts CV 0.994, gaps CV 2.318.</summary>
    public static readonly IncomingHitKind TrashPhysicalHit =
        new("physical_hit", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalDirect", 94.2, 3.695, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.36);

    /// <summary>1,650 hits, 1,329 casts of 36 fights. Amounts CV 1.035, gaps CV 1.796.</summary>
    public static readonly IncomingHitKind TrashSpellOnTank =
        new("spell", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalDirect", 124.3, 15.417, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.2);

    /// <summary>2,937 hits, 786 casts of 36 fights. Amounts CV 0.710, gaps CV 2.186.</summary>
    public static readonly IncomingHitKind TrashAoe =
        new("aoe", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalArea", 115.1, 34.637, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.32);

    /// <summary>4,506 ticks, 382 casts of 28 fights. Amounts CV 0.600, gaps CV 1.467.</summary>
    public static readonly IncomingHitKind TrashDot =
        new("dot", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalOT", 60.5, 45.132, Period: 1, Duration: 2, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.07);

    /// <summary>The default list.</summary>
    public static IReadOnlyList<IncomingHitKind> Hits { get; } =
    [
        BossAutoAttack, BossTankBuster, BossPhysicalHitOnTank, BossPhysicalHit, BossSpellOnTank, BossSpell, BossAoe, BossDot,
        TrashAutoAttack, TrashPhysicalHitOnTank, TrashPhysicalHit, TrashSpellOnTank, TrashAoe, TrashDot,
    ];
}
