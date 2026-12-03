using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class AstronomersHail : Legendary
{
    public override void Bind(Hero hero)
    {
        if (hero is not Elarion || hero.GetAbility<StarfallVolley>() is not { } starfall) return;
        starfall.MainTargetMultiplier *= Constants.IncreasedDurationAndExtensionMainTargetDamageBonusDamageScaler;
        starfall.ExtraDurationSeconds += Constants.IncreasedDurationAndExtensionDurationIncreaseInSeconds;
        if (hero.GetAbility<Multishot>() is { } multishot)
        {
            multishot.Cast += (ctx, _) => starfall.Extend(ctx, Constants.DurationExtensionPerUse);
        }
    }
}
