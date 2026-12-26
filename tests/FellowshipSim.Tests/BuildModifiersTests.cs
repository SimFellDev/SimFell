using FellowshipSim.Core;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests;

public class BuildModifiersTests
{
    private const int CritExpertise = 65, CritHaste = 66, CritSpirit = 67;

    private const int Headwrap = 5885, HeadLegendary = 5899, ChestLegendary = 5898, LegsLegendary = 5900, Staff = 5984;

    private static readonly Dictionary<Modifier, double> NoValues = [];

    public static TheoryData<string> Heroes => [.. Catalog.Heroes.Keys];

    private static CharacterBuild WinterReset(string hero) =>
        SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", $"winter-reset_{hero.ToLowerInvariant()}.simc")).Build;

    private static CharacterBuild Wearing(params GearPiece[] gear)
    {
        var build = BuildEditor.NewBuild("Rime");
        build.WearGear(gear);
        return build;
    }

    private static readonly GearPiece[] Legendaries =
        [new(GearSlot.Head, HeadLegendary, 0), new(GearSlot.Chest, ChestLegendary, 0), new(GearSlot.Legs, LegsLegendary, 0)];

    private static CharacterBuild WithSecondLegendary(CharacterBuild build)
    {
        var worn = build.Gear.Select(p => GearItem.Find(build.Hero, p.ItemId)!).Single(i => i.Legendary);
        var second = GearItem.Of(build.Hero).First(i => i.Legendary && i.Kind != worn.Kind);
        var slot = GearSlots.Of(second.Kind).Single();
        return new BuildChange(Gear: [.. build.Gear.Where(p => p.Slot != slot), new GearPiece(slot, second.Id, 0)]).ApplyTo(build);
    }

    private static Dictionary<Modifier, double> SomeValues(string hero) =>
        BuildModifiers.Options(hero).Keys.ToDictionary(m => m, m => (double)((int)m.Kind * 31 + m.Id * 7) % 23 - 4);

    [Theory]
    [InlineData(0, 7)]
    [InlineData(1, 6)]
    [InlineData(2, 5)]
    [InlineData(3, 4)]
    public void Each_Legendary_Worn_Is_One_Armor_Piece_Less_Than_7(int legendaries, int armorPieces)
    {
        var build = Wearing([new(GearSlot.Feet, 5853, 8), .. Legendaries.Take(legendaries)]);
        Assert.Equal(legendaries, build.LegendariesWorn());
        Assert.Equal(new GearCapacity(armorPieces, 7, Weapon: false), GearCapacity.Of(build));
    }

    [Fact]
    public void A_Build_With_No_Gear_Lines_Has_6_Armor_Pieces()
    {
        var build = BuildEditor.NewBuild("Rime");
        Assert.Equal(new GearCapacity(6, 7, Weapon: false), GearCapacity.Of(build));
        build.LegendaryItemIds.Add(HeadLegendary);
        Assert.Equal(6, GearCapacity.Of(build).ArmorPieces);
    }

    [Fact]
    public void Every_Legendary_Is_An_Armor_Piece()
    {
        var legendaries = Catalog.Heroes.Keys.SelectMany(GearItem.Of).Where(i => i.Legendary).ToList();
        Assert.NotEmpty(legendaries);
        Assert.All(legendaries, i => Assert.Contains(GearSlots.Of(i.Kind).Single(), GearCapacity.ArmorSlots));
    }

