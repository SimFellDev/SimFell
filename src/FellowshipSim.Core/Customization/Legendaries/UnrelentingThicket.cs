using FellowshipSim.Core.Heroes.Sylvie;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class UnrelentingThicket : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Sylvie sylvie) return;
        sylvie.IronleafWard.WithCharges(Constants.MaxCharges);
        sylvie.IronleafWard.Warded += (ctx, _) =>
        {
            for (int i = 0; i < Constants.NumberTurretsSpawned; i++) sylvie.PricklyVine.Spawn(ctx, hero.CurrentTarget);
        };
    }
}
