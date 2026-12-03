namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class RunicRevelations : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        double multiplier = Constants.RunesTalentIncreasedDurationDurationMultiplier;
        vigour.RuneOfRenewal.DurationMultiplier = multiplier;
        vigour.LuminousBarrier.DurationMultiplier = multiplier;
        vigour.Soulbrand.DurationMultiplier = multiplier;
    }
}
