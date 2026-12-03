using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class KillingInTheName : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<CullingStrike>() is { } cullingStrike) cullingStrike.CritChanceBonus += Constants.LowHealthSingleTargetResourceDamageTalentAddedCritChance;
    }
}
