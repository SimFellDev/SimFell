using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class IronSentinel : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is Helena && hero.GetAbility<HoldTheLine>() is { } holdTheLine) holdTheLine.UseChargesWithHaste(Constants.ChargesNumCharges);
    }
}
