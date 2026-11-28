namespace FellowshipSim.Core.Engine;

/// <summary>
/// The built-in default list of a <see cref="DamagePattern"/>: the pattern reader's lines (<c>PatternReader</c>) over the 41
/// whole-fight files of data/fights of patch 0.5.1.0 (<c>GamePatch.Current.Covers</c>), 11 dungeons (Cithrel's Fall 7,
/// Wraithtide Vault 5, Godfall Quarry 5, Ruins of Regath 4, Scryer's Peak 4, Urrak Markets 4, Empyrean Sands 3, Stormwatch 3,
/// Crown of the Wild 2, Silken Hollow 2, Xul, The Blood Monolith 2), 14,570 boss seconds and 25,435 trash seconds, from
/// <c>tools/measure-damage-pattern.cs</c> (its output: data/research/tank-healer/pattern-model/defaults.txt, with each line's
/// fights). Each line's hits and casts below count the groups folded into it. The list's base amount a second is 515.62
/// against the logs' 515.39 over the same seconds.
/// </summary>
public static class DamagePatternDefaults
{
    // ------------------------------------------------------------------ boss phase

    /// <summary>9,604 hits, 9,554 casts of 38 fights; the auto attacks on the tank (and 83 hits on others, folded in).</summary>
    public static readonly IncomingHitKind BossAutoAttack =
        new("auto_attack", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 163.4, 0.8, Phase: IncomingHitPhase.Boss);

    /// <summary>112 hits, 112 casts of 22 fights: hits on the tank alone of a base amount of 1000 or more.</summary>
    public static readonly IncomingHitKind BossTankBuster =
        new("tank_buster", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalArea", 1204.1, 128.523, Phase: IncomingHitPhase.Boss);

    /// <summary>1,674 hits, 1,545 casts of 36 fights.</summary>
    public static readonly IncomingHitKind BossPhysicalHitOnTank =
        new("physical_hit", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 215.8, 6.332, Phase: IncomingHitPhase.Boss);

    /// <summary>421 hits, 419 casts of 34 fights.</summary>
    public static readonly IncomingHitKind BossPhysicalHit =
        new("physical_hit", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalDirect", 275.2, 35.833, Phase: IncomingHitPhase.Boss);

    /// <summary>957 hits, 867 casts of 34 fights.</summary>
    public static readonly IncomingHitKind BossSpellOnTank =
        new("spell", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalArea", 318, 16.095, Phase: IncomingHitPhase.Boss);

    /// <summary>645 hits, 643 casts of 32 fights.</summary>
    public static readonly IncomingHitKind BossSpell =
        new("spell", IncomingHitTarget.NotTank, DamageSchool.Magic, "EnemyMagicalDirect", 140.7, 13.393, Phase: IncomingHitPhase.Boss);

    /// <summary>10,119 hits, 2,533 casts of 37 fights.</summary>
    public static readonly IncomingHitKind BossAoe =
        new("aoe", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalArea", 59.8, 2.675, Phase: IncomingHitPhase.Boss);

    /// <summary>2,616 ticks, 381 casts of 33 fights.</summary>
    public static readonly IncomingHitKind BossDot =
        new("dot", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalOT", 67.2, 23.048, Period: 1.2, Duration: 5, Phase: IncomingHitPhase.Boss);

    // ------------------------------------------------------------------ trash phase

    /// <summary>67,172 hits, 67,121 casts of 41 fights; the auto attacks on the tank (and 981 hits of others, folded in).</summary>
    public static readonly IncomingHitKind TrashAutoAttack =
        new("auto_attack", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 158.9, 0.348, Phase: IncomingHitPhase.Trash);

    /// <summary>7,880 hits, 7,416 casts of 41 fights.</summary>
    public static readonly IncomingHitKind TrashPhysicalHitOnTank =
        new("physical_hit", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 216.1, 2.886, Phase: IncomingHitPhase.Trash);

    /// <summary>2,212 hits, 2,209 casts of 41 fights.</summary>
    public static readonly IncomingHitKind TrashPhysicalHit =
        new("physical_hit", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalDirect", 80.8, 7.488, Phase: IncomingHitPhase.Trash);

    /// <summary>4,090 hits, 3,468 casts of 39 fights.</summary>
    public static readonly IncomingHitKind TrashSpellOnTank =
        new("spell", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalDirect", 84.6, 5.843, Phase: IncomingHitPhase.Trash);

    /// <summary>2,937 hits, 786 casts of 36 fights.</summary>
    public static readonly IncomingHitKind TrashAoe =
        new("aoe", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalArea", 98.5, 29.642, Phase: IncomingHitPhase.Trash);

    /// <summary>6,782 ticks, 1,162 casts of 38 fights.</summary>
    public static readonly IncomingHitKind TrashDot =
        new("dot", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalOT", 55.2, 22.759, Period: 1, Duration: 2, Phase: IncomingHitPhase.Trash);

    /// <summary>The default list.</summary>
    public static IReadOnlyList<IncomingHitKind> Hits { get; } =
    [
        BossAutoAttack, BossTankBuster, BossPhysicalHitOnTank, BossPhysicalHit, BossSpellOnTank, BossSpell, BossAoe, BossDot,
        TrashAutoAttack, TrashPhysicalHitOnTank, TrashPhysicalHit, TrashSpellOnTank, TrashAoe, TrashDot,
    ];
}
