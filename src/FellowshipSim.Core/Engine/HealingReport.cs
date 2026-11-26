namespace FellowshipSim.Core.Engine;

/// <summary>
/// One source of the hero's healing and absorbs over a sim's fights, by its ability's name and ID. Each value is a mean
/// per fight. <see cref="Casts"/> counts the casts of an ability of that name. <see cref="Heals"/>, <see cref="Amount"/>
/// and <see cref="Overheal"/> are over every member, and split into the heals on the hero (<c>Hero</c>) and on the other
/// members (<c>Other</c>). <see cref="AbsorbApplications"/> and <see cref="AbsorbApplied"/> are the source's absorbs on any
/// member and their amount, and <see cref="Absorbed"/> the amount of hits they took. A heal of no ability is the row
/// <see cref="NoAbilityName"/>, and an absorb of no ability the row <c>Effect</c> and its effect ID, with the effect's log ID.
/// </summary>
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
    double Absorbed)
{
    /// <summary>The row of the heals of no ability.</summary>
    public const string NoAbilityName = "Heal";
}
