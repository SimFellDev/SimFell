using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>A logged hit's school and preset: its creature hit's (WP04), or the log's rule for an ID of no creature hit.</summary>
public class IncomingHitTermsTests
{
    [Fact]
    public void A_Creature_Ability_Takes_Its_Hits_School_And_Preset_And_Another_ID_The_Logs_Rule()
    {
        // Ravenous Brood's Attack (2196), a slot of creature 334: its first hit's preset and school.
        var attack = IncomingHitTerms.CreatureHitOf(2196);
        Assert.NotNull(attack);
        Assert.Equal((attack!.School ?? DamageSchool.Physical, attack.TargetFlags), IncomingHitTerms.Of(attack));
        Assert.Equal(attack.Preset!.Flags, attack.TargetFlags);
        // Sanguine Claws (log ID 1003047): the hit of effect 3047.
        Assert.Equal(3047, IncomingHitTerms.CreatureHitOf(1003047)!.EffectId);

        var unknown = new LogHitTaken { AbilityId = 999901, AbilityType = IncomingHitTerms.MagicAbilityType, HitType = 1 };
        var known = new LogHitTaken { AbilityId = 2196, AbilityType = 1, HitType = 1 };
        int fallbacks = 0;
        var terms = IncomingHitTerms.For([unknown, known], _ => fallbacks++);
        Assert.Equal((DamageSchool.Magic, EffectCalculationFlags.IncomingMultipliers | EffectCalculationFlags.MagicDamageReduction
            | EffectCalculationFlags.MagicalIncomingDamageMultiplier), terms(unknown));
        Assert.Equal(IncomingHitTerms.Of(attack), terms(known));
        Assert.Equal(1, fallbacks);
    }

    /// <summary>
    /// Thorns (2212) is Physical with EnemyPhysicalDirect's flags (Block, Armor, the difficulty and incoming multipliers; no
    /// avoidance, no AoE multiplier), whatever its log type, and is no fallback.
    /// </summary>
    [Fact]
    public void Thorns_Takes_The_Reflect_Damage_Effects_Preset()
    {
        var thorns = new LogHitTaken { AbilityId = IncomingHitTerms.ThornsAbilityId, AbilityType = 1, HitType = 1 };
        int fallbacks = 0;
        var terms = IncomingHitTerms.For([thorns], _ => fallbacks++);
        Assert.Equal(2212, IncomingHitTerms.ThornsAbilityId);
        Assert.Equal((DamageSchool.Physical, EffectCalculationFlags.Block | EffectCalculationFlags.Armor
            | EffectCalculationFlags.DifficultyMultipliers | EffectCalculationFlags.IncomingMultipliers
            | EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier), terms(thorns));
        Assert.Equal(0, fallbacks);
    }

    /// <summary>
    /// Arcane Volley (ability 749): a hit logged under 749 is the direct hit, effect 909 of preset EnemyMagicalArea (Avoidance
    /// and the area multiplier), as the DoT (effect 908, EnemyMagicalOT) logs under 1000908. Exsanguinating Strike (2111) is
    /// effect 2911 (EnemyPhysicalDirect), not Final Blow (FlatTrue, logged under 1002909). Judgement (2125) keeps its first
    /// hit, 2942.
    /// </summary>
    [Fact]
    public void A_Logged_Ability_ID_Is_The_Hit_That_Logs_Under_No_ID_Of_Its_Own()
    {
        Assert.Equal(909, IncomingHitTerms.CreatureHitOf(749)!.EffectId);
        Assert.Equal("EnemyMagicalArea", IncomingHitTerms.CreatureHitOf(749)!.CalculationPreset);
        Assert.Equal(908, IncomingHitTerms.CreatureHitOf(1000908)!.EffectId);
        Assert.Equal(2911, IncomingHitTerms.CreatureHitOf(2111, new HashSet<int> { 2111, 1002909 })!.EffectId);
        Assert.Equal(2911, IncomingHitTerms.CreatureHitOf(2111)!.EffectId);
        Assert.Equal(2909, IncomingHitTerms.CreatureHitOf(1002909)!.EffectId);
        Assert.Equal(2942, IncomingHitTerms.CreatureHitOf(2125)!.EffectId);
        var (school, flags) = IncomingHitTerms.Of(IncomingHitTerms.CreatureHitOf(749)!);
        Assert.Equal(DamageSchool.Magic, school);
        Assert.NotEqual(EffectCalculationFlags.None, flags & EffectCalculationFlags.Avoidance);
        Assert.NotEqual(EffectCalculationFlags.None, flags & EffectCalculationFlags.AoeMultiplier);
    }

    /// <summary>
    /// High Tide (ability 598, effect 716): preset EnemyPhysicalArea and tags EffectType.Harmful, EffectType.Magic.Water. The
    /// school is Magic, and the preset has the physical pair's flags alone, so the hit takes neither pair.
    /// </summary>
    [Fact]
    public void A_Magic_Hit_Of_A_Physical_Preset_Takes_No_School_Pair()
    {
        var tide = IncomingHitTerms.CreatureHitOf(598)!;
        Assert.Equal(716, tide.EffectId);
        var (school, flags) = IncomingHitTerms.Of(tide);
        Assert.Equal(DamageSchool.Magic, school);
        Assert.Equal(EffectCalculationFlags.None, flags & (EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier));
        Assert.Equal(EffectCalculationFlags.Armor | EffectCalculationFlags.Avoidance | EffectCalculationFlags.AoeMultiplier
            | EffectCalculationFlags.IncomingMultipliers, flags & (EffectCalculationFlags.Armor | EffectCalculationFlags.Avoidance
            | EffectCalculationFlags.AoeMultiplier | EffectCalculationFlags.IncomingMultipliers));
    }
}
