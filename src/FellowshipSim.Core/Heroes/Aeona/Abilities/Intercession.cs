namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1814: "Instantly Silence all enemies in the target area for 7 seconds." 200 s cooldown, 98 Mana. The cast spends
/// its Mana and sets its cooldown.
/// </summary>
public partial class Intercession : AeonaAbility
{
    public Intercession(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
    }
}
