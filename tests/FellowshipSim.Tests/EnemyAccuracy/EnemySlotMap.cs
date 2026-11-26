using System.Collections.Concurrent;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// A creature's row of each log ID: the slot whose ability ID it is, whose sub-ability it is
/// (<see cref="CreatureAbilitySlot.SubAbilities"/>: Searing Fissure is cast as 2176 and hits as 2312), or whose hit's
/// effect has it as its log ID (<see cref="LogIds.Effect"/>, a periodic hit's ticks: Sanguine Claws 1003047). Each slot's class is its auto attack
/// flag, else its first damaging hit's school.
/// </summary>
public static class EnemySlotMap
{
    private static readonly ConcurrentDictionary<int, IReadOnlyDictionary<int, CreatureAbilitySlot>> Maps = new();

    /// <summary>The slot of <paramref name="logId"/> among <paramref name="creatureId"/>'s slots; null for none.</summary>
    public static CreatureAbilitySlot? SlotOf(int creatureId, int logId) => Map(creatureId).GetValueOrDefault(logId);

    /// <summary>The row of <paramref name="logId"/>: its slot's ability ID, or the log ID for an ability with no slot.</summary>
    public static int RowOf(int creatureId, int logId) => SlotOf(creatureId, logId)?.AbilityId ?? logId;

    public static EnemyDamageClass ClassOf(CreatureAbilitySlot slot) =>
        slot.AutoAttack ? EnemyDamageClass.PhysicalAutoAttack
        : slot.Hits.FirstOrDefault(h => !h.Healing)?.School == DamageSchool.Magic ? EnemyDamageClass.Magic
        : EnemyDamageClass.Physical;

    private static IReadOnlyDictionary<int, CreatureAbilitySlot> Map(int creatureId) => Maps.GetOrAdd(creatureId, id =>
    {
        var map = new Dictionary<int, CreatureAbilitySlot>();
        if (GameCreatures.ById(id) is not { } creature) return map;
        // A slot that casts takes its own ability, then its sub-abilities, before a passive slot takes its own: Xurath's
        // passive slot of Searing Fissure 2312 is the hits of its cast 2176.
        var casting = creature.Abilities.Where(s => s.Activation != CreatureActivation.Passive).ToList();
        foreach (var slot in casting) map.TryAdd(slot.AbilityId, slot);
        foreach (var slot in casting)
        {
            foreach (int sub in slot.SubAbilities) map.TryAdd(sub, slot);
        }
        foreach (var slot in creature.Abilities) map.TryAdd(slot.AbilityId, slot);
        foreach (var slot in creature.Abilities)
        {
            foreach (var hit in slot.Hits) map.TryAdd(LogIds.Effect(hit.EffectId), slot);
        }
        foreach (var slot in creature.Abilities)
        {
            foreach (int sub in slot.SubAbilities) map.TryAdd(sub, slot);
        }
        return map;
    });
}
