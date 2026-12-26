using System.Text.Json.Nodes;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests;

public class GearTests
{
    private const string Combatant = """
        {
          "gear": [
            { "id": 5885, "quality": 5, "itemLevel": 315, "upgrades": 6, "maxUpgrades": 8 },
            { "id": 5898, "quality": 6, "itemLevel": 360, "upgrades": 0, "maxUpgrades": 0 },
            { "id": 5932, "quality": 5, "itemLevel": 315, "upgrades": 8, "maxUpgrades": 8 },
            { "id": 5942, "quality": 5, "itemLevel": 315, "upgrades": 8, "maxUpgrades": 8 },
            { "id": 5926, "quality": 5, "itemLevel": 315, "upgrades": 8, "maxUpgrades": 8 },
            { "id": 5924, "quality": 5, "itemLevel": 315, "upgrades": 3, "maxUpgrades": 8 },
            { "id": 5984, "quality": 5, "itemLevel": 315, "upgrades": 8, "maxUpgrades": 8 },
            { "id": 5815, "quality": 0, "itemLevel": 0, "upgrades": 0, "maxUpgrades": 0 }
          ]
        }
        """;

    private static CharacterBuild Read() => CharacterReader.FromCombatantInfo(JsonNode.Parse(Combatant)!.AsObject(), "player", "Rime");

    [Fact]
    public void A_Log_Gives_Each_Item_In_Its_Slot_With_Its_Tempers()
    {
        var gear = Read().Gear.ToDictionary(p => p.Slot);

        Assert.Equal(new GearPiece(GearSlot.Head, 5885, 6), gear[GearSlot.Head]);
        Assert.Equal(new GearPiece(GearSlot.Chest, 5898, 0), gear[GearSlot.Chest]);
        Assert.Equal(5932, gear[GearSlot.Ring1].ItemId);
        Assert.Equal(5942, gear[GearSlot.Ring2].ItemId);
        Assert.Equal(5926, gear[GearSlot.Relic1].ItemId);
        Assert.Equal(5924, gear[GearSlot.Relic2].ItemId);
        Assert.Equal(3, gear[GearSlot.Relic2].Tempers);
        Assert.Equal(new GearPiece(GearSlot.Weapon, 5984, 8), gear[GearSlot.Weapon]);
        Assert.Equal(7, gear.Count);
    }

    [Fact]
    public void A_Temper_Adds_One_To_Each_Stat_And_The_Stamina_Per_Temper_To_Stamina()
    {
        var headwrap = GearItem.Find("Rime", 5885)!;
        Assert.Equal(2, headwrap.StaminaPerTemper);
        Assert.Equal(new GearStats(22, 7, 11, 0, 0, 5), headwrap.StatsAt(0));
        Assert.Equal(new GearStats(38, 15, 19, 0, 0, 13), headwrap.StatsAt(8));
        Assert.Equal(headwrap.StatsAt(8), headwrap.StatsAt(12));
        var helm = GearItem.Find("Rime", 5899)!;
        Assert.Equal(helm.StatsAt(0), helm.StatsAt(8));
    }

    [Fact]
    public void A_Profile_Keeps_The_Gear_And_Its_Tempers()
    {
        var build = Read();
        var text = new SimcProfile(build, "").Format();
        Assert.Contains("head=bonebleached_headwrap,id=5885,tempers=6", text);
        Assert.Contains("relic2=orb_of_gathering_storms,id=5924,tempers=3", text);
        Assert.Contains("weapon=ashas_chronoshift_spire,id=5984,tempers=8", text);

        var read = SimcProfile.Parse(text).Build;
        Assert.Equal(build.Gear.OrderBy(p => p.Slot), read.Gear.OrderBy(p => p.Slot));
    }

    [Fact]
    public void A_Profile_Line_Names_Its_Item()
    {
        var text = "rime=\"x\"\nhead=icicled_circlet,id=5885,tempers=8\n";
        Assert.Contains("is bonebleached_headwrap", Assert.ThrowsAny<FormatException>(() => SimcProfile.Parse(text)).Message);
    }

