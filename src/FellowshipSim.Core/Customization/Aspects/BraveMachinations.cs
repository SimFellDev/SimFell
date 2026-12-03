namespace FellowshipSim.Core.Customization.Aspects;

public partial class BraveMachinations : Aspect
{

    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        if (hero.WeaponAbility is not { } weapon) return;
        weapon.CritChanceBonus += ForRank(Constants.BuffAddedWeaponCritChanceByRank);
        double reduction = ForRank(Constants.CooldownReductionPerWeaponCritByRank);
        bool armed = false;
        SimulationContext? fight = null;
        hero.OnCastResolving += cast =>
        {
            if (fight != cast.SimContext)
            {
                fight = cast.SimContext;
                armed = false;
            }
            if (cast.Ability == weapon) armed = true;
        };
        weapon.Hit += (in hit) =>
        {
            if (fight != hit.SimContext)
            {
                fight = hit.SimContext;
                armed = false;
            }
            if (!hit.IsCrit || !armed) return;
            armed = false;
            hero.ReduceCooldown(weapon.Name, SimTime.FromSeconds(reduction * weapon.Cooldown.TotalSeconds), hit.Timestamp);
        };
    }
}
