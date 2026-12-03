using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class RepeatingStars : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<Multishot>() is not { } multishot) return;
        multishot.Cast += (ctx, empowered) =>
            hero.ReduceCooldown<StarfallVolley>(SimTime.FromSeconds(empowered ? Constants.CooldownReductionEmpoweredCooldownReductionInSeconds : Constants.CooldownReductionInSeconds), ctx.CurrentTime);
    }
}
