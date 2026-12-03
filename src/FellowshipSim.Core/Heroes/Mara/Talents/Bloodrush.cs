namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class Bloodrush : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Mara)hero).Hemorrhage.AbilityPeriodMultipliers.Add(1.0 / Constants.IncreasedTickRateWhileSingleTickRateIncrease);
}
