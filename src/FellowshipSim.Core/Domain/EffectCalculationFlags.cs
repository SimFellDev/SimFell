namespace FellowshipSim.Core.Domain;

[Flags]
public enum EffectCalculationFlags
{
    None = 0,
    Miss = 1 << 0,
    Dodge = 1 << 1,
    Parry = 1 << 2,
    Block = 1 << 3,
    Crit = 1 << 4,
    Armor = 1 << 5,
    Avoidance = 1 << 6,
    AoeMultiplier = 1 << 7,
    DifficultyMultipliers = 1 << 8,
    IncomingMultipliers = 1 << 9,
    PhysicalDamageReduction = 1 << 10,
    PhysicalIncomingDamageMultiplier = 1 << 11,
    MagicDamageReduction = 1 << 12,
    MagicalIncomingDamageMultiplier = 1 << 13,
}
