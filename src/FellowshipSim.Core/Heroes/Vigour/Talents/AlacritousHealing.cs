namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class AlacritousHealing : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var heal = ((Vigour)hero).GreaterHeal;
        heal.CastTimeReduction = Tuned.CastedSingleTargetHealTalentReducedCastTimeReductionInSeconds;
        heal.CritChanceBonus += Tuned.CastedSingleTargetHealTalentIncreasedCritChance;
    }
}
