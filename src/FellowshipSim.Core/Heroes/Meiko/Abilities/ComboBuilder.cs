namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public abstract class ComboBuilder : MeikoAbility
{
    protected ComboBuilder(Meiko owner, int id, string name, Technique technique)
        : base(owner, id, name, AbilityCategory.Basic)
    {
        Technique = technique;
    }

    public Technique Technique { get; }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Strike(ctx, target);
        Meiko.AddBuilder(Technique, ctx);
    }

    protected abstract void Strike(SimulationContext ctx, EnemyTarget target);
}
