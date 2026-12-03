namespace FellowshipSim.Core.Heroes.Aeona.Talents;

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
