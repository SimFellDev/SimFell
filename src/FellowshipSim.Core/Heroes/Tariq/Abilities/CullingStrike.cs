namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class CullingStrike : TariqAbility
{
    public const double MaxFurySpent = 10.0;
    public const double DamagePerFury = 0.40;
    public const double ExecuteHealthFraction = 0.30;

    public event Action<SimulationContext>? Struck;

    public AuraDef? FreeStrike { get; internal set; }
    public double FreeStrikeFury { get; internal set; }

    public CullingStrike(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().StrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        IgnoresGcd = true;
    }

    private bool HasFreeStrike(SimTime now) => FreeStrike != null && Owner.Auras.HasAura(FreeStrike, now);

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var target = Owner.CurrentTarget;
        if (target != null && target.HealthFraction > Tuned.ExecuteHealthFraction && !HasFreeStrike(ctx.CurrentTime))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs a target at {Tuned.ExecuteHealthFraction:0%} health or less (target at {target.HealthPercent:0}%)" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Tariq;
        TriggerCooldown(ctx);
        double spent;
        if (HasFreeStrike(ctx.CurrentTime))
        {
            hero.Auras.ConsumeStack(FreeStrike!, ctx.CurrentTime);
            spent = FreeStrikeFury;
        }
        else
        {
            spent = Math.Min(Tuned.MaxFurySpent, hero.ResourceAmount(Tariq.Fury));
            if (spent > 0) hero.SpendFury(spent, ctx);
        }
        DealDamage(ctx, target, damageMultiplier: 1.0 + Tuned.DamagePerFury * spent);
        Struck?.Invoke(ctx);
    }
}
