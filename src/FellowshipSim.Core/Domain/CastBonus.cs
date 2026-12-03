namespace FellowshipSim.Core.Domain;

public sealed class CastBonus(Ability ability, EnemyTarget? target, SimTime time, object? source, SimulationContext? ctx = null)
{
    public Ability Ability { get; } = ability;
    public EnemyTarget? Target { get; } = target;

    public PartyMember? Member { get; init; }
    public SimTime Time { get; } = time;

    public SimulationContext? SimContext { get; } = ctx;

    public object? Source { get; } = source;

    public double CritChance { get; set; }

    public double DamageMultiplier { get; set; } = 1.0;

    public double DelayReductionSeconds { get; set; }
}
