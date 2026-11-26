using FellowshipSim.Core.Heroes.Sylvie;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 609: "Your Ironleaf Ward spawns 4 Prickly Vines near you. Your Ironleaf Ward has 2 charges and gains
/// Cooldown Acceleration equal to your Haste." Game data: 4 vines (<c>NumberTurretsSpawned</c>) at each Ironleaf Ward commit,
/// each the 27 s vine of the ability (monitor ubergraph 428).
/// </summary>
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
