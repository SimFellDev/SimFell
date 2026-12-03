namespace FellowshipSim.Core.Engine;

public static class DamagePatternDefaults
{
    public static readonly IncomingHitKind BossAutoAttack =
        new("auto_attack", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 285.3, 1.391, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.51);

    public static readonly IncomingHitKind BossTankBuster =
        new("tank_buster", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalArea", 1218.8, 130.092, Phase: IncomingHitPhase.Boss, Spread: 0.46, IntervalSigma: 0.57);

    public static readonly IncomingHitKind BossPhysicalHitOnTank =
        new("physical_hit", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 323.8, 9.596, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.29);

    public static readonly IncomingHitKind BossPhysicalHit =
        new("physical_hit", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalDirect", 264.3, 32.97, Phase: IncomingHitPhase.Boss, Spread: 1.69, IntervalSigma: 1.03);

    public static readonly IncomingHitKind BossSpellOnTank =
        new("spell", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalArea", 315.7, 16.391, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.1);

    public static readonly IncomingHitKind BossSpell =
        new("spell", IncomingHitTarget.NotTank, DamageSchool.Magic, "EnemyMagicalDirect", 223.7, 18.5, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.18);

    public static readonly IncomingHitKind BossAoe =
        new("aoe", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalArea", 121.6, 5.226, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 1.24);

    public static readonly IncomingHitKind BossDot =
        new("dot", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalOT", 76, 50.94, Period: 1.2, Duration: 5, Phase: IncomingHitPhase.Boss, Spread: 2, IntervalSigma: 0.96);

    public static readonly IncomingHitKind TrashAutoAttack =
        new("auto_attack", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 173.2, 0.379, Phase: IncomingHitPhase.Trash, Spread: 1.67, IntervalSigma: 1.25);

    public static readonly IncomingHitKind TrashPhysicalHitOnTank =
        new("physical_hit", IncomingHitTarget.Tank, DamageSchool.Physical, "EnemyPhysicalAutoAttack", 253.6, 3.426, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.28);

    public static readonly IncomingHitKind TrashPhysicalHit =
        new("physical_hit", IncomingHitTarget.NotTank, DamageSchool.Physical, "EnemyPhysicalDirect", 94.2, 3.695, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.31);

    public static readonly IncomingHitKind TrashSpellOnTank =
        new("spell", IncomingHitTarget.Tank, DamageSchool.Magic, "EnemyMagicalDirect", 124.3, 15.417, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.21);

    public static readonly IncomingHitKind TrashAoe =
        new("aoe", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalArea", 115.1, 34.637, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.21);

    public static readonly IncomingHitKind TrashDot =
        new("dot", IncomingHitTarget.All, DamageSchool.Magic, "EnemyMagicalOT", 60.5, 45.132, Period: 1, Duration: 2, Phase: IncomingHitPhase.Trash, Spread: 2, IntervalSigma: 1.02);

    public static IReadOnlyList<IncomingHitKind> Hits { get; } =
    [
        BossAutoAttack, BossTankBuster, BossPhysicalHitOnTank, BossPhysicalHit, BossSpellOnTank, BossSpell, BossAoe, BossDot,
        TrashAutoAttack, TrashPhysicalHitOnTank, TrashPhysicalHit, TrashSpellOnTank, TrashAoe, TrashDot,
    ];
}