    [Fact]
    public void Gear_With_No_Legendary_Holds_14_Aspect_Ranks_And_15_With_A_Weapon()
    {
        var bare = GearCapacity.Of(Wearing(new GearPiece(GearSlot.Head, Headwrap, 8)));
        var armed = GearCapacity.Of(Wearing(new(GearSlot.Head, Headwrap, 8), new(GearSlot.Weapon, Staff, 8)));
        Assert.Equal(14, EnchantSlots.Limit(EnchantSlot.Aspects, bare));
        Assert.Equal(15, EnchantSlots.Limit(EnchantSlot.Aspects, armed));
        Assert.Equal(14, GearFit.Room(EnchantSlot.Aspects, _ => 0, bare));
        Assert.Equal(15, GearFit.Room(EnchantSlot.Aspects, _ => 0, armed));
        Assert.Equal(42, EnchantSlots.TotalLimit(bare));
        Assert.Equal(47, EnchantSlots.TotalLimit(armed));
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void A_Winter_Reset_Profile_Fits_Its_Capacity_And_Needs_No_Change(string hero)
    {
        var build = WinterReset(hero);
        var modifiers = new BuildModifiers(build);
        Assert.Equal(6, GearCapacity.Of(build).ArmorPieces);
        Assert.True(modifiers.Fits(GearCapacity.Of(build)));
        Assert.Empty(modifiers.ToFit(GearCapacity.Of(build), SomeValues(hero), fill: false));
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void A_Winter_Reset_Profile_Fits_After_A_Second_Legendary_And_After_None(string hero)
    {
        var full = WinterReset(hero);
        var values = SomeValues(hero);
        full = new BuildChange(Modifiers: new BuildModifiers(full).ToFit(GearCapacity.Of(full), values, fill: true)).ApplyTo(full);
        foreach (var build in new[] { WinterReset(hero), full })
        {
            var second = WithSecondLegendary(build);
            var capacity = GearCapacity.Of(second);
            Assert.Equal(5, capacity.ArmorPieces);
            foreach (var fill in new[] { false, true })
            {
                var changes = new BuildModifiers(second).ToFit(capacity, values, fill);
                Assert.Equal(changes.Count, changes.Select(c => c.Modifier).Distinct().Count());
                var fitted = new BuildModifiers(new BuildChange(Modifiers: changes).ApplyTo(second));
                Assert.True(fitted.Fits(capacity));
                var options = BuildModifiers.Options(hero);
                Assert.All(fitted.All(), m => Assert.InRange(m.Value, 1, options[m.Key]));
                if (fill) Assert.Empty(fitted.ToFit(capacity, values, fill: true));
            }
        }
        var removed = new BuildModifiers(full).ToFit(GearCapacity.Of(WithSecondLegendary(full)), values, fill: false);
        Assert.Equal(-3, removed.Sum(c => c.Count));
    }

    [Fact]
    public void The_Lowest_Value_That_Frees_A_Slot_Goes_First_And_The_Highest_Positive_Value_Comes_First()
    {
        var build = BuildEditor.NewBuild("Rime");
        var aspects = BuildModifiers.Options("Rime").Where(o => o.Key.Kind == ModifierKind.Aspect && o.Value == 4).Select(o => o.Key).Order(Comparer<Modifier>.Create((a, b) => a.Id - b.Id)).ToList();
        var enchant = new Modifier(ModifierKind.StatEnchant, CritHaste);
        build = new BuildChange(Modifiers: [new(aspects[0], 4), new(aspects[1], 4), new(aspects[2], 4), new(aspects[3], 2), new(enchant, 1)]).ApplyTo(build);
        var values = new Dictionary<Modifier, double> { [aspects[0]] = 4, [aspects[1]] = 1, [aspects[2]] = 3, [aspects[3]] = 2, [enchant] = 0.5 };
        var capacity = GearCapacity.Of(build);

        Assert.Equal([new ModifierChange(aspects[1], -2)], new BuildModifiers(build).ToFit(capacity, values, fill: false));

        values[new Modifier(ModifierKind.StatEnchant, CritSpirit)] = -1;
        var filled = new BuildModifiers(build).ToFit(capacity, values, fill: true);
        Assert.Equal([new ModifierChange(aspects[1], -2), new ModifierChange(enchant, 19)], filled);
    }

    [Fact]
    public void Equal_Values_Go_By_Kind_And_Id()
    {
        var first = new Modifier(ModifierKind.StatEnchant, CritExpertise);
        var second = new Modifier(ModifierKind.StatEnchant, CritHaste);
        var gem = new Modifier(ModifierKind.GemPower, 0);
        var changes = new[] { new ModifierChange(gem, 13), new ModifierChange(second, 13), new ModifierChange(first, 13) };
        foreach (var order in new[] { changes, changes.Reverse().ToArray() })
        {
            var build = new BuildChange(Modifiers: order).ApplyTo(BuildEditor.NewBuild("Rime"));
            Assert.Equal([new ModifierChange(first, -3)], new BuildModifiers(build).ToFit(new GearCapacity(5, 7, Weapon: false), NoValues, fill: false));
        }
    }

    [Fact]
    public void Used_Distinct_And_All_Count_The_Modifiers_Of_The_Rime_Profile()
    {
        var modifiers = new BuildModifiers(WinterReset("Rime"));
        Assert.Equal([18, 7, 7, 8, 4, 3], Enum.GetValues<EnchantSlot>().Select(modifiers.Used));
        Assert.Equal([2, 1, 4, 2, 1, 3], Enum.GetValues<EnchantSlot>().Select(modifiers.Distinct));
        Assert.Equal(15, modifiers.All()[new Modifier(ModifierKind.StatEnchant, CritHaste)]);
        Assert.Equal(10, modifiers.All().Count);
    }

    [Fact]
    public void The_Most_Of_A_Modifier_Is_Its_Most_Ranks_Or_Two_On_Each_Piece_And_One_In_The_Weapon()
    {
        var options = BuildModifiers.Options("Rime");
        Assert.Equal(29, options[new Modifier(ModifierKind.StatEnchant, CritHaste)]);
        Assert.Equal(28, options[new Modifier(ModifierKind.GemPower, 0)]);
        Assert.All(options.Where(o => o.Key.Kind is ModifierKind.Glyph or ModifierKind.Sigil or ModifierKind.Aspect), o => Assert.InRange(o.Value, 1, 4));
        Assert.Throws<ArgumentException>(() => BuildModifiers.Options("Nobody"));
    }

    [Theory]
    [InlineData(29, 5)]
    [InlineData(20, 5)]
    public void Every_Stat_Enchant_Of_A_Log_Comes_Off_When_Its_Rating_Is_Below_6_Each(int rating, int count)
    {
        var build = BuildEditor.NewBuild("Rime");
        build.StatEnchants.Add(new BuildEntry(CritHaste, rating));
        build.StatEnchantCounts[CritHaste] = count;
        for (var taken = 1; taken <= count; taken++)
        {
            var changed = new BuildChange(Modifiers: [new(new(ModifierKind.StatEnchant, CritHaste), -taken)]).ApplyTo(build);
            Assert.Equal(count - taken, new BuildModifiers(changed).Used(EnchantSlot.StatEnchants));
        }
    }

    [Fact]
    public void A_Second_Legendary_Takes_Off_The_First_In_Slot_Order_And_Leaves_Its_Slot_Empty()
    {
        var editor = new BuildEditor(BuildEditor.NewBuild("Rime"));
        editor.Wear(GearSlot.Legs, LegsLegendary);
        editor.Wear(GearSlot.Head, HeadLegendary);
        Assert.Null(editor.Piece(GearSlot.Legs));
        Assert.Equal([HeadLegendary], editor.Build.LegendaryItemIds);

        editor.MaxLegendaries = 2;
        editor.Wear(GearSlot.Legs, LegsLegendary);
        Assert.Equal(5, editor.Capacity.ArmorPieces);
        Assert.Equal(10, editor.Limit(EnchantSlot.Glyphs));
        editor.Wear(GearSlot.Chest, ChestLegendary);
        Assert.Null(editor.Piece(GearSlot.Head));
        Assert.Equal([ChestLegendary, LegsLegendary], editor.Build.LegendaryItemIds);

        editor.Wear(GearSlot.Chest, null);
        editor.Wear(GearSlot.Head, Headwrap);
        Assert.Equal([LegsLegendary], editor.Build.LegendaryItemIds);
    }
}
