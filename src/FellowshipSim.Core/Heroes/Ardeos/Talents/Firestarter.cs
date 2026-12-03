using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class Firestarter : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        ((Ardeos)hero).ForEveryDot(dot =>
        {
            dot.CritChanceBonus += Constants.IncreasedDotCritChanceCritChanceIncrease;
            dot.TicksCanCrit = true;
        });
    }
}