    [Fact]
    public void A_Weapon_Line_With_An_Item_Id_Takes_The_Items_Weapon_And_Ignores_Its_Name()
    {
        var build = SimcProfile.Parse("mara=\"x\"\nweapon=sahrils_arms,id=5982,tempers=8\n").Build;
        Assert.Equal(GearItem.Find("Mara", 5982)!.WeaponAbilityId, build.WeaponAbilityId);
        Assert.Contains(new GearPiece(GearSlot.Weapon, 5982, 8), build.Gear);
    }

    [Fact]
    public void A_Weapon_Line_Without_An_Item_Id_Takes_The_Weapon_Of_Its_Name()
    {
        var build = SimcProfile.Parse("mara=\"x\"\nweapon=sahrils_wrath\n").Build;
        Assert.Equal(GearItem.Find("Mara", 5982)!.WeaponAbilityId, build.WeaponAbilityId);
        Assert.Contains("no weapon 'sahrils_arms'", Assert.ThrowsAny<FormatException>(() => SimcProfile.Parse("mara=\"x\"\nweapon=sahrils_arms\n")).Message);
    }

    [Fact]
    public void A_Weapon_Line_Item_Id_Is_The_Heroes_Weapon()
    {
        Assert.Contains("Mara has no item 5981", Assert.ThrowsAny<FormatException>(() => SimcProfile.Parse("mara=\"x\"\nweapon=sahrils_wrath,id=5981\n")).Message);
    }

    [Fact]
    public void A_Share_Link_Keeps_The_Gear_And_Its_Tempers()
    {
        var build = Read();
        var read = BuildShareLink.TryRead(BuildShareLink.Create("https://simfelldev.github.io/", build))!;
        Assert.Equal(build.Gear.OrderBy(p => p.Slot), read.Gear);
    }

    [Fact]
    public void Picking_Gear_Makes_The_Stats_The_Items_Summed()
    {
        var editor = new BuildEditor(BuildEditor.NewBuild("Rime"));
        editor.Wear(GearSlot.Head, 5885);
        editor.Wear(GearSlot.Relic1, 5926);
        editor.Wear(GearSlot.Weapon, 5984);

        var expected = GearItem.Find("Rime", 5885)!.StatsAt(8) + GearItem.Find("Rime", 5926)!.StatsAt(8) + GearItem.Find("Rime", 5984)!.StatsAt(8);
        Assert.Equal(expected, Stats(editor.Build));
        Assert.Equal(5926, editor.Build.Relic1ItemId);
        Assert.Equal(GearItem.Find("Rime", 5984)!.WeaponAbilityId, editor.Build.WeaponAbilityId);

        editor.SetTempers(GearSlot.Head, 6);
        Assert.Equal(expected + new GearStats(-4, -2, -2, 0, 0, -2), Stats(editor.Build));

        editor.Wear(GearSlot.Chest, 5898);
        Assert.Equal([5898], editor.Build.LegendaryItemIds);
        editor.Wear(GearSlot.Weapon, null);
        Assert.Equal(0, editor.Build.WeaponAbilityId);
        Assert.Null(editor.Item(GearSlot.Weapon));
    }

    [Fact]
    public void A_Profile_With_Gear_And_No_Stat_Line_Has_The_Items_Stats_Summed()
    {
        var build = SimcProfile.Parse("rime=\"x\"\nhead=bonebleached_headwrap,id=5885,tempers=8\nrelic1=orb_of_inner_seas,id=5926,tempers=8\n").Build;

        Assert.Equal(new GearStats(38, 15, 19, 0, 0, 13) + GearItem.Find("Rime", 5926)!.StatsAt(8), Stats(build));
    }

