namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class DeepRend : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) => ((Gunde)hero).Rend.TickRate = Constants.ReducedTickSpeedPeriodFrequencyIncrease;
}
