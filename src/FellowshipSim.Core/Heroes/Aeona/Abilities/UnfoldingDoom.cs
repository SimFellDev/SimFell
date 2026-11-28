namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1890: "Deliver a heavy strike of temporal energy to the target, dealing (360% of Intellect) magic damage. Unfolding
/// Doom tears at the threads of their destiny, increasing all damage you deal to them by 20% for 20 seconds. DEFERRED FATE:
/// RELAY ... Generates 20 Chrona. Critical Strike chance to generate 30 Chrona." Cast 2 s (hasted), 45 s cooldown, 94 Mana.
/// The debuff is effect 2624 (IncomingDamageMultiplier x1.2, tuning <c>IncomingDamageMultiplier</c>), and Aeona's hits on
/// an enemy with it deal 1.2 times the damage. Combat logs (PFtrX9RZJxmv1QfT fight 2 @ 21.314, 60.732): the debuff comes with
/// the hit, so a first cast's hit has no part of it (amount 1959, unmitigated 1959) and a refreshing cast's has (4591 of
/// 3826, 1.200).
/// </summary>
public partial class UnfoldingDoom : AeonaAbility
{
    /// <summary>Game data: effect 2624, the debuff.</summary>
    public const int DebuffEffectId = 2624;

    /// <summary>Game data: effect 2624's modifier, IncomingDamageMultiplier Multiplicitive 1.2.</summary>
    public const double DamageTakenMultiplier = 1.2;

    /// <summary>Game data: effect 2624's <c>Duration</c>, 20 s.</summary>
    public const double DebuffSeconds = 20.0;

    public static readonly AuraDef Debuff = AuraDef.Effect(AbilityName, DebuffEffectId, DebuffSeconds);

    /// <summary>The debuff's duration now (Chrono Trigger: 15 s).</summary>
    public double DebuffDurationSeconds { get; set; } = DebuffSeconds;

    /// <summary>Raised as a cast resolves (Continuum Shift).</summary>
    public event Action<SimulationContext>? Cast;

    /// <summary>Raised as the debuff goes on an enemy (Hastening Doom).</summary>
    public event Action<SimulationContext, EnemyTarget>? Doomed;

    public UnfoldingDoom(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        Dealt += (ctx, target, dealt, crit) =>
        {
            GainChrona(ctx, crit, Constants.ResourceGain, Constants.ResourceGainCrit, target);
            Aeona.Relay(ctx, this, dealt);
            target.Auras.Apply(Debuff.WithDuration(DebuffDurationSeconds), ctx.CurrentTime);
            Doomed?.Invoke(ctx, target);
        };
        owner.TargetDamageMultipliers.Add((enemy, now) => enemy.Auras.HasAura(Debuff, now) ? DamageTakenMultiplier : 1.0);
    }

    /// <summary>Sets the cooldown to <paramref name="multiplier"/> of the record's (Chrono Trigger).</summary>
    public void ScaleCooldown(double multiplier) => SetCooldown(AbilityCooldown * multiplier);

    /// <summary>True while any enemy in combat has the debuff.</summary>
    public bool IsActive(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        foreach (var enemy in ctx.ActiveEnemies)
        {
            if (enemy.Auras.HasAura(Debuff, now)) return true;
        }
        return false;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
        Cast?.Invoke(ctx);
        if (target is { IsSleeping: false }) DealReported(ctx, target);
    }
}
