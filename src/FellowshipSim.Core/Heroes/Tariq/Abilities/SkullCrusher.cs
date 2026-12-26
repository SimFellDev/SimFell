namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class SkullCrusher : TariqAbility
{
    public const double CooldownSeconds = 1.0;
    public const string LightningName = "Thunder Call: Skull Crusher";
    private static readonly TallyName LightningTallyName = TallyName.Of(LightningName);

    public event Action<SimulationContext, EnemyTarget, double>? Landed;

    public SkullCrusher(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetCooldown(tuned.CooldownSeconds, scalesWithHaste: true);
        GlobalCooldownSeconds = tuned.AbilityGlobalCooldown;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal) =>
        CanPay(ctx, Tariq.FocusedWrath.Cost(Tuned.AbilityCost, ctx.CurrentTime), explain, out refusal);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Tariq;
        TriggerCooldown(ctx);
        var multiplier = hero.FocusedWrath.Spend(Tuned.AbilityCost, ctx);
        DealDamage(ctx, target, damageMultiplier: multiplier, onLanded: (c, dealt) => Landed?.Invoke(c, target, dealt));
        if (hero.IsCharged(ctx.CurrentTime))
        {
            DealDamage(ctx, target, damageMultiplier: multiplier * Tuned.LightningStrengthCoefficient / Tuned.StrengthCoefficient, overrideName: LightningTallyName,
                extraCritChance: hero.LightningCritChance);
        }
    }
}
