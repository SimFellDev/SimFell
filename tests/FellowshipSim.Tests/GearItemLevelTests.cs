using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Engine.Replay;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests;

public class GearItemLevelTests
{
    private static CharacterBuild WinterReset(string hero = "rime") =>
        SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", $"winter-reset_{hero}.simc")).Build;

    private static CharacterBuild Rime(string lines) => SimcProfile.Parse("rime=\"x\"\n" + lines).Build;

    [Theory]
    [InlineData("ZjVzTkwnMYLCpg8D", "Aeona", 5885, 15, 1, 1, 1, 3, 2, 3, 0, 0, 2, 18)]
    [InlineData("B9QVg8KTzyMbdL6h", "Sylvie", 5811, 15, 1, 0, 1, 1, 1, 1, 0, 0, 1, 9)]
    [InlineData("YLJdaFx4w6pWAmVC", "Xavian", 5798, 30, 1, 1, 1, 3, 2, 3, 0, 2, 0, 11)]
    [InlineData("xtWrhP4q1zaZHkLX", "Xavian", 5836, 30, 1, 0, 1, 3, 1, 0, 2, 3, 0, 52)]
    [InlineData("GJzdKmTbY4jMR2Lt", "Aeona", 5938, 45, 1, 1, 1, 0, 2, 0, 0, 4, 3, 0)]
    [InlineData("4qF9pY31XGAzncxJ", "Rime", 5879, 45, 1, 0, 1, 2, 1, 1, 0, 0, 3, 14)]
    [InlineData("KxybW8ZgTA6J14dN", "Rime", 5973, 60, 1, 1, 1, 5, 3, 0, 3, 6, 0, 29)]
    [InlineData("QBpwc2N98AnTdvGh", "Elarion", 5891, 60, 1, 0, 1, 4, 2, 0, 0, 4, 3, 32)]
    [InlineData("QBpwc2N98AnTdvGh", "Elarion", 5947, 75, 1, 1, 1, 5, 3, 4, 5, 0, 0, 34)]
    [InlineData("8F6gbyBYqzZTtavd", "Gunde", 5939, 75, 1, 0, 1, 0, 1, 2, 0, 5, 0, 0)]
    [InlineData("NJ4kXazt9BFZjTCx", "Xavian", 5968, 90, 1, 1, 1, 6, 4, 3, 7, 0, 0, 75)]
    [InlineData("FCc7xnbGwhLQA16d", "Rime", 5954, 90, 1, 0, 1, 5, 2, 2, 0, 5, 0, 32)]
    [InlineData("hZ8qJtCzvVBP3XWK", "Ardeos", 5997, 105, 1, 2, 2, 5, 4, 0, 6, 4, 0, 21)]
    [InlineData("KxybW8ZgTA6J14dN", "Aeona", 5935, 105, 1, 0, 2, 0, 2, 0, 4, 4, 0, 0)]
    [InlineData("paxQWM6ntcy4fNGh", "Sylvie", 5974, 30, 2, 1, 1, 4, 2, 0, 0, 4, 2, 24)]
    [InlineData("hXbVq8cvLatGnHPM", "Meiko", 5888, 30, 2, 0, 1, 3, 1, 0, 3, 0, 2, 23)]
    [InlineData("17Q9fFpaxyD6cTCt", "Meiko", 5967, 45, 2, 0, 1, 3, 2, 0, 3, 3, 0, 28)]
    [InlineData("txJCmcf8NDzTY36G", "Elarion", 5973, 60, 2, 1, 1, 5, 3, 0, 3, 6, 0, 34)]
    [InlineData("H76J2vpyG8WtC3gZ", "Tariq", 5879, 60, 2, 0, 1, 3, 1, 1, 0, 0, 3, 19)]
    [InlineData("FCc7xnbGwhLQA16d", "Ardeos", 5944, 75, 2, 1, 1, 5, 3, 5, 0, 4, 0, 29)]
    [InlineData("tLkJqPV7wrHga8NX", "Vigour", 5894, 75, 2, 0, 1, 5, 2, 3, 0, 0, 4, 36)]
    [InlineData("WVvfHZbz1xM72Pad", "Elarion", 5812, 90, 2, 1, 1, 4, 3, 0, 2, 0, 4, 18)]
    [InlineData("H76J2vpyG8WtC3gZ", "Meiko", 5843, 90, 2, 0, 1, 5, 3, 0, 0, 4, 4, 44)]
    [InlineData("17Q9fFpaxyD6cTCt", "Ardeos", 5954, 105, 2, 2, 2, 7, 5, 4, 0, 8, 0, 35)]
    [InlineData("paxQWM6ntcy4fNGh", "Sylvie", 5943, 105, 2, 0, 2, 0, 2, 0, 0, 2, 6, 0)]
    [InlineData("NBYF4QJG7jkVMaWf", "Ardeos", 5998, 120, 2, 2, 2, 6, 4, 0, 6, 0, 4, 23)]
    [InlineData("xtWrhP4q1zaZHkLX", "Sylvie", 5870, 120, 2, 0, 2, 4, 2, 0, 5, 2, 0, 26)]
    [InlineData("WVvfHZbz1xM72Pad", "Elarion", 5978, 135, 2, 2, 2, 9, 5, 5, 0, 0, 9, 55)]
    [InlineData("8F6gbyBYqzZTtavd", "Gunde", 5806, 135, 2, 0, 2, 4, 2, 0, 0, 3, 3, 23)]
    [InlineData("WVvfHZbz1xM72Pad", "Elarion", 5980, 150, 2, 2, 2, 0, 13, 11, 11, 11, 11, 0)]
    [InlineData("DaQWpMf1xgqjBV4A", "Xavian", 5828, 150, 2, 0, 2, 7, 4, 7, 3, 0, 0, 112)]
    [InlineData("NJ4kXazt9BFZjTCx", "Aeona", 5919, 165, 2, 2, 2, 0, 0, 0, 16, 0, 0, 0)]
    [InlineData("fBX8pnhZAGvm7TFM", "Sylvie", 5943, 165, 2, 0, 2, 0, 3, 0, 0, 3, 7, 0)]
    [InlineData("NBYF4QJG7jkVMaWf", "Ardeos", 5848, 180, 2, 3, 3, 10, 6, 9, 0, 0, 6, 35)]
    [InlineData("3LW2ZdhmzrHfvgnF", "Gunde", 5936, 180, 2, 0, 3, 0, 3, 0, 7, 0, 3, 0)]
    [InlineData("paxQWM6ntcy4fNGh", "Tariq", 5934, 195, 2, 3, 3, 0, 6, 8, 9, 0, 0, 0)]
    [InlineData("9YxnpfmXLKNgzQ8t", "Mara", 5949, 195, 2, 0, 3, 8, 4, 0, 6, 0, 5, 60)]
    [InlineData("tLkJqPV7wrHga8NX", "Vigour", 5905, 90, 3, 1, 1, 8, 0, 5, 0, 0, 3, 0)]
    [InlineData("hXbVq8cvLatGnHPM", "Vigour", 5935, 90, 3, 0, 1, 0, 2, 0, 4, 3, 0, 0)]
    [InlineData("7vQdNx3FtjTnfzCw", "Tariq", 5962, 105, 3, 0, 2, 6, 3, 5, 0, 0, 4, 46)]
    [InlineData("kXAwKZDGY3dpb8vr", "Mara", 5989, 120, 3, 2, 2, 6, 4, 5, 5, 0, 0, 25)]
    [InlineData("3LW2ZdhmzrHfvgnF", "Elarion", 5873, 120, 3, 0, 2, 4, 2, 0, 3, 4, 0, 28)]
    [InlineData("hZ8qJtCzvVBP3XWK", "Ardeos", 5799, 135, 3, 2, 2, 6, 4, 5, 0, 0, 5, 23)]
    [InlineData("3LW2ZdhmzrHfvgnF", "Elarion", 5944, 135, 3, 0, 2, 6, 3, 5, 0, 4, 0, 48)]
    [InlineData("n21y79DBPcZMfmkJ", "Mara", 5984, 150, 3, 2, 2, 0, 13, 11, 11, 11, 11, 0)]
    [InlineData("DaQWpMf1xgqjBV4A", "Xavian", 5894, 150, 3, 0, 2, 7, 4, 5, 0, 0, 6, 97)]
    [InlineData("B9QVg8KTzyMbdL6h", "Rime", 5939, 165, 3, 2, 2, 0, 5, 5, 0, 9, 0, 0)]
    [InlineData("DaQWpMf1xgqjBV4A", "Xavian", 5806, 165, 3, 0, 2, 5, 2, 0, 0, 4, 3, 26)]
    [InlineData("4qF9pY31XGAzncxJ", "Rime", 6000, 180, 3, 3, 3, 8, 6, 0, 6, 7, 0, 30)]
    [InlineData("paxQWM6ntcy4fNGh", "Sylvie", 5921, 180, 3, 0, 3, 0, 0, 0, 15, 0, 0, 0)]
    [InlineData("hXbVq8cvLatGnHPM", "Rime", 5931, 195, 3, 3, 3, 0, 6, 9, 0, 0, 8, 0)]
    [InlineData("fBX8pnhZAGvm7TFM", "Xavian", 5921, 195, 3, 0, 3, 0, 0, 0, 15, 0, 0, 0)]
    [InlineData("hXbVq8cvLatGnHPM", "Rime", 5803, 210, 3, 3, 3, 9, 6, 0, 7, 6, 0, 31)]
    [InlineData("DaQWpMf1xgqjBV4A", "Mara", 5874, 210, 3, 0, 3, 7, 3, 0, 0, 5, 4, 39)]
    [InlineData("hXbVq8cvLatGnHPM", "Rime", 6004, 225, 3, 3, 3, 9, 6, 0, 0, 8, 5, 35)]
    [InlineData("FCc7xnbGwhLQA16d", "Meiko", 5943, 225, 3, 0, 3, 0, 3, 0, 0, 3, 8, 0)]
    [InlineData("B9QVg8KTzyMbdL6h", "Rime", 5921, 240, 3, 3, 3, 0, 0, 0, 20, 0, 0, 0)]
    [InlineData("qZgXQkczL97atFnT", "Vigour", 5946, 240, 3, 0, 3, 10, 5, 8, 0, 0, 4, 73)]
    [InlineData("FNZj8HAx4WQBm6aJ", "Rime", 5925, 255, 3, 1, 4, 0, 0, 18, 0, 0, 0, 0)]
    [InlineData("qZgXQkczL97atFnT", "Helena", 5934, 255, 3, 0, 4, 0, 4, 6, 7, 0, 0, 0)]
    [InlineData("8qgrHaDBwLGy2VXR", "Rime", 5924, 270, 3, 0, 4, 0, 0, 0, 0, 18, 0, 0)]
    [InlineData("B9QVg8KTzyMbdL6h", "Sylvie", 5970, 270, 3, 0, 4, 13, 6, 6, 0, 8, 0, 88)]
    [InlineData("2rHBxKLkvTz8RJCG", "Aeona", 5964, 285, 3, 4, 4, 17, 11, 14, 0, 8, 0, 82)]
    [InlineData("B9QVg8KTzyMbdL6h", "Sylvie", 5903, 285, 3, 0, 4, 17, 0, 6, 0, 0, 5, 0)]
    [InlineData("3aB1WKNYj9AHfFcX", "Gunde", 5984, 300, 3, 4, 4, 0, 25, 17, 17, 17, 17, 0)]
    [InlineData("FNZj8HAx4WQBm6aJ", "Aeona", 5924, 300, 3, 0, 4, 0, 0, 0, 0, 19, 0, 0)]
    [InlineData("NJ4kXazt9BFZjTCx", "Aeona", 5849, 240, 5, 3, 3, 12, 7, 8, 9, 0, 0, 43)]
    [InlineData("WVvfHZbz1xM72Pad", "Helena", 5811, 240, 5, 0, 3, 7, 3, 2, 0, 0, 6, 35)]
    [InlineData("1A6pwMcydzj7QBrX", "Rime", 5996, 255, 5, 2, 4, 9, 6, 4, 8, 0, 0, 39)]
    [InlineData("qZgXQkczL97atFnT", "Vigour", 5935, 255, 5, 0, 4, 0, 4, 0, 7, 6, 0, 0)]
    [InlineData("hXbVq8cvLatGnHPM", "Rime", 5984, 270, 5, 4, 4, 0, 23, 17, 17, 17, 17, 0)]
    [InlineData("7vQdNx3FtjTnfzCw", "Xavian", 5936, 270, 5, 0, 4, 0, 4, 0, 9, 0, 4, 0)]
    [InlineData("1A6pwMcydzj7QBrX", "Rime", 5853, 285, 5, 1, 4, 12, 6, 4, 0, 9, 0, 50)]
    [InlineData("8qgrHaDBwLGy2VXR", "Rime", 5980, 285, 5, 0, 4, 0, 20, 13, 13, 13, 13, 0)]
    [InlineData("7vQdNx3FtjTnfzCw", "Elarion", 5964, 300, 5, 2, 4, 16, 9, 12, 0, 6, 0, 100)]
    [InlineData("a8DHvzcFb6mQWxVG", "Xavian", 5897, 300, 5, 0, 4, 14, 7, 0, 0, 4, 10, 162)]
    [InlineData("qZgXQkczL97atFnT", "Vigour", 5899, 270, 6, 0, 0, 13, 6, 13, 13, 13, 13, 86)]
    public void An_Item_Has_The_Stats_Armor_And_Most_Tempers_Of_Its_Copy_In_The_Report(string report, string hero, int itemId, int itemLevel, int quality, int tempers,
        int maxTempers, int stamina, int primary, int crit, int expertise, int haste, int spirit, int armor)
    {
        var item = GearItem.Find(hero, itemId)!;
        var rarity = GearLevels.RarityOfQuality(quality)!.Value;

        Assert.True(item.Drops(itemLevel, rarity), report);
        Assert.Equal(new GearStats(stamina, primary, crit, expertise, haste, spirit), item.StatsAt(itemLevel, rarity, tempers));
        Assert.Equal(armor, item.ArmorAt(itemLevel));
        Assert.Equal(maxTempers, item.MaxTempersAt(itemLevel, rarity));
    }

