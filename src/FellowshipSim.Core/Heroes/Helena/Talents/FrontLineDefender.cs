namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class FrontLineDefender : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is Helena helena) helena.ToughnessReductionBonus += Constants.IncreasedDamageReductionDamageReductionIncreasePerLevel;
    }
}
