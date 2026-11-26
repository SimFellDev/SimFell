namespace FellowshipSim.Core.APL.Debugging;

/// <summary>
/// A party member at a decision: its name, its role, whether it is the hero, its health in percent and missing health, the
/// sum of its absorbs, whether it is dead, and the auras on it.
/// </summary>
public sealed record AplMemberValue(
    string Name,
    Role Role,
    bool IsHero,
    double HealthPercent,
    double Deficit,
    double Absorb,
    bool Dead,
    IReadOnlyList<AplAuraValue> Buffs);
