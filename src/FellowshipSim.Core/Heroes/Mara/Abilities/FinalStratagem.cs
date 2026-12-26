namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class FinalStratagem : MaraAbility
{
    public FinalStratagem(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Mara.HasMacabreStratagem)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} is replaced by Macabre Stratagem" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Mara;
        TriggerCooldown(ctx);
        hero.GainEnergy(hero.Tuned.HeroMaxResources, ctx);
        hero.GainComboPoints(hero.Tuned.HeroMaxResourcesSecond, ctx);
        foreach (var ability in hero.Abilities)
        {
            if (ability == this || ability.Category is AbilityCategory.Spirit or AbilityCategory.Weapon || ability is Attack) continue;
            hero.FindCooldown(ability)?.ResetAll();
        }
    }
}
