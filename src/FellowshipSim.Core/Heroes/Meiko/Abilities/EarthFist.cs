namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class EarthFist : ComboBuilder
{
    public EarthFist(Meiko owner) : base(owner, AbilityId, AbilityName, Technique.Fist)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().AgilityCoefficient;
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target) => DealDamage(ctx, target);
}