    [Theory]
    [InlineData(5939, 45, 2, 2, 1, 5)]
    [InlineData(5921, 105, 3, 3, 2, 6)]
    public void A_Challenge_Reward_Of_Report_NJ4kXazt9BFZjTCx_Keeps_Its_Tempers_Above_The_Tables(int itemId, int itemLevel, int quality, int tempers, int table, int highest)
    {
        var combatant = $$"""{ "gear": [{ "id": {{itemId}}, "quality": {{quality}}, "itemLevel": {{itemLevel}}, "upgrades": {{tempers}} }] }""";
        var build = CharacterReader.FromCombatantInfo(JsonNode.Parse(combatant)!.AsObject(), "player", "Xavian");
        var piece = Assert.Single(build.Gear);
        var item = GearItem.Find("Xavian", itemId)!;

        Assert.Equal(tempers, piece.Tempers);
        Assert.Equal(table, item.MaxTempersAt(itemLevel, piece.Rarity));
        Assert.Equal(highest, GearLevels.HighestMaxTempers(piece.Rarity));
        Assert.NotEqual(item.StatsAt(itemLevel, piece.Rarity, table), item.StatsAt(piece));
        Assert.Equal(piece, Assert.Single(SimcProfile.Parse(new SimcProfile(build, "").Format()).Build.Gear));
    }

