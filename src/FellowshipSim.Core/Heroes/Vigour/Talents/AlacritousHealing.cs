namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 59: "Your Greater Heal has 0.5 seconds reduced cast time and 20% increased Critical Strike chance." Tuning
/// <c>ReducedCastTime.ReductionInSeconds</c> 0.5 and <c>IncreasedCritChance</c> 0.2. UNVERIFIED: no Vigour slice of the patch
/// casts Greater Heal.
/// </summary>
public partial class AlacritousHealing : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var heal = ((Vigour)hero).GreaterHeal;
        heal.CastTimeReduction = Constants.CastedSingleTargetHealTalentReducedCastTimeReductionInSeconds;
        heal.CritChanceBonus += Constants.CastedSingleTargetHealTalentIncreasedCritChance;
    }
}
