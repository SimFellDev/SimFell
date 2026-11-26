using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// The healing a tank's health gets from outside the hero in a sim of a hero with role <see cref="Role.Tank"/> and
/// <see cref="FightOptions.IncomingDamage"/> (<see cref="SimulationContext.ExternalHealing"/>). A hit leaving the hero under
/// full health with no restore due makes one due <see cref="IntervalSeconds"/> later, and the restore gives the hero full
/// health: an event of the fight with no caster, no roll and no aura. A hit of more than the hero's health is a death of
/// the fight's count (<see cref="Health.Lose"/>): the hero's health is full again at once, the restore due is gone, and the
/// hero's auras, cooldowns and resources stay.
/// </summary>
public sealed class ExternalHealing
{
    /// <summary>
    /// The seconds from a hit to its restore with no <c>external_healing_interval</c> line. Combat logs
    /// (<c>tools/measure-external-healing-interval.cs</c>): the median seconds from a hit on the tank with a health loss
    /// (max(<c>amount</c> − <c>absorbed</c>, 0)) above 0 to the next heal on it from another player with <c>amount</c> above
    /// 0 is 0.171 s over the 3,636 such hits of six tank slices: Helena's 1p7AXmHfwV9CYMxR fight 30 (0.371 s) and
    /// 8vb2pTAhFQRcktaD fight 2 (0.100 s), Meiko's 2NwV9b6jdhFnzXJk fight 2 (0.401 s) and 3M2vWr8taxVfTQFY fight 53
    /// (0.137 s), Xavian's 1cAfr4DvZKzMqV76 fight 10 (0.417 s) and 3ZFzwxmn4JaYqR12 fight 1 (0.232 s).
    /// </summary>
    public const double DefaultInterval = 0.171;

    /// <summary>
    /// The share of the hero's unmitigated damage taken a second below which <c>target_error</c>'s margin does not divide:
    /// the margin of external healing required is over the larger of its mean and this share of
    /// <see cref="MonteCarloResult.MeanUnmitigatedDtps"/>, so a run with a mean of 0 ends at its margin.
    /// </summary>
    public const double MarginFloorShare = 0.01;

    /// <summary>The label of the restore's event in the queue.</summary>
    public const string RestoreLabel = "External healing";

    private readonly Action<SimulationContext> _restore;
    private ScheduledEvent? _due;

    /// <summary>
    /// The rule of <paramref name="ctx"/>'s fight, on its <see cref="SimulationContext.HeroMember"/>, with restores
    /// <paramref name="intervalSeconds"/> after their hits.
    /// </summary>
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

    /// <summary>The hero's member.</summary>
    public PartyMember Member { get; }

    /// <summary>The seconds from a hit to its restore (the setting <c>external_healing_interval</c>).</summary>
    public double IntervalSeconds { get; }

    /// <summary>The time of the restore due; null for none.</summary>
    public SimTime? RestoreDue => _due is { IsPending: true } due ? due.Time : null;

    /// <summary>Raised at a death of the rule, with the hero's health full again, before the killing hit's <see cref="PartyMember.DamageTaken"/>.</summary>
    internal event Action<PartyMember, SimulationContext>? Died;

    /// <summary>Raised as a restore has given the hero full health.</summary>
    internal event Action<PartyMember, SimulationContext>? Restored;

    /// <summary>A death of the rule (<see cref="Health.Lose"/>): the restore due is gone.</summary>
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