    [Theory]
    [InlineData(315, 4, 5, 6, 8)]
    [InlineData(300, 4, 4, 4, 4)]
    [InlineData(255, 4, 4, 4, 4)]
    [InlineData(240, 3, 3, 3, 3)]
    [InlineData(165, 2, 2, 2, 2)]
    [InlineData(90, 1, 1, 1, 1)]
    public void The_Most_Tempers_At_An_Item_Level_Equal_CT_ItemRarityAndLevelToMaxTempers(int itemLevel, int uncommon, int rare, int epic, int regal)
    {
        Assert.Equal([uncommon, rare, epic, regal, 0], Enum.GetValues<GearRarity>().Select(r => GearLevels.MaxTempers(itemLevel, r)));
    }

    [Fact]
    public void An_Item_Of_A_Log_At_A_Quality_Or_Item_Level_The_Data_Lacks_Is_Reported_With_Its_Values()
    {
        const string combatant = """
            { "gear": [{ "id": 5885, "quality": 4, "itemLevel": 240, "upgrades": 2 }, { "id": 5984, "quality": 5, "itemLevel": 100, "upgrades": 1 },
                       { "id": 5939, "quality": 3, "itemLevel": 240, "upgrades": 3 }] }
            """;
        var build = CharacterReader.FromCombatantInfo(JsonNode.Parse(combatant)!.AsObject(), "player", "Rime");

        Assert.Equal([new GearPiece(GearSlot.Ring1, 5939, 3, 240, GearRarity.Epic)], build.Gear);
        Assert.Equal([new UnreadItem(5885, "Bonebleached Headwrap", 240, 4, 2), new UnreadItem(5984, GearItem.Find("Rime", 5984)!.Name, 100, 5, 1)], build.UnreadItems);
        Assert.Contains("Bonebleached Headwrap (item 5885) at item level 240, quality 4 and 2 tempers", BuildEditor.RemoveUnknown(build));
        Assert.Empty(build.UnreadItems);
    }

