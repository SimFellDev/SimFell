using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class SkandisDecree : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is Rime rime && rime.GetAbility<BurstingIce>() is { } burstingIce) burstingIce.BonusDurationSeconds += Constants.IncreasedDurationDurationInSeconds;
    }
}
