namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The school and calculation preset a replay gives a logged hit on the player. No game data on this engine gives an enemy
/// ability's preset or school, so the rule reads the log. UNVERIFIED: a creature ability's own preset and school replace
/// this rule once the generated creature abilities have them.
/// <list type="bullet">
/// <item>The school is the ability's FellowshipLogs type: <see cref="MagicAbilityType"/> is Magic, every other type
/// Physical.</item>
/// <item>A periodic tick of a Physical ability is <see cref="EffectCalculationPresets.EnemyPhysicalOT"/>. A Physical ability
/// with a miss, a dodge or a parry on the player in the fight is <see cref="EffectCalculationPresets.EnemyPhysicalAutoAttack"/>
/// (WP03's rule, <c>DamageTakenLogTests</c>), one with a block alone <see cref="EffectCalculationPresets.EnemyPhysicalDirect"/>,
/// and any other <see cref="EffectCalculationPresets.EnemyPhysicalArea"/>.</item>
/// <item>A Magic hit has no flag: no avoidance roll, no armor.</item>
/// </list>
/// </summary>
public static class IncomingHitTerms
{
    /// <summary>
    /// The FellowshipLogs ability type of the Magic hits (<c>master_data.abilities[].type</c> "1024"). Combat logs, the 56
    /// whole-fight files, the enemies' landed hits on the DPS and healer players with no absorb, no block and no avoided hit
    /// of the ability in the file: the share of the hit to health over the player's armor multiplier is from 0.75 to 1.05 on
    /// 1,126 of 1,653 hits of type 1 (the armor's term) and from 0.95 to 1.55 on 1,086 of 1,757 hits of type 1024 (no armor
    /// term), data/research/tank-healer/wp10/schools2.txt.
    /// </summary>
    public const int MagicAbilityType = 1024;

    /// <summary>The terms of each ability's hits in <paramref name="hits"/> (one fight's hits on the player).</summary>
    public static Func<LogHitTaken, (DamageSchool School, EffectCalculationFlags Flags)> For(IReadOnlyList<LogHitTaken> hits)
    {
        var avoided = new HashSet<int>();
        var blocked = new HashSet<int>();
        foreach (var h in hits)
        {
            if (h.HitType is (int)RawHitType.Miss or (int)RawHitType.Dodge or (int)RawHitType.Parry) avoided.Add(h.AbilityId);
            else if (h.HitType == (int)RawHitType.Block) blocked.Add(h.AbilityId);
        }
        return hit =>
        {
            if (hit.AbilityType == MagicAbilityType) return (DamageSchool.Magic, EffectCalculationFlags.None);
            if (hit.Tick) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalOT.Flags);
            if (avoided.Contains(hit.AbilityId)) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags);
            if (blocked.Contains(hit.AbilityId)) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Flags);
            return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalArea.Flags);
        };
    }
}
