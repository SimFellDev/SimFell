namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public abstract class HelenaAbility : Ability
{
    protected HelenaAbility(Helena owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Helena Helena => (Helena)Owner;

    public List<(Type Target, double Seconds)> VeteranOfWarReductions { get; } = new();

    protected void ApplyVeteranOfWar(SimulationContext ctx) => Helena.VeteranOfWar(ctx, this);

    protected static IReadOnlyList<EnemyTarget> Enemies(SimulationContext ctx, EnemyTarget target) =>
        ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
}
