namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 670: "The Healing caused by your Deferred Fate: Relay and Deferred Fate: Mass Relay is increased by 10%." Every
/// relay heal times <c>Constants.TalentIncreasedDamageToHealingHealMultiplier</c>. Combat logs: the relay heals are 1.100 of
/// their damage in HgamNcX24tJ3qVQA fight 21 and PFtrX9RZJxmv1QfT fight 2, the two slices with the talent, and 1.000 in the
/// four without it.
/// </summary>
public partial class VestigeOfEternity : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Aeona)hero).RelayHealMultipliers.Add(_ => Constants.TalentIncreasedDamageToHealingHealMultiplier);
}
