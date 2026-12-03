namespace FellowshipSim.Core.Engine;

public sealed record HealingReport(
    string Name,
    int Id,
    double Casts,
    double Heals,
    double Crits,
    double Amount,
    double Overheal,
    double HeroHeals,
    double HeroAmount,
    double HeroOverheal,
    double OtherHeals,
    double OtherAmount,
    double OtherOverheal,
    double AbsorbApplications,
    double AbsorbApplied,
    double Absorbed,
    double HeroAbsorbed = 0)
{
    public const string NoAbilityName = "Heal";
}
