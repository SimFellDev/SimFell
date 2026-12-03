namespace FellowshipSim.Core.Heroes.Vigour.Talents;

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
