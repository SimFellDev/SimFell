using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class LeftHandPath : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<FaceBreaker>() is { } faceBreaker) faceBreaker.CritChanceBonus += Constants.IncreasedCritChanceIncrease;
    }
}
