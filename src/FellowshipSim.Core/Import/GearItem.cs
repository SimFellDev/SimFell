namespace FellowshipSim.Core.Import;

public sealed record GearItem(int Id, string Name, GearKind Kind, bool Legendary, int WeaponAbilityId, GearStats Weights, ArmorType ArmorType, string[] Dungeons, string Icon)
{
    public const int StatPerTemper = 1;

    public string? WeaponPower => GameHeroData.WeaponAbilityNames.GetValueOrDefault(WeaponAbilityId);

    public int ItemLevel => Legendary ? GameGearData.TopLegendaryItemLevel : GameGearData.TopItemLevel;

    public GearRarity Rarity => Rarities[^1];

    public IReadOnlyList<int> ItemLevels => GearLevels.Of(Kind, Legendary);

    public IReadOnlyList<GearRarity> Rarities => Legendary ? TopDrops.LegendaryRarity : TopDrops.OtherRarities;

    public int MaxTempers => MaxTempersAt(ItemLevel, Rarity);

    public int StaminaPerTemper => StaminaPerTemperAt(ItemLevel);

    public GearStats Stats => StatsAt(0);

    public int Armor => ArmorAt(ItemLevel);

    public bool Drops(int itemLevel, GearRarity rarity) => ItemLevels.Contains(itemLevel) && Rarities.Contains(rarity);

    public bool IsTopDrop(int itemLevel, GearRarity rarity) => itemLevel == ItemLevel && rarity == Rarity;

    public int MaxTempersAt(int itemLevel, GearRarity rarity) => GearLevels.MaxTempers(itemLevel, rarity);

    public int StaminaPerTemperAt(int itemLevel) => GearLevels.At(GameGearData.StaminaPerTemper, itemLevel);

    public int ArmorAt(int itemLevel) => ArmorType == ArmorType.None ? 0 : GearLevels.At(GameGearData.ArmorAmounts[new(Kind, ArmorType)], itemLevel);

    public GearStats StatsAt(int tempers) => StatsAt(ItemLevel, Rarity, tempers);

    public GearStats StatsAt(GearPiece piece) => StatsAt(piece.ItemLevel, piece.Rarity, piece.Tempers);

    public GearStats StatsAt(BagItem item) => StatsAt(item.ItemLevel, item.Rarity, item.Tempers);

    public GearStats StatsAt(int itemLevel, GearRarity rarity, int tempers)
    {
        int Amount(GearStatPool pool, int weight) => weight == 0 ? 0 : GearLevels.At(GameGearData.StatAmounts[new(Kind, pool, weight)], itemLevel);
        var applied = Math.Clamp(tempers, 0, GearLevels.HighestMaxTempers(rarity));
        return new GearStats(Amount(GearStatPool.Stamina, Weights.Stamina), Amount(GearStatPool.Primary, Weights.Primary), Amount(GearStatPool.Secondary, Weights.Crit),
                Amount(GearStatPool.Secondary, Weights.Expertise), Amount(GearStatPool.Secondary, Weights.Haste), Amount(GearStatPool.Secondary, Weights.Spirit))
            .Raised(applied * StatPerTemper, applied * StaminaPerTemperAt(itemLevel));
    }

    public static IReadOnlyList<GearItem> Of(string hero) => GameGearData.Items.GetValueOrDefault(hero) ?? [];

    public static IReadOnlyList<string> DungeonsOf(string hero) => [.. Of(hero).SelectMany(i => i.Dungeons).Distinct().Order(StringComparer.Ordinal)];

    public static GearItem? Find(string hero, int id) => Of(hero).FirstOrDefault(i => i.Id == id);
}
