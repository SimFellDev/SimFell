using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 56: "Your Radiant Blast adds 3 seconds to the duration of all your active Rune of Renewal, Soulbrand, and Luminous
/// Barrier effects." Tuning <c>HotExtensionDurationIncrease</c> 3 of ability 109 and
/// <c>DotHotExtension.PeriodicEffectMaxDurationFactor</c> 1: an effect is at most its full duration. The engine extends the
/// runes, the brands and the barriers (<see cref="LuminousBarrier.Extend"/>).
///
/// The talent also gives Luminous Barrier's absorb ×1.25 (tuning <c>DotHotExtension.DoTHotCoefficientScaler</c> 1.25 of the
/// talent record). Combat logs: the one Vigour of the 24 slices without it, qrdKLXWa4yR81gHk fight 2, has 0.800 of the
/// engine's barrier with that ×1.25 on 325 of 325 applications, the first at 16.1 s; the 23 with it have 0.97 to 1.02. That
/// Vigour has Radiant Soul (talents 651, 656, 654, 393, 566, 179, 653). Radiant Soul's tooltip names "Luminous Barrier's
/// absorb", and its record's <c>changes</c> name no Luminous Barrier ability or effect.
/// </summary>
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
