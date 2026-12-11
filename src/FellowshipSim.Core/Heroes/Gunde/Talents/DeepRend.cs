namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class DeepRend : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var gunde = (Gunde)hero;
        gunde.Rend.TickRate = Constants.ReducedTickSpeedPeriodFrequencyIncrease;
        gunde.FeatherGroupChanceOnOneEnemy = Constants.IncreasedDropAmountDropChance;
        gunde.FeathersPerGroupOnOneEnemy = Constants.IncreasedDropAmountNewAmount;
    }
}
