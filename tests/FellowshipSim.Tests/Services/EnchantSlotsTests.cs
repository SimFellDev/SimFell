using FellowshipSim.Core.Customization.StatEnchants;
using System.Text.Json.Nodes;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests.Services;

public class EnchantSlotsTests
{
    private static BuildEditor NewEditor() => new(BuildEditor.NewBuild("Rime"));

    private static readonly GearCapacity NoGear = new(6, 7, Weapon: false);

    private static readonly GearCapacity NoGearWithWeapon = NoGear with { Weapon = true };

    [Fact]
    public void Each_Kind_Stops_Where_The_Gear_Has_No_Slot_Left_For_It()
    {
        var editor = NewEditor();
        foreach (var glyph in editor.Catalog.Glyphs) editor.SetGlyphRank(glyph, glyph.MaxRank);
        Assert.Equal(12, editor.Used(EnchantSlot.Glyphs));

        foreach (var color in BuildCatalog.GemColors) editor.SetGearBonuses(color, 10);
        Assert.Equal(14 + 6, editor.Used(EnchantSlot.Gems));
        Assert.Equal(32, editor.UsedTotal);
        var aspect = editor.Catalog.Aspects[0];
        editor.SetAugmentationRank(aspect, aspect.MaxRank);
        Assert.Equal(0, editor.AugmentationRank(aspect.Id));
        Assert.Equal(0, editor.Room(EnchantSlot.Sigils));
        Assert.Equal(7, editor.Room(EnchantSlot.StatEnchants));
        Assert.True(editor.FitsGear);
        foreach (var protectiveEnchant in editor.Catalog.ProtectiveEnchants.Take(3)) Assert.True(editor.ToggleProtectiveEnchant(protectiveEnchant));
        Assert.False(editor.ToggleProtectiveEnchant(editor.Catalog.ProtectiveEnchants[3]));
    }

    private static Func<EnchantSlot, int> Counts(int aspects = 0, int sigils = 0, int glyphs = 0, int stats = 0, int gems = 0) => slot => slot switch
    {
        EnchantSlot.Aspects => aspects,
        EnchantSlot.Sigils => sigils,
        EnchantSlot.Glyphs => glyphs,
        EnchantSlot.StatEnchants => stats,
        _ => gems,
    };

    [Fact]
    public void Each_Kind_Alone_Fills_Two_Slots_Of_Every_Piece_That_Takes_It()
    {
        Assert.True(GearFit.Fits(Counts(aspects: 12), NoGear));
        Assert.False(GearFit.Fits(Counts(aspects: 13), NoGear));
        Assert.True(GearFit.Fits(Counts(stats: 26), NoGear));
        Assert.True(GearFit.Fits(Counts(gems: 26), NoGear));
        Assert.Equal(12, GearFit.Room(EnchantSlot.Glyphs, Counts(), NoGear));
        Assert.Equal(26 + 2, GearFit.Room(EnchantSlot.StatEnchants, Counts(), NoGearWithWeapon));
    }

    [Fact]
    public void Stat_Enchants_And_Gems_Fill_The_Other_Pieces_First()
    {
        var full = Counts(aspects: 12, sigils: 6, stats: 14, gems: 7);
        Assert.True(GearFit.Fits(full, NoGear));
        Assert.All(GearFit.Kinds, k => Assert.Equal(0, GearFit.Room(k, full, NoGear)));

        var oneGemOff = Counts(aspects: 12, sigils: 6, stats: 14, gems: 6);
        Assert.Equal(1, GearFit.Room(EnchantSlot.Gems, oneGemOff, NoGear));
        Assert.Equal(0, GearFit.Room(EnchantSlot.Aspects, oneGemOff, NoGear));
        Assert.Equal(0, GearFit.Room(EnchantSlot.StatEnchants, oneGemOff, NoGear));

        Assert.False(GearFit.Fits(Counts(aspects: 12, stats: 26), NoGear));
        Assert.Equal(20, GearFit.Room(EnchantSlot.StatEnchants, Counts(aspects: 12), NoGear));
    }

    [Fact]
    public void A_Weapons_Tree_Holds_An_Aspect_Two_Sigils_And_Two_Stat_Enchants_First()
    {
        var editor = NewEditor();
        editor.Weapon = editor.Catalog.Weapons[0].Id;
        var aspect = editor.Catalog.Aspects[0];
        editor.SetAugmentationRank(aspect, 1);
        Assert.Equal(1, editor.WeaponUsed(EnchantSlot.Aspects));
        Assert.Equal(0, editor.GearUsed(EnchantSlot.Aspects));
        editor.SetAugmentationRank(aspect, 3);
        Assert.Equal(1, editor.WeaponUsed(EnchantSlot.Aspects));
        Assert.Equal(2, editor.GearUsed(EnchantSlot.Aspects));
        Assert.Equal(13 - 3, editor.Room(EnchantSlot.Aspects));
    }

    [Fact]
    public void A_Weapons_Two_Stat_Enchants_Are_Different_Ones()
    {
        var editor = NewEditor();
        editor.Weapon = editor.Catalog.Weapons[0].Id;
        var first = StatEnchant.All[0];
        editor.SetStatEnchantCount(first, 40);
        Assert.Equal(27, editor.StatEnchantCount(first.Id));
        Assert.Equal(1, editor.WeaponUsed(EnchantSlot.StatEnchants));
        Assert.Equal(0, editor.Room(EnchantSlot.StatEnchants, first.Id));
        Assert.Equal(1, editor.Room(EnchantSlot.StatEnchants, StatEnchant.All[1].Id));
        editor.SetStatEnchantCount(StatEnchant.All[1], 1);
        Assert.Equal(28, editor.Used(EnchantSlot.StatEnchants));
        Assert.True(editor.FitsGear);
    }

