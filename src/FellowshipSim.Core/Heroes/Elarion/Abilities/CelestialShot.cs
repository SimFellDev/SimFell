namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class CelestialShot : ElarionAbility
{
    public const int ImpetusEffectId = 1867;
    public const double ImpetusSeconds = 15.0;
    public const int ImpetusMaxStacks = 2;
    public const double ImpetusProcsPerMinute = 2.0;
    public const int ImpetusMarkStacks = 3;
    public static readonly ProcKey ImpetusProcKey = ProcKey.Of("celestial_impetus");

    public static readonly AuraDef Impetus = AuraDef.Tuned(t => AuraDef.Effect("Celestial Impetus", ImpetusEffectId,
        t.Of<Tuning>().ImpetusSeconds, t.Of<Tuning>().ImpetusMaxStacks));

    public event Action<SimulationContext, EnemyTarget>? ImpetusConsumed;

    private readonly RealPpm _impetus;

    public CelestialShot(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.AgilityCoefficient;
        FocusCost = tuned.Cost;
        _impetus = new RealPpm(ImpetusProcKey, tuned.ImpetusProcsPerMinute);
    }

    public override void Connect()
    {
        var focusedShot = Elarion.GetAbility<FocusedShot>();
        if (focusedShot == null) return;
        focusedShot.Landed += (ctx, _) =>
        {
            if (_impetus.Roll(Owner, ctx)) Owner.Auras.Apply(Impetus, ctx.CurrentTime);
        };
    }

    public override double CostAt(SimTime now) => Owner.Auras.HasAura(Impetus, now) ? 0.0 : base.CostAt(now);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        var impetus = Owner.Auras.HasAura(Impetus, now);
        if (impetus)
        {
            Owner.Auras.ConsumeStack(Impetus, now);
            LunarlightMark.Mark(ctx, target, Tuned.ImpetusMarkStacks);
            ImpetusConsumed?.Invoke(ctx, target);
        }
        else
        {
            Pay(ctx, CostAt(now));
        }
        DealDamage(ctx, target);
    }
}
