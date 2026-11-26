using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 56: "Your Radiant Blast adds 3 seconds to the duration of all your active Rune of Renewal, Soulbrand, and Luminous
/// Barrier effects." Tuning <c>HotExtensionDurationIncrease</c> 3 of ability 109 and
/// <c>DotHotExtension.PeriodicEffectMaxDurationFactor</c> 1: an effect is at most its full duration. The engine extends the
/// runes and the brands; an absorb's end does not move. UNVERIFIED: Luminous Barrier's extension.
/// </summary>
public partial class EnlightenedSoul : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        double seconds = RadiantBlast.Constants.HotExtensionDurationIncrease;
        vigour.RadiantBlast.Blasted += ctx =>
        {
            vigour.RuneOfRenewal.Extend(ctx, seconds);
            vigour.Soulbrand.Extend(ctx, seconds);
        };
    }
}