    [Theory]
    [InlineData(GearRarity.Uncommon, 0)]
    [InlineData(GearRarity.Rare, 1)]
    [InlineData(GearRarity.Epic, 2)]
    [InlineData(GearRarity.Regal, 3)]
    [InlineData(GearRarity.Legendary, 0)]
    public void An_Armor_Piece_Holds_The_Modifiers_Of_Its_Rarity_And_At_Most_Two_Of_A_Kind(GearRarity rarity, int slots)
    {
        var capacity = GearCapacity.OfPiece(GearSlot.Chest, 315, rarity);

        Assert.Equal(slots, capacity.Slots);
        Assert.All(GearFit.Kinds, k => Assert.Equal(Math.Min(2, slots), GearFit.GearLimit(k, capacity)));
        Assert.True(GearFit.Fits(k => k == EnchantSlot.Aspects ? Math.Min(2, slots) : k == EnchantSlot.Glyphs ? slots - Math.Min(2, slots) : 0, capacity));
        Assert.False(GearFit.Fits(k => k == EnchantSlot.Aspects ? Math.Min(2, slots) : k == EnchantSlot.Glyphs ? slots + 1 - Math.Min(2, slots) : 0, capacity));
    }

    [Theory]
    [InlineData(EnchantSlot.StatEnchants, 15)]
    [InlineData(EnchantSlot.Gems, 75)]
    [InlineData(EnchantSlot.Glyphs, 120)]
    [InlineData(EnchantSlot.Sigils, 210)]
    [InlineData(EnchantSlot.Aspects, 240)]
    public void An_Armor_Piece_Takes_A_Modifier_From_The_Item_Level_Of_DT_DynamicHeroItemSlotDefinition(EnchantSlot kind, int first)
    {
        Assert.Equal(2, GearFit.GearLimit(kind, GearCapacity.OfPiece(GearSlot.Legs, first, GearRarity.Regal)));
        if (first > 15) Assert.Equal(0, GearFit.GearLimit(kind, GearCapacity.OfPiece(GearSlot.Legs, first - 15, GearRarity.Regal)));
    }

