using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

public static class IncomingHitTerms
{
    public const int MagicAbilityType = 1024;

    public const int ThornsAbilityId = 2212;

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
                foreach (var sub in slot.SubAbilities) Add(sub, damaging);
                foreach (var hit in damaging) Add(LogIds.Effect(hit.EffectId), [hit]);
            }
        }
        return found;
    });

    public static IReadOnlySet<int> LoggedIds(IReadOnlyList<LogHitTaken> hits) => hits.Select(h => h.AbilityId).ToHashSet();

    public static HitTerms Of(CreatureAbilityHit hit) =>
        new HitTerms(hit.School ?? DamageSchool.Physical, hit.TargetFlags);

    public static Func<LogHitTaken, HitTerms> For(IReadOnlyList<LogHitTaken> hits, Action<LogHitTaken>? fallbacks = null)
    {
        var logRule = LogRule(hits);
        var logged = LoggedIds(hits);
        return hit =>
        {
            if (CreatureHitOf(hit.AbilityId, logged) is { } creatureHit) return Of(creatureHit);
            if (hit.AbilityId == ThornsAbilityId) return new HitTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Flags);
            fallbacks?.Invoke(hit);
            return logRule(hit);
        };
    }

    public static Func<LogHitTaken, HitTerms> LogRule(IReadOnlyList<LogHitTaken> hits)
    {
        var avoided = new HashSet<int>();
        var blocked = new HashSet<int>();
        foreach (var hit in hits)
        {
            if (hit.HitType is (int)RawHitType.Miss or (int)RawHitType.Dodge or (int)RawHitType.Parry) avoided.Add(hit.AbilityId);
            else if (hit.HitType == (int)RawHitType.Block) blocked.Add(hit.AbilityId);
        }
        return hit =>
        {
            if (hit.AbilityType == MagicAbilityType) return new HitTerms(DamageSchool.Magic, MagicLogRuleFlags);
            if (hit.Tick) return new HitTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalOT.Flags);
            if (avoided.Contains(hit.AbilityId)) return new HitTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags);
            if (blocked.Contains(hit.AbilityId)) return new HitTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalDirect.Flags);
            return new HitTerms(DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalArea.Flags);
        };
    }

    public static EffectCalculationFlags MagicLogRuleFlags =>
        EffectCalculationFlags.IncomingMultipliers | DamageTakenFormula.SchoolFlags(DamageSchool.Magic);
}