    [Fact]
    public void A_Weapons_Two_Sigils_Are_Different_Ones()
    {
        static int OneSigil(EnchantSlot kind) => kind == EnchantSlot.Sigils ? 1 : 0;
        static int TwoSigils(EnchantSlot kind) => kind == EnchantSlot.Sigils ? 2 : 0;
        Assert.True(GearFit.Fits(Counts(sigils: 13), NoGearWithWeapon, OneSigil));
        Assert.False(GearFit.Fits(Counts(sigils: 14), NoGearWithWeapon, OneSigil));
        Assert.True(GearFit.Fits(Counts(sigils: 14), NoGearWithWeapon, TwoSigils));
        Assert.Equal(0, GearFit.Room(EnchantSlot.Sigils, Counts(sigils: 13), NoGearWithWeapon, OneSigil, another: false));
        Assert.Equal(1, GearFit.Room(EnchantSlot.Sigils, Counts(sigils: 13), NoGearWithWeapon, OneSigil, another: true));
    }

    [Fact]
    public void A_Weapon_Adds_Two_Sigils_Two_Stat_Enchants_And_An_Aspect()
    {
        var editor = NewEditor();
        Assert.Equal(26, editor.Limit(EnchantSlot.StatEnchants));
        Assert.Equal(12, editor.Limit(EnchantSlot.Aspects));
        Assert.Equal(12, editor.Limit(EnchantSlot.Sigils));
        Assert.Equal(39, editor.TotalLimit);
        editor.Weapon = editor.Catalog.Weapons[0].Id;
        Assert.Equal(28, editor.Limit(EnchantSlot.StatEnchants));
        Assert.Equal(13, editor.Limit(EnchantSlot.Aspects));
        Assert.Equal(14, editor.Limit(EnchantSlot.Sigils));
        Assert.Equal(44, editor.TotalLimit);
        Assert.Equal(12, editor.Limit(EnchantSlot.Glyphs));
        Assert.Equal(26, editor.Limit(EnchantSlot.Gems));
    }

    [Fact]
    public void Stat_Enchants_Count_Six_Rating_Each_And_Keep_A_Logs_Rating()
    {
        var editor = NewEditor();
        var enchant = StatEnchant.All[0];
        editor.SetStatEnchantCount(enchant, 3);
        Assert.Equal(18, editor.StatEnchantRating(enchant.Id));
        Assert.Equal(3, editor.Used(EnchantSlot.StatEnchants));

        editor.SetStatEnchantRating(enchant, 29);
        Assert.Equal(5, editor.StatEnchantCount(enchant.Id));
        editor.SetStatEnchantCount(enchant, 5);
        Assert.Equal(29, editor.StatEnchantRating(enchant.Id));

        editor.SetStatEnchantCount(StatEnchant.All[1], 40);
        Assert.Equal(26, editor.Used(EnchantSlot.StatEnchants));
    }

    private const string Combatant = """
        {
          "intellect": 300,
          "gear": [
            { "id": 5906, "quality": 5, "traits": [ { "id": 3000067, "rank": 6, "name": "Banshee's Cunning" } ] },
            { "id": 5965, "quality": 5, "traits": [ { "id": 3000067, "rank": 6, "name": "Banshee's Cunning" }, { "id": 3000068, "rank": 12, "name": "Sphinx's Cunning" } ] },
            { "id": 5974, "quality": 5, "traits": [ { "id": 3000067, "rank": 10, "name": "Banshee's Cunning" } ] }
          ],
          "weaponTraits": [ { "id": 3000067, "level": 1, "points": 1 } ]
        }
        """;

    [Fact]
    public void A_Logs_Stat_Enchants_Count_As_The_Log_Has_Them_And_Keep_That_In_A_Profile()
    {
        var build = CharacterReader.FromCombatantInfo(JsonNode.Parse(Combatant)!.AsObject(), "neteX", "Rime");
        var editor = new BuildEditor(build);
        var banshee = StatEnchant.Find(67)!;
        var sphinx = StatEnchant.Find(68)!;
        Assert.Equal(28, editor.StatEnchantRating(banshee.Id));
        Assert.Equal(5, editor.StatEnchantCount(banshee.Id));
        Assert.Equal(12, editor.StatEnchantRating(sphinx.Id));
        Assert.Equal(2, editor.StatEnchantCount(sphinx.Id));
        Assert.Equal(7, editor.Used(EnchantSlot.StatEnchants));

        var read = new BuildEditor(SimcProfile.Parse(new SimcProfile(build, "").Format()).Build);
        Assert.Equal(5, read.StatEnchantCount(banshee.Id));
        Assert.Equal(2, read.StatEnchantCount(sphinx.Id));

        editor.SetStatEnchantCount(banshee, 2);
        Assert.Equal(12, editor.StatEnchantRating(banshee.Id));
        Assert.Equal(2, editor.StatEnchantCount(banshee.Id));
        editor.SetStatEnchantRating(sphinx, 13);
        Assert.Equal(3, editor.StatEnchantCount(sphinx.Id));
    }
}
