namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class SpiritPalm : ComboBuilder
{
    public SpiritPalm(Meiko owner) : base(owner, AbilityId, AbilityName, Technique.Palm)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.AgilityCoefficient;
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target) => DealDamage(ctx, target);
}
