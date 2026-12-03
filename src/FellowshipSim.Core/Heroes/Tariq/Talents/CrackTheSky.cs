namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class CrackTheSky : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is Tariq tariq) tariq.LightningCritChance += Constants.TalentPassiveLightningCritChanceIncrease;
    }
}
