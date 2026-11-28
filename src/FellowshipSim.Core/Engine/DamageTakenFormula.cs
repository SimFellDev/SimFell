namespace FellowshipSim.Core.Engine;

/// <summary>
/// The game values and terms of a party member's damage-taken formula (<see cref="SimulationContext.DealDamageTo"/>). The
/// terms after the outcome multiply in the order of native function <c>0x145107A70</c>: armor, Avoidance,
/// <see cref="StatType.IncomingDamageMultiplier"/>, the school, <see cref="StatType.AoeIncomingDamageMultiplier"/> and block.
/// </summary>
public static class DamageTakenFormula
{
    /// <summary>
    /// Armor's scalar in the numerator: Blueprint <c>HeroItemStatCalculation.CalcDamageReductionFromArmorValue</c>, offset 166
    /// (<c>Multiply_DoubleDouble(ArmorValue, 0.00052)</c>).
    /// </summary>
    public const double ArmorScalar = 0.00052;

    /// <summary>
    /// Armor's scalar in the denominator: <c>CalcDamageReductionFromArmorValue</c>, offset 249
    /// (<c>Multiply_DoubleDouble(Abs(ArmorValue), 0.00048)</c>).
    /// </summary>
    public const double ArmorAbsScalar = 0.00048;

    /// <summary>
    /// The denominator's constant: curve row <c>Global.ArmorToDamageReductionMultiplier</c>, which
    /// <c>CalcDamageReductionFromArmorValue</c> reads at offset 0.
    /// </summary>
    public const double ArmorToDamageReductionMultiplier = 0.7;

    /// <summary>
    /// Armor's share of a block's flat reduction: curve row <c>Global.Block.ArmorToFlatDamageReductionScalar</c>, through
    /// <c>GEC_BlockDamageReductionFlat</c>.
    /// </summary>
    public const double BlockArmorToFlatDamageReductionScalar = 0.15;

    /// <summary>
    /// A member's <see cref="StatType.BlockDamageReductionMultiplier"/>: the attribute's base 1.0 (<c>CRBasicAttributeSet</c>
    /// constructor, binary 0x1450BB9F2) times the <c>Multiplicitive</c> modifier of <c>GE_HeroAttributesBase</c>,
    /// <c>GEC_BlockDamageReductionMultiplier</c>, curve row <c>Global.Block.IncomingDamageMultiplier</c> 0.8. The term reads it
    /// at native 0x145107C1D.
    /// </summary>
    public const double BlockDamageReductionMultiplier = 0.8;

    /// <summary>
    /// The chance of a miss on a preset with <see cref="EffectCalculationFlags.Miss"/>: the literal 0.05 at binary
    /// 0x148D2A9CC (driver 0x1450DD077), set to 0 without the flag (0x1450E312D). Combat logs: 115 misses of 2,210 auto
    /// attack hits on Meiko in 2NwV9b6jdhFnzXJk fight 2 (5.2%), 56 of 1,082 on Helena in 1p7AXmHfwV9CYMxR fight 30 (5.2%).
    /// </summary>
    public const double MissChance = 0.05;

    /// <summary>
    /// An enemy's crit chance where its creature has no row of its own: <c>CT_CharacterBaseAttributes</c>
    /// <c>Default.BasicAttributeSet.CritChance</c> (attribute initter 0x1450CEC10 reads the creature's row, then the
    /// <c>Default</c> row). No difficulty scales it. UNVERIFIED: the logs' crits on the tanks come also from hits from
    /// behind (+1.0 to the table's crit for an auto attack at a dot of −0.6428 or less, binary 0x1450E31F3), which the
    /// engine has no facing to model.
    /// </summary>
    public const double EnemyCritChance = 0.0;

    /// <summary>
    /// An enemy's crit multiplier where its creature has no row of its own: <c>CT_CharacterBaseAttributes</c>
    /// <c>Default.BasicAttributeSet.CritMultiplier</c>. A crit multiplies by it in the source formula (binary 0x1451079F1).
    /// UNVERIFIED.
    /// </summary>
    public const double EnemyCritMultiplier = 1.2;

    /// <summary>
    /// <see cref="StatType.DamageMitigationScale"/>'s base: the <c>CRAttributeSet</c> constructor stores 1.0 to its base and
    /// current value (binary 0x1450BBBB3, 0x1450BBBBD).
    /// </summary>
    public const double DamageMitigationScale = 1.0;

    /// <summary>The least a blocked hit deals: <c>max(..., 1)</c> in native function <c>0x145107A70</c>.</summary>
    public const double BlockMinimumDamage = 1.0;

    /// <summary>
    /// The factor on an absorb's consumption when its caster's absorb crit roll succeeds (<see cref="AbsorbCritChance"/>):
    /// <c>DefaultGame.ini [/Script/fellowship.CRCharacterBase] DefaultAbsorbDeductionCritScaler=0.5</c> (a Config field,
    /// CRCharacterBase +0xCF8, reflection record 0x148B4B2F0; the C++ default 1.0 at 0x1452E1FC9 is replaced by the ini). The
    /// factor multiplies the absorb's consumption scaler in the absorb loop (0x1450D90F0 returns it at 0x1450D937E,
    /// multiplied at 0x1450E4E5E).
    /// </summary>
    public const double AbsorbDeductionCritScaler = 0.5;

    /// <summary>
    /// The chance of an absorb's crit roll for a caster's crit chance <paramref name="critChance"/>: 2c / (1 + c), the caster's
    /// live CritChance (0x1450D9308), rolled once per absorb and hit (binary 0x1450D9351 to 0x1450D9369, cached per absorb by
    /// 0x1450D4AF0). An absorb of no hero's caster has no roll.
    /// </summary>
    public static double AbsorbCritChance(double critChance) => critChance <= 0 ? 0.0 : 2 * critChance / (1 + critChance);

    /// <summary>
    /// The multiplier of the hit times its Armor term: 1 − 0.00052·A / (0.7 + 0.00048·|A|), with A the Armor truncated (the
    /// Blueprint function's <c>ArmorValue</c> is an <c>IntProperty</c>).
    /// </summary>
    public static double ArmorMultiplier(double armor)
    {
        double a = Math.Truncate(armor);
        return 1.0 - ArmorScalar * a / (ArmorToDamageReductionMultiplier + ArmorAbsScalar * Math.Abs(a));
    }

    /// <summary>A blocked hit: max(amount × the block multiplier − Armor × 0.15, 1).</summary>
    public static double Blocked(double amount, double blockMultiplier, double armor) =>
        Math.Max(amount * blockMultiplier - armor * BlockArmorToFlatDamageReductionScalar, BlockMinimumDamage);

    /// <summary>A reduction attribute as a multiplier: clamp(1 − reduction, 0, 1) (Avoidance, the schools' damage reductions).</summary>
    public static double Reduction(double reduction) => Math.Clamp(1.0 - reduction, 0.0, 1.0);

    /// <summary>The flags of a school's pair of terms: its damage reduction and its incoming damage multiplier.</summary>
    public static EffectCalculationFlags SchoolFlags(DamageSchool school) => school == DamageSchool.Physical
        ? EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier
        : EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier;

    /// <summary>
    /// The flags a hit on a member with <see cref="PartyMember.TankShares"/> keeps: the incoming damage multipliers and both
    /// schools' pairs, so the hero's auras on the member act on the share.
    /// </summary>
    public const EffectCalculationFlags TankShareFlags = EffectCalculationFlags.IncomingMultipliers
        | EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier
        | EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier;
}
