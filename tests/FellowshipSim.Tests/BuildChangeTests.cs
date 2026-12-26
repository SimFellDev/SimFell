using System.Collections;
using System.Text.Json;
using FellowshipSim.Core;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class BuildChangeTests
{
    private const string PowerAlone = "rime=\"x\"\ngems=ruby:500\n";

    public static TheoryData<string> Heroes => [.. Catalog.Heroes.Keys];

    private static CharacterBuild WinterReset(string hero) =>
        SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", $"winter-reset_{hero.ToLowerInvariant()}.simc")).Build;

    private static string Text(CharacterBuild build) => new SimcProfile(build, "").Format();

    private static IEnumerable<Modifier> EveryModifier() =>
        StatEnchant.All.Select(e => new Modifier(ModifierKind.StatEnchant, e.Id))
            .Concat(Enum.GetValues<GemColor>().Select(c => new Modifier(ModifierKind.GemPower, (int)c)))
            .Concat(Catalog.AllGlyphs.Select(g => new Modifier(ModifierKind.Glyph, g.Id)))
            .Concat(Catalog.AllAugmentations.OfType<Sigil>().Select(s => new Modifier(ModifierKind.Sigil, s.Id)))
            .Concat(Catalog.AllAugmentations.OfType<Aspect>().Select(a => new Modifier(ModifierKind.Aspect, a.Id)));

    [Fact]
    public void A_Copy_Has_Its_Own_Collections_With_Equal_Contents()
    {
        var build = WinterReset("Rime");
        var copy = build.Copy();
        Assert.Equal(JsonSerializer.Serialize(build), JsonSerializer.Serialize(copy));
        var collections = typeof(CharacterBuild).GetProperties().Where(p => typeof(ICollection).IsAssignableFrom(p.PropertyType)).ToList();
        Assert.NotEmpty(collections);
        Assert.All(collections, p => Assert.NotSame(p.GetValue(build), p.GetValue(copy)));
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void An_Empty_Change_And_The_Gear_Worn_Again_Leave_The_Profile_Text(string hero)
    {
        var build = WinterReset(hero);
        Assert.Equal(Text(build), Text(new BuildChange().ApplyTo(build)));
        Assert.Equal(Text(build), Text(new BuildChange(Gear: build.Gear).ApplyTo(build)));
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void Each_Modifier_Added_And_Removed_Again_Leaves_The_Profile_Text(string hero)
    {
        var build = WinterReset(hero);
        var before = Text(build);
        foreach (var modifier in EveryModifier())
        {
            var added = new BuildChange(Modifiers: [new(modifier, 2)]).ApplyTo(build);
            Assert.NotEqual(before, Text(added));
            Assert.Equal(before, Text(new BuildChange(Modifiers: [new(modifier, -2)]).ApplyTo(added)));
        }
        Assert.Equal(before, Text(build));
    }

    [Fact]
    public void A_Stat_Enchant_Is_6_Rating_And_A_Gem_Power_Bonus_Is_100_Power()
    {
        var build = WinterReset("Rime");
        var changed = new BuildChange(Modifiers: [new(new(ModifierKind.StatEnchant, 66), -1), new(new(ModifierKind.GemPower, (int)GemColor.Emerald), 1)]).ApplyTo(build);
        Assert.Equal(90 - 6, changed.StatEnchants.Single(e => e.Id == 66).Rank);
        Assert.Equal(15 - 1, changed.StatEnchantCounts[66]);
        Assert.Equal(1200 + 100, changed.GemPower[GemColor.Emerald]);
    }

    [Fact]
    public void A_Build_With_Gem_Power_Alone_Keeps_It_Under_A_Change()
    {
        var build = SimcProfile.Parse(PowerAlone).Build;
        var changed = new BuildChange(Modifiers: [new(new(ModifierKind.GemPower, (int)GemColor.Ruby), 2)]).ApplyTo(build);
        Assert.Equal(700, changed.GemPower[GemColor.Ruby]);
    }

    [Fact]
    public void Gems_And_Protective_Enchants_Replace_The_Builds()
    {
        var build = WinterReset("Rime");
        var enchants = Catalog.AllAugmentations.OfType<ProtectiveEnchant>().Select(p => p.Id).Take(2).ToList();
        var changed = new BuildChange(SocketedGemIds: [41, 41, 41, 41], ProtectiveEnchantIds: enchants).ApplyTo(build);
        Assert.Equal(2000, changed.GemPower[GemColor.Ruby]);
        Assert.False(changed.GemPower.ContainsKey(GemColor.Topaz));
        Assert.Equal(700, changed.GemPower[GemColor.Emerald]);
        Assert.Equal(enchants, changed.Augmentations.Where(e => Catalog.CreateAugmentation(e.Id, 1) is ProtectiveEnchant).Select(e => e.Id));
    }

    [Fact]
    public void More_Removed_Than_The_Build_Has_Is_An_Error()
    {
        var build = WinterReset("Rime");
        Assert.All(EveryModifier(), m => Assert.Throws<InvalidOperationException>(() => new BuildChange(Modifiers: [new(m, -100)]).ApplyTo(build)));
    }
}
