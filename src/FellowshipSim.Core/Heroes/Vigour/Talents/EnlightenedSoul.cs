using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class EnlightenedSoul : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        vigour.LuminousBarrier.PowerMultipliers.Add(_ => Constants.DotHotExtensionDoTHotCoefficientScaler);
        double seconds = RadiantBlast.Constants.HotExtensionDurationIncrease;
        vigour.RadiantBlast.Blasted += ctx =>
        {
            vigour.RuneOfRenewal.Extend(ctx, seconds);
            vigour.Soulbrand.Extend(ctx, seconds);
            vigour.LuminousBarrier.Extend(ctx, seconds);
        };
    }
}
