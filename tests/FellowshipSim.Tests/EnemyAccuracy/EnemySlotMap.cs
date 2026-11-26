using System.Collections.Concurrent;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// A creature's row of each log ID: the slot whose ability ID it is, or whose hit's effect has it as its log ID
/// (<see cref="LogIds.Effect"/>, a periodic hit's ticks: Sanguine Claws 1003047). Each slot's class is its auto attack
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
        foreach (var slot in creature.Abilities) map.TryAdd(slot.AbilityId, slot);
        foreach (var slot in creature.Abilities)
        {
            foreach (var hit in slot.Hits) map.TryAdd(LogIds.Effect(hit.EffectId), slot);
        }
        return map;
    });
}
