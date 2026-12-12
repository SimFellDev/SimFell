namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class HoldTheLine : HelenaAbility
{
    public const double ReductionSeconds = 10.0;
    public const int EmpoweredEffectId = 2435;
    public const double EmpoweredSeconds = 12.0;
    public const int EmpoweredMaxStacks = 2;
    public const int BarrierEffectId = 2229;

    public static readonly AuraDef Empowered = AuraDef.Effect("Empowered Shield Slam", EmpoweredEffectId, EmpoweredSeconds, EmpoweredMaxStacks);

    public const double BarrierSeconds = ShieldSlam.Constants.AbsorbProcDuration;

    public const double BarrierStrengthCoefficient = ShieldSlam.Constants.AbsorbProcStrCoefficient;

    public static readonly AuraDef Barrier = AuraDef.Effect("Empowered Shield Slam: Barrier", BarrierEffectId, BarrierSeconds);

    public const double BarrierLoggedConsumptionScaler = 1.0;

    public double BarrierConsumptionScaler { get; set; } = BarrierLoggedConsumptionScaler;

    private Ability? _barrierSource;

    public Absorb? BarrierAbsorb { get; private set; }

    public bool BarrierUp(SimTime now) => Helena.Auras.HasAura(Barrier, now) && (Helena.FollowsLog || BarrierAbsorb?.IsActive(now) == true);

    public Absorb? ApplyBarrier(SimulationContext ctx)
    {
        var source = _barrierSource ??= new BarrierAbility(Helena);
        var now = ctx.CurrentTime;
        var amount = BarrierStrengthCoefficient * Helena.PrimaryAttribute(now) * (1.0 + Helena.Expertise(now));
        Helena.Auras.Apply(Barrier, now);
        return BarrierAbsorb = ctx.ApplyAbsorb(ctx.HeroMember, Helena, BarrierEffectId, amount, BarrierSeconds, BarrierConsumptionScaler, source);
    }

    private sealed class BarrierAbility(Helena owner) : Ability(owner, LogIds.Effect(BarrierEffectId), Barrier.Name)
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    public HoldTheLine(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(ShieldSlam), ReductionSeconds));
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(ShieldThrow), ReductionSeconds));
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(ShieldsUp), ReductionSeconds));
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(Shockwave), ReductionSeconds));
    }

    public void UseChargesWithHaste(int charges) => SetCooldown(AbilityCooldown, charges, scalesWithHaste: true);

    public override void Connect()
    {
        if (Helena.GetAbility<ShieldSlam>() is { } shieldSlam)
        {
            shieldSlam.Slammed += ctx =>
            {
                if (!Helena.Auras.HasAura(Empowered, ctx.CurrentTime)) return;
                Helena.Auras.ConsumeStack(Empowered, ctx.CurrentTime);
                ApplyBarrier(ctx);
            };
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (Helena.GetAbility<ShieldSlam>() is { } shieldSlam) Helena.CooldownOf(shieldSlam).ResetAll();
        Helena.Auras.Apply(Empowered, ctx.CurrentTime);
        ApplyVeteranOfWar(ctx);
    }
}
