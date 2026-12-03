namespace FellowshipSim.Core.APL.Debugging;

public sealed record AplMemberValue(
    string Name,
    Role Role,
    bool IsHero,
    double HealthPercent,
    double Deficit,
    double Absorb,
    bool Dead,
    IReadOnlyList<AplAuraValue> Buffs);
