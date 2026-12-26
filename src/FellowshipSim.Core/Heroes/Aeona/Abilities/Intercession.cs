namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class Intercession : AeonaAbility
{
    public Intercession(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
    }
}
