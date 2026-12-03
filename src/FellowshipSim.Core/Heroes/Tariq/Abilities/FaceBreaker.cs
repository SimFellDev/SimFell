namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class FaceBreaker : TariqAbility
{
    public const double FuryGain = 7.0;

    public const int SplashId = 2241;
    public const double SplashFraction = 0.5;
    public const double SplashTargetThreshold = 12;

    public FaceBreaker(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.StrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Tariq.GainFury(FuryGain, ctx, target);
        DealDamage(ctx, target, onLanded: (c, dealt) => Splash(c, target, dealt));
    }

    private void Splash(SimulationContext ctx, EnemyTarget target, double dealt)
    {
        if (dealt <= 0.0) return;
        var nearby = ctx.Outcomes.SelectTargets(SplashId, ctx.ActiveEnemiesExcept(target), ctx);
        if (nearby.Count == 0) return;
        double falloff = nearby.Count > SplashTargetThreshold ? Math.Sqrt(SplashTargetThreshold / nearby.Count) : 1.0;
        double damage = dealt * SplashFraction * falloff;
        for (int i = 0; i < nearby.Count; i++)
        {
            ctx.ApplyDamage(Owner, nearby[i], damage, SplashId, AbilityName, canCrit: false, 0.0, 1.0);
        }
    }
}
