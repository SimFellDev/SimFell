using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class VanguardsAdvance : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Helena || hero.GetAbility<Charge>() is not { } charge || hero.GetAbility<Shockwave>() is not { } shockwave) return;
        charge.Impact += (ctx, target) => shockwave.Explode(ctx, target);
    }
}
