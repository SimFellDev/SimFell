using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class FrenziedReign : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var reign = hero.GetAbility<ReignInBlood>();
        if (reign != null) reign.ShareBonus += Constants.ExtraDotDamageBuffTalentAddedBonusAddedTransfer;
    }
}