    [Fact]
    public void A_Weapon_Has_Its_Tree_From_Item_Level_270_And_A_Necklace_From_180()
    {
        Assert.False(GearCapacity.OfPiece(GearSlot.Weapon, 255, GearRarity.Regal).Weapon);
        Assert.Equal(5, GearCapacity.OfPiece(GearSlot.Weapon, 270, GearRarity.Regal).WeaponStatEnchantRating);
        Assert.Equal(6, GearCapacity.OfPiece(GearSlot.Weapon, 300, GearRarity.Regal).WeaponStatEnchantRating);
        Assert.Equal(0, EnchantSlots.Limit(EnchantSlot.Protective, GearCapacity.OfPiece(GearSlot.Neck, 165, GearRarity.Regal)));
        Assert.Equal(3, EnchantSlots.Limit(EnchantSlot.Protective, GearCapacity.OfPiece(GearSlot.Neck, 180, GearRarity.Regal)));
    }

    [Theory]
    [InlineData(15, 4)]
    [InlineData(135, 4)]
    [InlineData(150, 5)]
    [InlineData(285, 5)]
    [InlineData(300, 6)]
    [InlineData(360, 6)]
    public void A_Stat_Enchant_Has_The_Rating_Of_Its_Pieces_Item_Level(int itemLevel, int rating) => Assert.Equal(rating, GearLevels.StatEnchantRating(itemLevel));

    [Fact]
    public void A_Fit_And_Its_Stat_Enchant_Rating_Equal_The_Best_Of_Every_Placement_On_The_Pieces()
    {
        var random = new Random(9);
        GearSlot[] slots = [GearSlot.Head, GearSlot.Chest, GearSlot.Ring1, GearSlot.Neck];
        int[] levels = [60, 105, 135, 165, 225, 255, 300];
        for (var run = 0; run < 400; run++)
        {
            var pieces = slots.Take(1 + random.Next(slots.Length)).Select(s => new GearPiece(s, 1, 0, levels[random.Next(levels.Length)], (GearRarity)random.Next(1, 5))).ToList();
            var capacity = pieces.Aggregate(default(GearCapacity), (sum, p) => sum + GearCapacity.OfPiece(p.Slot, p.ItemLevel, p.Rarity));
            var counts = GearFit.Kinds.ToDictionary(k => k, _ => random.Next(3));

            var best = BestRating(pieces, 0, GearFit.Kinds.Select(k => counts[k]).ToArray(), 0);

            Assert.Equal(best != null, GearFit.Fits(k => counts[k], capacity));
            if (best != null) Assert.Equal(best, GearFit.StatEnchantRating(k => counts[k], capacity, k => counts[k]));
        }
    }

    private static int? BestRating(IReadOnlyList<GearPiece> pieces, int at, int[] left, int rating)
    {
        if (at == pieces.Count) return left.All(c => c == 0) ? rating : null;
        var piece = pieces[at];
        int? best = null;
        void Place(int kindIndex, int slots, int[] rest, int placedRating)
        {
            if (kindIndex == GearFit.Kinds.Count)
            {
                if (BestRating(pieces, at + 1, rest, placedRating) is { } found) best = Math.Max(best ?? 0, found);
                return;
            }
            var kind = GearFit.Kinds[kindIndex];
            var armor = piece.Slot is GearSlot.Head or GearSlot.Chest;
            var first = kind switch { EnchantSlot.StatEnchants => 0, EnchantSlot.Gems => 75, EnchantSlot.Glyphs => 120, EnchantSlot.Sigils => 210, _ => 240 };
            var most = piece.ItemLevel >= first && (armor || kind is EnchantSlot.StatEnchants or EnchantSlot.Gems) ? Math.Min(2, Math.Min(slots, rest[kindIndex])) : 0;
            for (var count = 0; count <= most; count++)
            {
                var after = (int[])rest.Clone();
                after[kindIndex] -= count;
                var each = piece.ItemLevel >= 300 ? 6 : piece.ItemLevel >= 150 ? 5 : 4;
                Place(kindIndex + 1, slots - count, after, placedRating + (kind == EnchantSlot.StatEnchants ? count * each : 0));
            }
        }
        Place(0, piece.Rarity switch { GearRarity.Rare => 1, GearRarity.Epic => 2, GearRarity.Regal => 3, _ => 0 }, left, rating);
        return best;
    }

