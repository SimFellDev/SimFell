using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class SkywardMunitions : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var reduction = SimTime.FromSeconds(Constants.ReductionInSeconds);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is not (CelestialShot or Multishot)) return;
            hero.ReduceCooldown<HighwindArrow>(reduction, now);
            hero.ReduceCooldown<HeartseekerBarrage>(reduction, now);
        };
    }
}
