namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1969: "You step into the flow of time itself, and it quickens at your touch, granting you +50% Cooldown
/// Acceleration for 15 seconds. The cooldown of Fleeting Hour does not count down until its active duration ends. Can be used
/// during Global Cooldown and while casting or channeling." 20 s cooldown, 79 Mana. The buff is effect 2744 (CooldownRecovery
/// Multiplicitive <c>Constants.AdditionalCooldownRecovery</c>); the cooldown starts as the buff ends. Combat logs
/// (PFtrX9RZJxmv1QfT fight 2): 42 casts and 42 applications of 1002744 in 1428 s.
/// </summary>
public partial class FleetingHour : AeonaAbility
{
    public const int BuffEffectId = 2744;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, Constants.AdditionalCooldownRecovery));

    /// <summary>Raised as a cast resolves (Surging Chrona, Edge of Ruin).</summary>
    public event Action<SimulationContext>? Cast;

    private int _cast;

    public FleetingHour(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        IgnoresGcd = true;
    }

    public bool IsActive(SimTime now) => Owner.Auras.HasAura(Buff, now);

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (IsActive(ctx.CurrentTime))
        {
            reason = explain ? $"{Name} is active" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        var applied = Owner.Auras.Apply(Buff, ctx.CurrentTime);
        int cast = ++_cast;
        WatchEnd(ctx, cast, applied.ExpiresAt);
        Cast?.Invoke(ctx);
    }

    /// <summary>Adds <paramref name="seconds"/> to the active buff (Temporal Shift).</summary>
    public void Extend(SimulationContext ctx, double seconds)
    {
        if (!IsActive(ctx.CurrentTime)) return;
        Owner.Auras.Extend(Buff, SimTime.FromSeconds(seconds));
    }

    // The cooldown starts as the buff ends. An extension moves the end.
    private void WatchEnd(SimulationContext ctx, int cast, SimTime end)
    {
        ctx.ScheduleAt(end, c =>
        {
            if (cast != _cast) return;
            if (Owner.Auras.Get(Buff, c.CurrentTime) is { } still)
            {
                WatchEnd(c, cast, still.ExpiresAt);
                return;
            }
            TriggerCooldown(c);
        }, AbilityName);
    }

    public void ResetState() => _cast = 0;
}
