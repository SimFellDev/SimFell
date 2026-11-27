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
        Assert.Equal((attack!.School ?? DamageSchool.Physical, attack.Preset!.Flags), IncomingHitTerms.Of(attack));
        // Sanguine Claws (log ID 1003047): the hit of effect 3047.
        Assert.Equal(3047, IncomingHitTerms.CreatureHitOf(1003047)!.EffectId);

        var unknown = new LogHitTaken { AbilityId = 999901, AbilityType = IncomingHitTerms.MagicAbilityType, HitType = 1 };
        var known = new LogHitTaken { AbilityId = 2196, AbilityType = 1, HitType = 1 };
        int fallbacks = 0;
        var terms = IncomingHitTerms.For([unknown, known], _ => fallbacks++);
        Assert.Equal((DamageSchool.Magic, EffectCalculationFlags.None), terms(unknown));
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
            | EffectCalculationFlags.DifficultyMultipliers | EffectCalculationFlags.IncomingMultipliers), terms(thorns));
        Assert.Equal(0, fallbacks);
    }
}
