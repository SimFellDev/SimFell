namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class SolarShield : XavianAbility, IDefensiveEffect
{
    public const int BuffEffectId = 2551;
    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().BuffDuration));

    public List<Func<SimulationContext, double>> AbsorbMultipliers { get; } = new();

    public event Action<SimulationContext, double>? Shielded;

    public SolarShield(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        IgnoresGcd = true;
    }

    public double MaxAbsorb(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var absorb = Tuned.AbsorbStrengthCoefficient * Owner.PrimaryAttribute(now) * (1.0 + Owner.Expertise(now));
        foreach (var multiplier in AbsorbMultipliers) absorb *= multiplier(ctx);
        return absorb;
    }

    public List<Func<SimulationContext, double>> AddedShares { get; } = new();

    public double AppliedAbsorb(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        return Tuned.AbsorbStrengthCoefficient * Owner.PrimaryAttribute(now) * (1.0 + Owner.Expertise(now));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        var absorb = MaxAbsorb(ctx);
        var added = AddedShare(ctx);
        Xavian.Auras.Apply(Buff, ctx.CurrentTime);
        var applied = ctx.ApplyAbsorb(ctx.HeroMember, Owner, BuffEffectId, AppliedAbsorb(ctx), Tuned.BuffDuration,
            Tuned.IncomingDamageMultiplier, this);
        if (applied != null) applied.Amount *= 1.0 + added;
        _absorb = applied;
        Shielded?.Invoke(ctx, absorb);
    }

    private double AddedShare(SimulationContext ctx)
    {
        var added = 0.0;
        foreach (var share in AddedShares) added += share(ctx);
        return added;
    }

    public bool DefensiveUp(SimTime now) => Xavian.Auras.HasAura(Buff, now);

    public double DamageUnder(double damage, SimulationContext ctx) => Math.Max(0.0, damage - AppliedAbsorb(ctx) * (1.0 + AddedShare(ctx)));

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
