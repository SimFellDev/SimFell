using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Customization.CommonAbilities;

public abstract class RelicPower : Ability
{
    protected RelicPower(Hero owner, int id, string name, double cooldownSeconds) : base(owner, id, name, AbilityCategory.Relic)
    {
        SetCooldown(cooldownSeconds);
        IgnoresCooldownRecovery = true;
    }

    public override void TriggerCooldown(SimulationContext ctx, double cooldownMultiplier = 1.0)
    {
        double gemReduction = Owner.Gems.OfType<Diamond>().FirstOrDefault()?.NodeInSlot(5)?.Value("CooldownReduction") ?? 0.0;
        Owner.CooldownOf(this).Spend(ctx.CurrentTime, Cooldown.TotalSeconds * cooldownMultiplier * (1.0 - gemReduction));
    }
}
