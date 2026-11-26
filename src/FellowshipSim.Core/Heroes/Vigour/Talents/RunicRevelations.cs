namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 71: "Your Soulbrand, Rune of Renewal & Luminous Barrier have 25% increased duration." Tuning
/// <c>Runes.Talent.IncreasedDuration.DurationMultiplier</c> 1.25.
/// </summary>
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
