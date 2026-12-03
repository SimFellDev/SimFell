using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

public sealed class ExternalHealing
{
    public const double DefaultInterval = 0.171;

    public const double MarginFloorShare = 0.01;

    public const string RestoreLabel = "External healing";

    private readonly Action<SimulationContext> _restore;
    private ScheduledEvent? _due;

    public ExternalHealing(SimulationContext ctx, double intervalSeconds)
    {
        Member = ctx.HeroMember;
        IntervalSeconds = intervalSeconds;
        _restore = Restore;
        ctx.ExternalHealing = this;
        Member.DamageTaken += (member, _, _, c) =>
        {
            if (_due is { IsPending: true } || member.Health.IsDead || member.Health.Current >= member.Health.Max) return;
            _due = c.Schedule(SimTime.FromSeconds(IntervalSeconds), _restore, RestoreLabel);
        };
    }

    public PartyMember Member { get; }

    public double IntervalSeconds { get; }

    public SimTime? RestoreDue => _due is { IsPending: true } due ? due.Time : null;

    internal event Action<PartyMember, SimulationContext>? Died;

    internal event Action<PartyMember, SimulationContext>? Restored;

    internal void Death(SimulationContext ctx)
    {
        _due?.Cancel();
        _due = null;
        Died?.Invoke(Member, ctx);
    }

    private void Restore(SimulationContext ctx)
    {
        _due = null;
        Member.Health.Restore(Member.Health.Max - Member.Health.Current, ctx);
        Restored?.Invoke(Member, ctx);
    }
}
