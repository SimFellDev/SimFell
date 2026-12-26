using FellowshipSim.Core.Heroes.Sylvie;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class UnrelentingThicket : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Sylvie sylvie) return;
        sylvie.IronleafWard.WithCharges(Tuned.MaxCharges);
        sylvie.IronleafWard.Warded += (ctx, _) =>
        {
            for (var i = 0; i < Tuned.NumberTurretsSpawned; i++) sylvie.PricklyVine.Spawn(ctx, hero.CurrentTarget);
        };
    }
}
