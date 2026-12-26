using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class Pneuma : Talent
{
    public const double SpiritPoints = 1.0;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<CullingStrike>() is { } cullingStrike) cullingStrike.Struck += ctx => hero.GainResource(Hero.SpiritPoints, Tuned.SpiritPoints, ctx);
    }
}