    [Fact]
    public void A_Stat_Line_Before_The_Gear_Gives_Way_To_The_Gear_And_One_After_It_Overrides_Its_Stat_Alone()
    {
        const string head = "head=bonebleached_headwrap,id=5885,tempers=8\n";

        var before = SimcProfile.Parse("rime=\"x\"\nprimary_stat=500\ncrit_rating=300\narmor=600\n" + head).Build;
        Assert.Equal(new GearStats(38, 15, 19, 0, 0, 13), Stats(before));
        Assert.Equal(83, before.SheetArmor());

        var after = SimcProfile.Parse("rime=\"x\"\n" + head + "crit_rating=300\n").Build;
        Assert.Equal(new GearStats(38, 15, 300, 0, 0, 13), Stats(after));
        Assert.Equal(600, SimcProfile.Parse("rime=\"x\"\n" + head + "armor=600\n").Build.SheetArmor());
    }

    [Theory]
    [InlineData("Meiko", 5843, 109)]
    [InlineData("Sylvie", 5874, 55)]
    [InlineData("Sylvie", 5974, 100)]
    [InlineData("Meiko", 6004, 51)]
    [InlineData("Meiko", 5987, 0)]
    [InlineData("Xavian", 5987, 0)]
    [InlineData("Helena", 5987, 303)]
    public void An_Items_Armor_Equals_The_Armor_Attribute_Of_Its_Logged_Copies(string hero, int itemId, int armor) =>
        Assert.Equal(armor, GearItem.Find(hero, itemId)!.Armor);

    [Fact]
    public void Helenas_Weapon_Has_Armor_And_No_Other_Heros_Does() =>
        Assert.Equal(["Helena"], BuildHeroes.Names.Where(h => GearItem.Of(h).Any(i => i.Kind == GearKind.Weapon && i.Armor > 0)));

    [Theory]
    [InlineData("helena", 1364)]
    [InlineData("xavian", 1064)]
    public void A_Tanks_Worn_Armor_Before_The_Oak_Equals_The_Logged_Pieces_Sum(string hero, double armor)
    {
        var build = SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", $"winter-reset_{hero}.simc")).Build;

        Assert.Equal(armor, build.Gear.Sum(p => GearItem.Find(build.Hero, p.ItemId)!.Armor));
    }

    [Theory]
    [InlineData("", 83, 83)]
    [InlineData("gems=diamond:1000\n", 203, 203)]
    [InlineData("protective_enchant=the_oak:1\n", 103.75, 83)]
    [InlineData("gems=diamond:1000\nprotective_enchant=the_oak:1\n", 253.75, 203)]
    public void Armor_Is_The_Items_Armor_And_Stoics_Teachings_Times_The_Oak(string lines, double sheet, double hero)
    {
        var build = SimcProfile.Parse("rime=\"x\"\nhead=bonebleached_headwrap,id=5885,tempers=8\n" + lines).Build;

        Assert.Equal(sheet, build.SheetArmor());
        Assert.Equal(hero, HeroImporter.Import(build).Stats.Armor);
        Assert.DoesNotContain("armor=", new SimcProfile(build, "").Format());
    }

    [Fact]
    public void A_Profile_Writes_The_Stat_Lines_That_Differ_From_The_Gear_After_The_Gear()
    {
        var build = SimcProfile.Parse("rime=\"x\"\nhead=bonebleached_headwrap,id=5885,tempers=8\ncrit_rating=300\n").Build;

        var text = new SimcProfile(build, "").Format();

        Assert.DoesNotContain("primary_stat=", text);
        Assert.True(text.IndexOf("crit_rating=300", StringComparison.Ordinal) > text.IndexOf("head=", StringComparison.Ordinal));
        Assert.Equal(Stats(build), Stats(SimcProfile.Parse(text).Build));
    }

    private static GearStats Stats(CharacterBuild build) =>
        new((int)build.Stamina, (int)build.PrimaryStat, (int)build.CritRating, (int)build.ExpertiseRating, (int)build.HasteRating, (int)build.SpiritRating);
}
