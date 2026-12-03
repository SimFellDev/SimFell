using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class BloodyMess : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is Gunde gunde && gunde.GetAbility<GrimCarve>() is { } grimCarve) grimCarve.SpinCount += Constants.AdditionalTicksAmount;
    }
}