    [Fact]
    public void Gear_Of_A_Lower_Item_Level_Lowers_The_Rating_Of_The_Stat_Enchants_And_The_Reverse_Change_Restores_It()
    {
        var build = WinterReset();
        var before = build.StatEnchants.Sum(e => e.Rank);
        var enchants = new BuildModifiers(build).Used(EnchantSlot.StatEnchants);
        Assert.Equal(enchants * 6, before);
        IReadOnlyList<GearPiece> low = [.. build.Gear.Select(p => GearItem.Find("Rime", p.ItemId)!.Legendary ? p : p with { ItemLevel = 285, Tempers = 4 })];

        var lowered = new BuildChange(Gear: low).ApplyTo(build);
        var restored = new BuildChange(Gear: build.Gear).ApplyTo(lowered);

        Assert.Equal(enchants * 5, lowered.StatEnchants.Sum(e => e.Rank));
        Assert.Equal(enchants, new BuildModifiers(lowered).Used(EnchantSlot.StatEnchants));
        Assert.Equal(build.StatEnchants.Select(e => e.Rank), restored.StatEnchants.Select(e => e.Rank));
    }

    [Fact]
    public void Stat_Enchants_On_Gear_Below_Item_Level_150_Have_4_Rating_For_Each_Count_Set_Or_Changed()
    {
        var build = BuildEditor.NewBuild("Rime");
        build.WearGear([.. GearSlots.All.Where(s => GearSlots.Kind(s) is not (GearKind.Weapon or GearKind.Ring or GearKind.Relic))
            .Select(s => new GearPiece(s, GearItem.Of("Rime").First(i => i.Kind == GearSlots.Kind(s) && !i.Legendary).Id, 0, 135, GearRarity.Regal)),
            new GearPiece(GearSlot.Ring1, 5939, 0, 135, GearRarity.Regal), new GearPiece(GearSlot.Ring2, 5938, 0, 135, GearRarity.Regal),
            new GearPiece(GearSlot.Relic1, 5926, 0, 135, GearRarity.Regal), new GearPiece(GearSlot.Relic2, 5921, 0, 135, GearRarity.Regal),
            new GearPiece(GearSlot.Weapon, 5984, 0, 150, GearRarity.Uncommon)]);
        var editor = new BuildEditor(build);
        editor.SetStatEnchantCount(StatEnchant.Find(66)!, 3);
        editor.SetStatEnchantCount(StatEnchant.Find(65)!, 5);
        Assert.Equal([12.0, 20.0], new[] { editor.StatEnchantRating(66), editor.StatEnchantRating(65) });
        editor.SetStatEnchantCount(StatEnchant.Find(65)!, 1);
        Assert.Equal([12.0, 4.0], new[] { editor.StatEnchantRating(66), editor.StatEnchantRating(65) });

        var changed = new BuildChange(Modifiers: [new(new Modifier(ModifierKind.StatEnchant, 66), -2)]).ApplyTo(build);
        Assert.Equal([4, 4], changed.StatEnchants.Select(e => e.Rank));
    }

    [Fact]
    public void The_Item_Level_And_Rarity_Are_On_A_Line_When_They_Differ_From_The_Top_Drop()
    {
        const string gear = """
            relic1=orb_of_inner_seas,id=5926,tempers=2,ilvl=165,rarity=rare
            head=bonebleached_headwrap,id=5885,tempers=3,ilvl=240
            ring1=salted_patina_loop,id=5939,tempers=8
            bag=bonebleached_headwrap,id=5885,tempers=5,rarity=epic
            """;
        var build = Rime(gear);
        var text = new SimcProfile(build, "").Format().ReplaceLineEndings("\n");

        Assert.Equal(new GearPiece(GearSlot.Relic1, 5926, 2, 165, GearRarity.Rare), build.Gear.Single(p => p.Slot == GearSlot.Relic1));
        Assert.Equal(new GearPiece(GearSlot.Head, 5885, 3, 240, GearRarity.Regal), build.Gear.Single(p => p.Slot == GearSlot.Head));
        Assert.Equal(new GearPiece(GearSlot.Ring1, 5939, 8, 315, GearRarity.Regal), build.Gear.Single(p => p.Slot == GearSlot.Ring1));
        Assert.Equal([new BagItem(5885, 5, 315, GearRarity.Epic)], build.Bag);
        foreach (var line in gear.ReplaceLineEndings("\n").Split('\n')) Assert.Contains(line + "\n", text);
        Assert.DoesNotContain("primary_stat=", text);
        Assert.Equal(build.Gear.ToHashSet(), SimcProfile.Parse(text).Build.Gear.ToHashSet());
    }

    [Theory]
    [InlineData("head=bonebleached_headwrap,id=5885,ilvl=250", "item levels 15 to 315 in steps of 15, not 250")]
    [InlineData("head=bonebleached_headwrap,id=5885,ilvl=330", "item levels 15 to 315")]
    [InlineData("ring1=salted_patina_loop,id=5939,ilvl=30", "item levels 45 to 315")]
    [InlineData("relic1=orb_of_inner_seas,id=5926,ilvl=90", "item levels 105 to 315")]
    [InlineData("head=bonebleached_headwrap,id=5885,rarity=legendary", "rarities uncommon, rare, epic, regal, not 'legendary'")]
    [InlineData("head=bonebleached_headwrap,id=5885,rarity=heroic", "not 'heroic'")]
    [InlineData("head=bonebleached_headwrap,id=5885,tempers=7,rarity=epic", "takes 0 to 6 tempers")]
    [InlineData("chest=x,id=5898,ilvl=135", null)]
    public void A_Line_With_A_Drop_The_Data_Lacks_Is_An_Error(string line, string? problem)
    {
        var error = Assert.ThrowsAny<FormatException>(() => Rime(line + "\n"));
        if (problem != null) Assert.Contains(problem, error.Message);
    }

