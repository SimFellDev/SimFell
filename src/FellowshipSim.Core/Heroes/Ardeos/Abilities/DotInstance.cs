namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed class DotInstance
{
    internal DotInstance(DamageOverTime effect, EnemyTarget target, SimTime now)
    {
        Effect = effect;
        Target = target;
        AppliedAt = now;
        LastUpdate = now;
        LastTickAt = now;
    }

    public DamageOverTime Effect { get; }
    public EnemyTarget Target { get; }
    public SimTime AppliedAt { get; }
    public SimTime ExpiresAt { get; internal set; }
    public bool IsActive { get; internal set; } = true;

    public int Stacks { get; internal set; } = 1;

    public int Ticks { get; internal set; }

    public double TickAmount { get; internal set; }

    public double CinderScale { get; internal set; } = 1.0;

    internal double Progress;
    internal SimTime LastUpdate;
    internal SimTime LastTickAt;
    internal double Rate = 1.0;
    internal ScheduledEvent? Event;
    internal Action<SimulationContext>? TickAction, ExpireAction;

    public double FullDurationSeconds { get; internal set; }

    public double RemainingSeconds(SimTime now) => Math.Max(0.0, (ExpiresAt - now).TotalSeconds);
}
