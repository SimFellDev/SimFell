using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public readonly record struct CombinationKey(GearStats Stats, int WeaponAbilityId, RelicIds Relics, LegendaryIds Legendaries, int Armor, ulong Capacity)
{
    public static CombinationKey Of(GearItem item, GearPiece piece, bool armorCounts, ulong capacity) => new(
        item.StatsAt(piece),
        item.WeaponAbilityId,
        item.Kind == GearKind.Relic ? RelicIds.Of(item.Id) : default,
        item.Legendary ? LegendaryIds.Of(item.Id) : default,
        armorCounts ? item.ArmorAt(piece.ItemLevel) : 0,
        capacity);

    public static CombinationKey operator +(CombinationKey left, CombinationKey right) => new(
        left.Stats + right.Stats,
        left.WeaponAbilityId + right.WeaponAbilityId,
        left.Relics + right.Relics,
        left.Legendaries + right.Legendaries,
        left.Armor + right.Armor,
        left.Capacity + right.Capacity);
}
