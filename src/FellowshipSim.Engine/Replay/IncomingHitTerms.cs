using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The school and calculation preset a replay gives a logged hit on the player.
/// <list type="bullet">
/// <item>A logged ID of a creature hit (<see cref="CreatureHitOf"/>) takes that hit's school and its preset's flags,
/// as an enemy's cast of it in a sim does (<c>EnemyActions</c>: <see cref="CreatureAbilityHit.School"/> and
/// <see cref="CreatureAbilityHit.TargetFlags"/>).</item>
/// <item>Any other ID takes the log's rule (<see cref="LogRule"/>), and counts in <see cref="Fallbacks"/>.</item>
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

    /// <summary>
    /// Thorns (Wild Bloom, a passive ability 2212 of parent <c>GA_Shared_ReflectDamage</c>): its hit is effect 2846
    /// <c>GE_Shared_ReflectDamage_Damage</c>, Physical whatever the school of the hit it reflects, preset
    /// <see cref="EffectCalculationPresets.EnemyPhysicalDirect"/> (export effect 2846 <c>calculationPreset</c>; the asset's
    /// <c>EffectCalculationPreset</c>). The generated creature records have no hit of a passive ability, so the ID is here.
    /// </summary>
    public const int ThornsAbilityId = 2212;

    /// <summary>
    /// The creature hit of a logged ID. Over every creature's ability slots:
    /// <list type="bullet">
    /// <item>A logged ability ID (a slot's ability or one of its <see cref="CreatureAbilitySlot.SubAbilities"/>) is the slot's
    /// first damaging hit that logs under no ID of its own: not a damage over time (a hit with a
    /// <see cref="CreatureAbilityHit.Period"/> and a <see cref="CreatureAbilityHit.Duration"/>), not a hit of a preset with no
    /// target flag (<c>FlatTrue</c>), and not an effect whose log ID (<see cref="LogIds.Effect"/>) is in
    /// <paramref name="loggedIds"/>. The slot's first damaging hit where every hit is one of these. Arcane Volley (ability 749)
    /// logs its direct hits (effect 909, <c>EnemyMagicalArea</c>) under 749 and the ticks of its DoT (effect 908,
    /// <c>EnemyMagicalOT</c>) under 1000908. Exsanguinating Strike (ability 2111) logs effect 2911 under 2111 and Final Blow
    /// (effect 2909, <c>FlatTrue</c>) under 1002909 (the 1002909 rows of the Meiko, Vigour, Sylvie and Aeona measures);
    /// Judgement's <c>FlatTrue</c> effect 2945 is the boss's damage to itself (export role
    /// <c>SelfRemainingHealthDammage</c>).</item>
    /// <item>A hit whose effect has the ID as its log ID is that hit.</item>
    /// </list>
    /// Null where no creature has one, or where the creatures' hits of the ID differ in school or preset.
    /// </summary>
    /// <param name="loggedIds">The IDs of the fight's logged hits on the player; null for none.</param>
    public static CreatureAbilityHit? CreatureHitOf(int logId, IReadOnlySet<int>? loggedIds = null)
    {
        if (!SlotsByLogId.Value.TryGetValue(logId, out var candidates)) return null;
        CreatureAbilityHit? found = null;
        foreach (var hits in candidates)
        {
            var hit = hits.Count == 1 ? hits[0]
                : hits.FirstOrDefault(h => !(h.Period is > 0 && h.Duration is > 0) && h.TargetFlags != EffectCalculationFlags.None
                    && !(loggedIds?.Contains(LogIds.Effect(h.EffectId)) ?? false)) ?? hits[0];
            if (found == null) found = hit;
            else if (found.School != hit.School || found.CalculationPreset != hit.CalculationPreset) return null;
        }
        return found;
    }

    // Each logged ID's candidates, one list a slot: a slot's damaging hits for its ability and sub-ability IDs, and the one hit of
    // an effect's log ID.
    private static readonly Lazy<IReadOnlyDictionary<int, List<IReadOnlyList<CreatureAbilityHit>>>> SlotsByLogId = new(() =>
    {
        var found = new Dictionary<int, List<IReadOnlyList<CreatureAbilityHit>>>();
        void Add(int id, IReadOnlyList<CreatureAbilityHit> hits)
        {
            if (!found.TryGetValue(id, out var list)) found[id] = list = [];
            list.Add(hits);
        }
        foreach (var creature in GameCreatures.All)
        {
            foreach (var slot in creature.Abilities)
            {
                var damaging = slot.Hits.Where(h => !h.Healing).ToList();
                if (damaging.Count == 0) continue;
                Add(slot.AbilityId, damaging);
                foreach (int sub in slot.SubAbilities) Add(sub, damaging);
                foreach (var hit in damaging) Add(LogIds.Effect(hit.EffectId), [hit]);
            }
        }
        return found;
    });

    /// <summary>The IDs of <paramref name="hits"/>, for <see cref="CreatureHitOf"/>.</summary>
    public static IReadOnlySet<int> LoggedIds(IReadOnlyList<LogHitTaken> hits) => hits.Select(h => h.AbilityId).ToHashSet();

    /// <summary>The hit's terms from its creature hit (<see cref="CreatureHitOf"/>).</summary>
    public static (DamageSchool School, EffectCalculationFlags Flags) Of(CreatureAbilityHit hit) =>
        (hit.School ?? DamageSchool.Physical, hit.TargetFlags);

    /// <summary>
    /// The terms of each hit in <paramref name="hits"/> (one fight's hits on the player): its creature hit's, or for an ID with
    /// no creature hit the log's rule (<see cref="LogRule"/>). <paramref name="fallbacks"/> counts the hits of the log's rule.
    /// </summary>
    public static Func<LogHitTaken, (DamageSchool School, EffectCalculationFlags Flags)> For(IReadOnlyList<LogHitTaken> hits, Action<LogHitTaken>? fallbacks = null)
    {
        var logRule = LogRule(hits);
        var logged = LoggedIds(hits);
        return hit =>
        {
            if (CreatureHitOf(hit.AbilityId, logged) is { } creatureHit) return Of(creatureHit);
            if (hit.AbilityId == ThornsAbilityId) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Flags);
            fallbacks?.Invoke(hit);
            return logRule(hit);
        };
    }

    /// <summary>
    /// The log's rule for a hit of no creature hit. The school is the ability's FellowshipLogs type: <see cref="MagicAbilityType"/>
    /// is Magic with the incoming damage multipliers and the magic pair alone (no avoidance roll, no armor), every other type
    /// Physical. A periodic tick of a Physical ability is <see cref="EffectCalculationPresets.EnemyPhysicalOT"/>. A Physical
    /// ability with a miss, a dodge or a parry on the player in the fight is <see cref="EffectCalculationPresets.EnemyPhysicalAutoAttack"/>,
    /// one with a block alone <see cref="EffectCalculationPresets.EnemyPhysicalDirect"/>, and any other
    /// <see cref="EffectCalculationPresets.EnemyPhysicalArea"/>. UNVERIFIED.
    /// </summary>
    public static Func<LogHitTaken, (DamageSchool School, EffectCalculationFlags Flags)> LogRule(IReadOnlyList<LogHitTaken> hits)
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
            if (hit.AbilityType == MagicAbilityType) return (DamageSchool.Magic, MagicLogRuleFlags);
            if (hit.Tick) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalOT.Flags);
            if (avoided.Contains(hit.AbilityId)) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags);
            if (blocked.Contains(hit.AbilityId)) return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Flags);
            return (DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalArea.Flags);
        };
    }

    /// <summary>The flags of the log's rule for a Magic hit: the incoming damage multipliers and the magic pair.</summary>
    public static EffectCalculationFlags MagicLogRuleFlags =>
        EffectCalculationFlags.IncomingMultipliers | DamageTakenFormula.SchoolFlags(DamageSchool.Magic);
}
