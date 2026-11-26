namespace FellowshipSim.Core.Heroes.Helena.Abilities;

/// <summary>
/// Ability 975: "Instantly resets the cooldown of your Shield Slam ability and causes your next Shield Slam within 12 seconds
/// to be Empowered. Empowered Shield Slam: Your next Shield Slam applies a barrier on you, absorbing up to 1743% of Strength
/// damage taken for 8 seconds. Can be used during Global Cooldown. VETERAN OF WAR: Hold the Line reduces the cooldown of
/// your Shield Slam, Shield Throw, Shields Up, and Shockwave abilities by 10 seconds." Cooldown 30s. Empowered Shield Slam
/// is effect 2435 (up to 2 stacks) and its barrier effect 2229.
/// </summary>
public partial class HoldTheLine : HelenaAbility
{
    public const double ReductionSeconds = 10.0;
    public const int EmpoweredEffectId = 2435;
    public const double EmpoweredSeconds = 12.0;
    public const int EmpoweredMaxStacks = 2;
    public const int BarrierEffectId = 2229;

    /// <summary>Empowered Shield Slam: the next Shield Slam applies <see cref="Barrier"/>.</summary>
    public static readonly AuraDef Empowered = AuraDef.Effect("Empowered Shield Slam", EmpoweredEffectId, EmpoweredSeconds, EmpoweredMaxStacks);

    /// <summary>
    /// The barrier's seconds: tuning <c>AbsorbProc.Duration</c> 12 of ability 977 (the tooltip says 8). Combat logs: the
    /// barrier's <c>applybuff</c> has <c>duration</c> 12000 in Prvc4XmbdHBaVRKy fight 12 and xkGbdm8aNDwTcgjF fight 2.
    /// </summary>
    public const double BarrierSeconds = ShieldSlam.Constants.AbsorbProcDuration;

    /// <summary>The barrier's absorb over Strength: tuning <c>AbsorbProc.StrCoefficient</c> 17.43 of ability 977.</summary>
    public const double BarrierStrengthCoefficient = ShieldSlam.Constants.AbsorbProcStrCoefficient;

    /// <summary>The barrier an Empowered Shield Slam applies on Helena, beside its absorb.</summary>
    public static readonly AuraDef Barrier = AuraDef.Effect("Empowered Shield Slam: Barrier", BarrierEffectId, BarrierSeconds);

    /// <summary>The share of a hit's part the barrier loses (Unscarred Soul: 0.8); 1 by default.</summary>
    public double BarrierConsumptionScaler { get; set; } = 1.0;

    private Ability? _barrierSource;

    /// <summary>The last barrier's absorb; the barrier ends with its absorb (<see cref="Absorb.IsActive"/>).</summary>
    public Absorb? BarrierAbsorb { get; private set; }

    /// <summary>
    /// Whether the barrier is up: in a sim while its absorb has an amount left, in a replay while the log's aura is up.
    /// </summary>
    public bool BarrierUp(SimTime now) => Helena.Auras.HasAura(Barrier, now) && (Helena.FollowsLog || BarrierAbsorb?.IsActive(now) == true);

    /// <summary>
    /// The barrier's absorb on Helena: 17.43 × Strength × (1 + Expertise) (<see cref="Ability.BaseHeal"/>'s caster terms
    /// with no HealScale; WP05's absorb amount, native <c>CrAddOnAbsorbValue</c> 0x14521BE40), for <see cref="BarrierSeconds"/>.
    /// </summary>
    public Absorb? ApplyBarrier(SimulationContext ctx)
    {
        var source = _barrierSource ??= new BarrierAbility(Helena);
        var now = ctx.CurrentTime;
        double amount = BarrierStrengthCoefficient * Helena.PrimaryAttribute(now) * (1.0 + Helena.Expertise(now));
        Helena.Auras.Apply(Barrier, now);
        return BarrierAbsorb = ctx.ApplyAbsorb(ctx.HeroMember, Helena, BarrierEffectId, amount, BarrierSeconds, BarrierConsumptionScaler, source);
    }

    /// <summary>The barrier's source: effect 2229's log ID and name.</summary>
    private sealed class BarrierAbility(Helena owner) : Ability(owner, LogIds.Effect(BarrierEffectId), Barrier.Name)
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    public HoldTheLine(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        VeteranOfWarReductions.Add((typeof(ShieldSlam), ReductionSeconds));
        VeteranOfWarReductions.Add((typeof(ShieldThrow), ReductionSeconds));
        VeteranOfWarReductions.Add((typeof(ShieldsUp), ReductionSeconds));
        VeteranOfWarReductions.Add((typeof(Shockwave), ReductionSeconds));
    }

    /// <summary>Iron Sentinel: 2 charges, each recharging with Haste.</summary>
    public void UseChargesWithHaste(int charges) => SetCooldown(AbilityCooldown, charges, scalesWithHaste: true);

    public override void Connect()
    {
        // The next Shield Slam uses up a stack of Empowered Shield Slam and applies the barrier.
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
