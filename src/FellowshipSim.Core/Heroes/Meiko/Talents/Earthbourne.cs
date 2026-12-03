using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class Earthbourne : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<ShatterEarth>() is not { } shatterEarth || hero.GetAbility<TwinSoulsBulwark>() is not { } bulwark) return;
        shatterEarth.Slammed += (ctx, _) => hero.ReduceCooldown(bulwark.Name,
            SimTime.FromSeconds(TwinSoulsBulwark.AbilityCooldown * Constants.CooldownReductionInPercentage), ctx.CurrentTime);
    }
}