    [Fact]
    public void A_Share_Link_Has_The_Item_Levels_And_Rarities_And_The_Link_Of_Top_Drops_Has_The_Version_Before()
    {
        var build = WinterReset();
        var top = BuildShareLink.Code(build);
        build.WearGear([.. build.Gear.Select(p => p.Slot == GearSlot.Head ? p with { ItemLevel = 240, Rarity = GearRarity.Epic, Tempers = 3 } : p)]);
        var link = BuildShareLink.Create("https://simfelldev.github.io/", build);

        Assert.Equal(build.Gear, BuildShareLink.TryRead(link)!.Gear);
        Assert.NotEqual(top, BuildShareLink.Code(build));
        Assert.StartsWith("Y", top);
        Assert.All(BuildShareLink.FromCode(top).Gear, p => Assert.Equal(new GearPiece(p.Slot, p.ItemId, p.Tempers), p));
    }

    [Fact]
    public void A_Piece_Round_Trips_Through_Json_And_One_Saved_With_No_Item_Level_Has_Its_Top_Drop()
    {
        var piece = new GearPiece(GearSlot.Head, 5885, 3, 240, GearRarity.Epic);
        Assert.Equal(piece, JsonSerializer.Deserialize<GearPiece>(JsonSerializer.Serialize(piece)));
        Assert.Equal(new GearPiece(GearSlot.Head, 5899, 0, 360, GearRarity.Legendary), JsonSerializer.Deserialize<GearPiece>("""{"Slot":0,"ItemId":5899,"Tempers":0}"""));
        Assert.Equal(new BagItem(5885, 8, 315, GearRarity.Regal), JsonSerializer.Deserialize<BagItem>("""{"ItemId":5885,"Tempers":8}"""));
    }

    [Fact]
    public void Two_Combinations_Of_The_Same_Stats_With_Different_Modifier_Slots_Are_Two_Candidates()
    {
        GearPiece[] heads = [new(GearSlot.Head, 5885, 0, 240, GearRarity.Regal), new(GearSlot.Head, 5885, 0, 240, GearRarity.Epic)];
        BagSelection Of(params GearPiece[] options) => new(new Dictionary<GearSlot, IReadOnlyList<GearPiece>> { [GearSlot.Head] = options }, 1) { Hero = "Rime" };

        Assert.Equal(2, BagCombinations.Distinct(Of(heads), armorCounts: true).Count);
        Assert.Equal(2, Assert.Single(BagCombinations.Distinct(Of(heads[0], heads[0]), armorCounts: true)).Combinations);
    }

    [Fact]
    public void The_Gear_Worn_Is_One_Of_The_Combinations_Of_A_Bag_With_Several_Item_Levels_And_Rarities()
    {
        var build = WinterReset();
        var worn = build.Gear.Single(p => p.Slot == GearSlot.Back);
        foreach (var (number, item) in GearItem.Of("Rime").Where(i => i.Kind is GearKind.Back or GearKind.Ring && build.Gear.All(p => p.ItemId != i.Id)).Take(4).Index())
            build.AddToBag(new BagItem(item.Id, 1, 150 + 45 * number, (GearRarity)(1 + number)));
        var selection = BagSelection.For(build, new HashSet<int>(), new HashSet<GearSlot>(), 1);
        var keys = new CombinationKeys(selection, armorCounts: true);

        var same = Assert.Single(BagCombinations.Distinct(selection, armorCounts: true), c => keys.Of(c) == keys.Worn);
        Assert.Equal(build.Gear.OrderBy(p => p.Slot), same.Pieces(selection));
        Assert.Contains(worn, selection.Options[GearSlot.Back]);
    }

    [Fact]
    public void The_Copies_Of_An_Item_At_Two_Drops_Are_Options_When_Neither_Is_At_Least_The_Other()
    {
        var build = WinterReset();
        var head = GearItem.Of("Rime").First(i => i.Kind == GearKind.Head && !i.Legendary);
        build.WearGear([new GearPiece(GearSlot.Head, head.Id, 4, 300, GearRarity.Regal)]);
        build.AddToBag(new BagItem(head.Id, 6, 315, GearRarity.Epic));
        IReadOnlyList<GearPiece> Options() => BagSelection.For(build, new HashSet<int>(), new HashSet<GearSlot>(), 1).Options[GearSlot.Head];
        Assert.Equal([build.Gear[0], build.Bag[0].In(GearSlot.Head)], Options());

        build.AddToBag(new BagItem(head.Id, 4, 315, GearRarity.Regal));
        Assert.Equal([build.Bag[0].In(GearSlot.Head)], Options());
    }

