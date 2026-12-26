namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class FleetingHour : AeonaAbility
{
    public const int BuffEffectId = 2744;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, t.Of<Tuning>().AdditionalCooldownRecovery)));

    public event Action<SimulationContext>? Cast;

    private int _cast;

    public FleetingHour(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        IgnoresGcd = true;
    }

    public bool IsActive(SimTime now) => Owner.Auras.HasAura(Buff, now);

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (IsActive(ctx.CurrentTime))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} is active" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        var applied = Owner.Auras.Apply(Buff, ctx.CurrentTime);
        var cast = ++_cast;
        if (applied.ExpiresAt > ctx.CurrentTime) WatchEnd(ctx, cast, applied.ExpiresAt);
        else TriggerCooldown(ctx);
        Cast?.Invoke(ctx);
    }

    public void Extend(SimulationContext ctx, double seconds)
    {
        if (!IsActive(ctx.CurrentTime)) return;
        Owner.Auras.Extend(Buff, SimTime.FromSeconds(seconds));
    }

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
