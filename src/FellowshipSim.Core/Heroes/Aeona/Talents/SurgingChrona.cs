namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 612: "When you cast Fleeting Hour, you gain 30 Chrona." (<c>Constants.FullResourcesResourceIncrease</c>, an
/// Additive modifier of Resources, so no Chrona gain multiplier applies.) UNVERIFIED: no slice has the talent.
/// </summary>
public partial class SurgingChrona : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        aeona.FleetingHour.Cast += ctx => aeona.GainResource(Aeona.Chrona, Constants.FullResourcesResourceIncrease, ctx);
    }
}
