namespace FellowshipSim.Core.Domain;

/// <summary>
/// The flags of the enemies' physical calculation presets: game data <c>DT_EffectCalculationPresets</c>, the rows of the
/// same names. WP04's generated table of this name, from the export's <c>effectCalculationPresets</c>, replaces this class.
/// </summary>
public static class EffectCalculationPresets
{
    /// <summary>An enemy's auto attack: miss, dodge, parry, block, crit and armor.</summary>
    public const EffectCalculationFlags EnemyPhysicalAutoAttack = EffectCalculationFlags.Miss | EffectCalculationFlags.Dodge
        | EffectCalculationFlags.Parry | EffectCalculationFlags.Block | EffectCalculationFlags.Crit | EffectCalculationFlags.Armor;

    /// <summary>An enemy's physical hit on its target: block and armor.</summary>
    public const EffectCalculationFlags EnemyPhysicalDirect = EffectCalculationFlags.Block | EffectCalculationFlags.Armor;

    /// <summary>An enemy's physical hit in an area: armor, Avoidance and the AoE multiplier.</summary>
    public const EffectCalculationFlags EnemyPhysicalArea = EffectCalculationFlags.Armor | EffectCalculationFlags.Avoidance
        | EffectCalculationFlags.AoeMultiplier;

    /// <summary>An enemy's physical periodic damage: no flag.</summary>
    public const EffectCalculationFlags EnemyPhysicalOT = EffectCalculationFlags.None;
}
