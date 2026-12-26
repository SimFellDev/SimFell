namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class Shockwave : HelenaAbility
{
    public const int DamageEffectId = 1272;
    public const int SlowEffectId = 1270;
    public const double SlowSeconds = 5.0;
    public const double ShieldsUpReductionSeconds = 6.0;

    public static readonly AuraDef Slow = AuraDef.Tuned(t => AuraDef.Effect("Shockwave", SlowEffectId, t.Of<Tuning>().SlowSeconds));

    private readonly ShieldSlam.Tuning _shieldSlam;

    public double ToughnessShare => _shieldSlam.ToughnessMeleeAoeSlowStrengthScalerPerHit / _shieldSlam.ToughnessMaxToughnessStrengthScaler;

    public double BonusToughnessShare { get; set; }

    public event Action<SimulationContext, EnemyTarget>? Struck;

    public Shockwave(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        AoeTargetThreshold = tuned.TargetCountThreshold;
        _shieldSlam = Tunings.Of<ShieldSlam.Tuning>();
        DamageLogId = LogIds.Effect(DamageEffectId);
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(ShieldsUp), tuned.ShieldsUpReductionSeconds));
    }

    public void Explode(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        var targets = ctx.Outcomes.SelectTargets(DamageLogId, Enemies(ctx, target), ctx);
        if (targets.Count > Tuned.AbilityMaxTargets) targets = targets.Take(Tuned.AbilityMaxTargets).ToList();
        var falloff = targets.Count > Tuned.TargetCountThreshold ? Math.Sqrt((double)Tuned.TargetCountThreshold / targets.Count) : 1.0;
        for (var i = 0; i < targets.Count; i++)
        {
            var enemy = targets[i];
            DealDamage(ctx, enemy, damageMultiplier: falloff);
            enemy.Auras.Apply(Slow, now);
            Struck?.Invoke(ctx, enemy);
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Explode(ctx, target);
        Helena.GainToughness(ToughnessShare + BonusToughnessShare, ctx);
        ApplyVeteranOfWar(ctx);
    }
}