    [Fact]
    public void A_Drop_Of_The_Worn_Item_At_A_Lower_Item_Level_Is_A_Candidate_With_The_Modifiers_Its_Slots_Add()
    {
        var build = WinterReset();
        var worn = build.Gear.First(p => p.Slot == GearSlot.Feet);
        var item = GearItem.Find("Rime", worn.ItemId)!;
        IReadOnlyDictionary<Modifier, double> values = BuildModifiers.Options("Rime").ToDictionary(o => o.Key, _ => 1.0);
        Assert.Empty(DropCandidates.Of(build, DungeonRun.Default, [item], null, 1, values).Rows);

        var rare = new BuildChange(Gear: [.. build.Gear.Where(p => p != worn), worn with { ItemLevel = 240, Rarity = GearRarity.Rare, Tempers = 3 }]).ApplyTo(build);
        rare = new BuildChange(Modifiers: new BuildModifiers(rare).ToFit(GearCapacity.Of(rare), values, fill: true)).ApplyTo(rare);
        var row = Assert.Single(DropCandidates.Of(rare, DungeonRun.Default, [item], null, 1, values).Rows);

        Assert.Equal(new GearPiece(GearSlot.Feet, item.Id, 8), row.Change.Gear!.Single(p => p.Slot == GearSlot.Feet));
        Assert.Equal(2, row.Change.Modifiers!.Sum(m => m.Count));
    }

    [Fact]
    public void The_Editor_Keeps_The_Most_Tempers_Across_Item_Levels_And_Gives_Items_Of_Another_Rarity_Their_Top_Drop()
    {
        var editor = new BuildEditor(WinterReset());
        var worn = editor.Piece(GearSlot.Feet)!;
        Assert.Equal(8, worn.Tempers);

        editor.SetItemLevel(GearSlot.Feet, 240, GearRarity.Epic);
        Assert.Equal(worn with { ItemLevel = 240, Rarity = GearRarity.Epic, Tempers = 3 }, editor.Piece(GearSlot.Feet));
        editor.SetItemLevel(GearSlot.Feet, 315, GearRarity.Epic);
        Assert.Equal(6, editor.Piece(GearSlot.Feet)!.Tempers);
        editor.SetTempers(GearSlot.Feet, 5);
        editor.SetItemLevel(GearSlot.Feet, 315, GearRarity.Regal);
        Assert.Equal(worn with { Tempers = 5 }, editor.Piece(GearSlot.Feet));

        editor.SetItemLevel(GearSlot.Head, 240, GearRarity.Epic);
        editor.Wear(GearSlot.Head, 5899);
        Assert.Equal(new GearPiece(GearSlot.Head, 5899, 0, 360, GearRarity.Legendary), editor.Piece(GearSlot.Head));
        editor.SetItemLevel(GearSlot.Head, 270, GearRarity.Legendary);
        Assert.Equal(270, editor.Piece(GearSlot.Head)!.ItemLevel);
    }

    [Fact]
    public void A_Bag_Items_Item_Level_And_Rarity_Change_In_The_Bag()
    {
        var editor = new BuildEditor(WinterReset());
        editor.AddToBag(5885, 8);
        editor.SetBagItemLevel(5885, 180, GearRarity.Rare);
        Assert.Equal(new BagItem(5885, 3, 180, GearRarity.Rare), editor.InBag(5885));
        editor.SetBagTempers(5885, 9);
        Assert.Equal(3, editor.InBag(5885)!.Tempers);
    }

    [Fact]
    public void A_Necklace_Below_Item_Level_180_In_The_Bag_Takes_The_Protective_Enchants_Away()
    {
        var build = WinterReset();
        var neck = build.Gear.First(p => p.Slot == GearSlot.Neck);
        Assert.Equal(3, new BuildModifiers(build).Used(EnchantSlot.Protective));
        build.AddToBag(new BagItem(GearItem.Of("Rime").First(i => i.Kind == GearKind.Neck && i.Id != neck.ItemId).Id, 1, 90, GearRarity.Regal));
        var selection = BagSelection.For(build, new HashSet<int>(), GearSlots.All.Where(s => s != GearSlot.Neck).ToHashSet(), 1);

        var changes = BagCombinations.Distinct(selection, armorCounts: false).Select(c => c.ToChange(selection, build, new Dictionary<Modifier, double>())).ToList();
        var low = Assert.Single(changes, c => c.Gear!.All(p => p != neck));

        Assert.Equal(0, new BuildModifiers(low.ApplyTo(build)).Used(EnchantSlot.Protective));
        Assert.Null(Assert.Single(changes, c => c != low).ProtectiveEnchantIds);
    }
}
