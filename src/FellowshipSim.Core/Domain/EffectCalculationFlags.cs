namespace FellowshipSim.Core.Domain;

/// <summary>
/// The flags of an effect's calculation preset (game data <c>DT_EffectCalculationPresets</c>) that
/// <see cref="SimulationContext.DealDamageTo"/> and the enemy actions read. A clear flag leaves its term out.
/// <see cref="EffectCalculationPresets"/> has the rows.
/// </summary>
[Flags]
public enum EffectCalculationFlags
{
    None = 0,
    /// <summary>The hit can miss (<c>CanMiss</c>).</summary>
    Miss = 1 << 0,
    /// <summary>The member can dodge the hit (<see cref="StatType.DodgeChance"/>, <c>CanBeDodged</c>).</summary>
    Dodge = 1 << 1,
    /// <summary>The member can parry the hit (<see cref="StatType.ParryChance"/>, <c>CanBeParried</c>).</summary>
    Parry = 1 << 2,
    /// <summary>The member can block the hit (<see cref="StatType.BlockChance"/>, <c>CanBeBlocked</c>).</summary>
    Block = 1 << 3,
    /// <summary>The hit can crit (<c>CanCrit</c>).</summary>
    Crit = 1 << 4,
    /// <summary>The member's <see cref="StatType.Armor"/> reduces the hit.</summary>
    Armor = 1 << 5,
    /// <summary>The member's <see cref="StatType.Avoidance"/> reduces the hit (<c>ApplyTargetAvoidance</c>).</summary>
    Avoidance = 1 << 6,
    /// <summary>The member's <see cref="StatType.AoeIncomingDamageMultiplier"/> multiplies the hit (<c>ApplyTargetAoeIncomingDamageMultiplier</c>).</summary>
    AoeMultiplier = 1 << 7,
    /// <summary>The source's difficulty multipliers apply to the hit (<c>ApplySourceDifficultyMultipliers</c>): the enemy's hit scales with <c>DifficultyLevel.Damage</c>. <see cref="SimulationContext.DealDamageTo"/> does not read it.</summary>
    DifficultyMultipliers = 1 << 8,
    /// <summary>The member's incoming damage multipliers apply to the hit (<c>ApplyTargetIncomingDamageHealingMultipliers</c>). <see cref="SimulationContext.DealDamageTo"/> applies them under every flag set.</summary>
    IncomingMultipliers = 1 << 9,
}
