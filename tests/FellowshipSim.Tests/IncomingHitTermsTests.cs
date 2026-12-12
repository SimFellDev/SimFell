using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class IncomingHitTermsTests
{
    [Fact]
    public void A_Creature_Ability_Takes_Its_Hits_School_And_Preset_And_Another_ID_The_Logs_Rule()
    {
        var attack = IncomingHitTerms.CreatureHitOf(2196);
        Assert.NotNull(attack);
        var attackTerms = IncomingHitTerms.Of(attack!);
        Assert.Equal(attack!.School ?? DamageSchool.Physical, attackTerms.School);
        Assert.Equal(attack.TargetFlags, attackTerms.Flags);
        Assert.Equal(attack.Preset!.Flags, attack.TargetFlags);
        Assert.Equal(3047, IncomingHitTerms.CreatureHitOf(1003047)!.EffectId);

        var unknown = new LogHitTaken { AbilityId = 999901, AbilityType = IncomingHitTerms.MagicAbilityType, HitType = 1 };
        var known = new LogHitTaken { AbilityId = 2196, AbilityType = 1, HitType = 1 };
        var fallbacks = 0;
        var terms = IncomingHitTerms.For([unknown, known], _ => fallbacks++);
        var unknownTerms = terms(unknown);
        Assert.Equal(DamageSchool.Magic, unknownTerms.School);
        Assert.Equal(EffectCalculationFlags.IncomingMultipliers | EffectCalculationFlags.MagicDamageReduction
            | EffectCalculationFlags.MagicalIncomingDamageMultiplier, unknownTerms.Flags);
        Assert.Equal(IncomingHitTerms.Of(attack), terms(known));
        Assert.Equal(1, fallbacks);
    }

    [Fact]
    public void Thorns_Takes_The_Reflect_Damage_Effects_Preset()
    {
        var thorns = new LogHitTaken { AbilityId = IncomingHitTerms.ThornsAbilityId, AbilityType = 1, HitType = 1 };
        var fallbacks = 0;
        var terms = IncomingHitTerms.For([thorns], _ => fallbacks++);
        Assert.Equal(2212, IncomingHitTerms.ThornsAbilityId);
        var thornsTerms = terms(thorns);
        Assert.Equal(DamageSchool.Physical, thornsTerms.School);
        Assert.Equal(EffectCalculationFlags.Block | EffectCalculationFlags.Armor
            | EffectCalculationFlags.DifficultyMultipliers | EffectCalculationFlags.IncomingMultipliers
            | EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier, thornsTerms.Flags);
        Assert.Equal(0, fallbacks);
    }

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
