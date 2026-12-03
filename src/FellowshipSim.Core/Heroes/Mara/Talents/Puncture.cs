using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class Puncture : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var widowsBite = hero.GetAbility<WidowsBite>();
        if (widowsBite != null) widowsBite.CritChanceBonus += Constants.IncreasedCritChanceAdditionalCritChance;
    }
}
