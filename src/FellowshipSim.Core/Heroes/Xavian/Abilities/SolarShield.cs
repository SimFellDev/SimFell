namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class SolarShield : XavianAbility
{
    public const int BuffEffectId = 2551;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.BuffDuration);

    public List<Func<SimulationContext, double>> AbsorbMultipliers { get; } = new();

    public event Action<SimulationContext, double>? Shielded;

    public SolarShield(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = AbilityCost;
        IgnoresGcd = true;
    }

    public double MaxAbsorb(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        double absorb = Constants.AbsorbStrengthCoefficient * Owner.PrimaryAttribute(now) * (1.0 + Owner.Expertise(now));
        foreach (var multiplier in AbsorbMultipliers) absorb *= multiplier(ctx);
        return absorb;
    }

    public List<Func<SimulationContext, double>> AddedShares { get; } = new();

    public double AppliedAbsorb(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        return Constants.AbsorbStrengthCoefficient * Owner.PrimaryAttribute(now) * (1.0 + Owner.Expertise(now));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        double absorb = MaxAbsorb(ctx);
        double added = 0.0;
        foreach (var share in AddedShares) added += share(ctx);
        Xavian.Auras.Apply(Buff, ctx.CurrentTime);
        var applied = ctx.ApplyAbsorb(ctx.HeroMember, Owner, BuffEffectId, AppliedAbsorb(ctx), Constants.BuffDuration,
            Constants.IncomingDamageMultiplier, this);
        if (applied != null) applied.Amount *= 1.0 + added;
        _absorb = applied;
        Shielded?.Invoke(ctx, absorb);
    }

    private Absorb? _absorb;

    public void ResetState() => _absorb = null;

    public event Action<SimulationContext>? UsedUp;

    public override void Connect()
    {
        Owner.OnDamageTaken += (_, _, ctx) =>
        {
            if (_absorb is not { } absorb || absorb.IsActive(ctx.CurrentTime)) return;
            _absorb = null;
            if (absorb.EndTime <= ctx.CurrentTime) return;
            Xavian.Auras.Remove(Buff, ctx.CurrentTime);
            UsedUp?.Invoke(ctx);
        };
    }
}
