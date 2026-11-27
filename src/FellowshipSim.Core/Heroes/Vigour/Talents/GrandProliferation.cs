namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 653: "While Runic Proliferation is active, your Soulbrand, Rune of Renewal, and Luminous Barrier is cast on up to 4
/// targets at 120% power, as long as you have 2 Radiant Runes to spend." Combat logs (1cAfr4DvZKzMqV76 fight 10 @ 25.355 and
/// @ 28.363): Rune of Renewal heals 4 members and Soulbrand brands 4 enemies under Runic Proliferation.
/// </summary>
public partial class GrandProliferation : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        vigour.RuneOfRenewal.GrandProliferation = true;
        vigour.LuminousBarrier.GrandProliferation = true;
        vigour.Soulbrand.GrandProliferation = true;
    }
}
