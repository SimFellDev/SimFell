using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Heroes.Mara.Talents;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Tests.Functional;

public class SigilHuntersFocus
{
    private readonly record struct HeroAbility(string Hero, string Ability);

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 4)]
    [InlineData("Rime", "Frost Bolt", 2, 8)]
    [InlineData("Rime", "Frost Bolt", 3, 12)]
    [InlineData("Rime", "Frost Bolt", 4, 16)]
    [InlineData("Ardeos", "Infernal Wave", 4, 16)]
    [InlineData("Elarion", "Focused Shot", 4, 16)]
    [InlineData("Gunde", "Double Strike", 4, 16)]
    [InlineData("Mara", "Backstab", 4, 16)]
    [InlineData("Tariq", "Heavy Strike", 4, 16)]
    public void Hunters_Focus_Targeted_Abilities_Give_Haste_Rating(string hero, string ability, int rank, double rating)
    {
        var fight = StepFights.Of(hero, augmentations: [new(HuntersFocus.SigilId, rank)]);

        fight.Cast(ability);

        Assert.Equal(rating * 0.0016, fight.Haste(), 1e-9);
    }

    [Fact]
    public void Hunters_Focus_Stacks_Up_To_5_Times()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(HuntersFocus.SigilId, 1)]);

        for (var cast = 0; cast < 6; cast++) fight.Cast("Frost Bolt");

        Assert.Equal(5 * 4 * 0.0016, fight.Haste(), 1e-9);
    }

    [Fact]
    public void Hunters_Focus_Lasts_8_Seconds()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(HuntersFocus.SigilId, 1)]);

        fight.Cast("Frost Bolt");
        var start = fight.CompletedAt("Frost Bolt");

        fight.WaitUntil(start + 8 - 0.1);
        Assert.Equal(4 * 0.0016, fight.Haste(), 1e-9);
        fight.WaitUntil(start + 8 + 0.1);
        Assert.Equal(0, fight.Haste(), 1e-9);
    }

    [Fact]
    public void Another_Enemy_Loses_The_Hunters_Focus_Stacks()
    {
        var fight = StepFights.Of("Rime", enemies: 2, augmentations: [new(HuntersFocus.SigilId, 1)]);

        fight.Cast("Frost Bolt");
        fight.Cast("Frost Bolt");
        fight.Cast("Frost Bolt", target: fight.Enemies()[1]);

        Assert.Equal(4 * 0.0016, fight.Haste(), 1e-9);
    }

    private static readonly AuraDef FocusedHaste =
        AuraDef.Effect("Trait : Focused Haste", HuntersFocus.BuffEffectId, HuntersFocus.DurationSeconds, HuntersFocus.MaxStacks);

    [Theory]
    
    [InlineData("Ardeos", "Infernal Wave", true)]
    [InlineData("Ardeos", "Engulfing Flames", true)]
    [InlineData("Ardeos", "Searing Blaze", true)]
    [InlineData("Ardeos", "Pyromania", true)]
    [InlineData("Ardeos", "Fire Frogs", true)]
    [InlineData("Ardeos", "Fire Ball", false)]
    [InlineData("Ardeos", "Apocalypse", false)]
    [InlineData("Ardeos", "Detonate", false)]
    [InlineData("Ardeos", "Incinerate", false)]
    [InlineData("Ardeos", "Wildfire", false)]

    [InlineData("Rime", "Frost Bolt", true)]
    [InlineData("Rime", "Cold Snap", true)]
    [InlineData("Rime", "Freezing Torrent", true)]
    [InlineData("Rime", "Glacial Blast", true)]
    [InlineData("Rime", "Bursting Ice", true)]
    [InlineData("Rime", "Ice Comet", true)]
    [InlineData("Rime", "Talon Strike", true)]
    [InlineData("Rime", "Rising Talons", true)]
    [InlineData("Rime", "Ice Blitz", false)]
    [InlineData("Rime", "Wrath of Winter", false)]
    [InlineData("Rime", "Winter's Blessing", false)]
    [InlineData("Rime", "Flight of the Navir", false)]
    [InlineData("Rime", "Frost Swallows", false)]
    [InlineData("Rime", "Frost Ward", false)]
    [InlineData("Rime", "Ice Dash", false)]
    [InlineData("Rime", "Frigid Winds", false)]
    [InlineData("Rime", "Brain Freeze", false)]
    
    [InlineData("Elarion", "Focused Shot", true)]
    [InlineData("Elarion", "Celestial Shot", true)]
    [InlineData("Elarion", "Heartseeker Barrage", true)]
    [InlineData("Elarion", "Highwind Arrow", true)]
    [InlineData("Elarion", "Starfall Volley", true)]
    [InlineData("Elarion", "Multishot", true)]
    [InlineData("Elarion", "Lunarlight Mark", true)]
    [InlineData("Elarion", "Event Horizon", false)]
    [InlineData("Elarion", "Skystrider's Grace", false)]
    [InlineData("Elarion", "Skystrider's Supremacy", false)]
    [InlineData("Elarion", "Shoot", false)]
    
    [InlineData("Gunde", "Double Strike", true)]
    [InlineData("Gunde", "Grim Carve", true)]
    [InlineData("Gunde", "Heart Splitter", true)]
    [InlineData("Gunde", "Rupture", true)]
    [InlineData("Gunde", "Blood Arc", false)]
    [InlineData("Gunde", "Reaver's Edge", false)]
    [InlineData("Gunde", "Slaughter", false)]
    [InlineData("Gunde", "Bloodbound Spirit", false)]
    [InlineData("Gunde", "Warbound", false)]
    [InlineData("Gunde", "Reign in Blood", false)]
    [InlineData("Gunde", "Reckless Abandon", false)]
    [InlineData("Gunde", "Owed in Blood", false)]
    [InlineData("Gunde", "Butcher's Hook", false)]
    [InlineData("Gunde", "Jawbreaker", false)]
    [InlineData("Gunde", "Attack", false)]

    [InlineData("Mara", "Backstab", true)]
    [InlineData("Mara", "Hemorrhaging Strike", true)]
    [InlineData("Mara", "Queen's Fang", true)]
    [InlineData("Mara", "Widow's Bite", true)]
    [InlineData("Mara", "Stealth Backstab", true)]

    [InlineData("Mara", "Skittering Blades", false)]
    [InlineData("Mara", "Arachnid Assault", false)]
    [InlineData("Mara", "Maiden of Death", false)]
    [InlineData("Mara", "Matriarch Macabre", false)]
    [InlineData("Mara", "Final Stratagem", false)]
    [InlineData("Mara", "Macabre Stratagem", false)]
    [InlineData("Mara", "Shadow Ward", false)]
    [InlineData("Mara", "Brooding Shadows", false)]
    [InlineData("Mara", "Stealth Skittering Blades", false)]
    [InlineData("Mara", "Stalker Step", false)]
    [InlineData("Mara", "Web Crack", false)]
    [InlineData("Mara", "Kick", false)]
    [InlineData("Mara", "Attack", false)]

    [InlineData("Tariq", "Face Breaker", true)]
    [InlineData("Tariq", "Heavy Strike", true)]
    [InlineData("Tariq", "Skull Crusher", true)]
    [InlineData("Tariq", "Culling Strike", true)]
    [InlineData("Tariq", "Chain Lightning", true)]
    [InlineData("Tariq", "Wild Swing", true)]
    [InlineData("Tariq", "Leap Smash", false)]
    [InlineData("Tariq", "Raging Tempest", false)]
    [InlineData("Tariq", "Hammer Storm", false)]
    [InlineData("Tariq", "Thunder Call", false)]
    [InlineData("Tariq", "Focused Wrath", false)]

    [InlineData("Rime", "Revive", false)]
    [InlineData("Rime", "Major Dispel", false)]
    [InlineData("Rime", "Chickenize!", false)]
    [InlineData("Rime", "Major Invisibility", false)]
    [InlineData("Rime", "Relic Teleport", false)]
    [InlineData("Rime", "Bloodrite Fervor", false)]
    [InlineData("Rime", "Conjure Portal", false)]
    [InlineData("Rime", "Rejuvenate", false)]
    [InlineData("Rime", "Anchor", false)]
    [InlineData("Rime", "Making Camp", false)]
    [InlineData("Rime", "Mount", false)]
    [InlineData("Xavian", "Restore Mana", false)]
    [InlineData("Rime", "Obsidian Skin", false)]
    [InlineData("Rime", "Sanctuary", false)]

    [InlineData("Rime", "Al'zerac's Shackle", true)]
    [InlineData("Rime", "Fated Strike", true)]
    [InlineData("Rime", "Nature's Fury", true)]
    [InlineData("Rime", "Voidbringer's Touch", true)]
    [InlineData("Rime", "Zeraleth's Hunger", true)]
    [InlineData("Rime", "Twilight Skybolt", true)]
    [InlineData("Rime", "Chronoshift", false)]
    [InlineData("Rime", "Icicles of An'zhyr", false)]
    [InlineData("Rime", "Sahril's Wrath", false)]
    [InlineData("Rime", "Sahril's Aegis", false)]
    public void Hunters_Focus_Comes_From_Targeted_Offensive_Abilities_Only(string hero, string ability, bool gives)
    {
        var fight = StepFights.Of(hero, talents: TalentsFor(ability), weaponAbilityId: WeaponAbilities.GetValueOrDefault(ability),
            augmentations: [new(HuntersFocus.SigilId, 1)]);
        fight.FillResources();
        Prepare(fight, ability);
        var before = fight.Stacks(FocusedHaste);

        fight.Cast(ability);

        Assert.Equal(gives ? before + 1 : before, fight.Stacks(FocusedHaste));
    }

    private static readonly Dictionary<string, int> WeaponAbilities = typeof(NaturesFury).Assembly.GetTypes()
        .Where(type => type.Namespace == typeof(NaturesFury).Namespace && typeof(FellowshipSim.Core.Domain.Ability).IsAssignableFrom(type) && !type.IsAbstract && !type.IsNested)
        .ToDictionary(type => (string)type.GetField("AbilityName")!.GetValue(null)!, type => (int)type.GetField("AbilityId")!.GetValue(null)!);

    private static int[]? TalentsFor(string ability) => ability switch
    {
        "Talon Strike" or "Rising Talons" => [IcyTalons.TalentId],
        "Macabre Stratagem" => [MacabreStratagemTalent.TalentId],
        _ => null,
    };

    private static void Prepare(StepDriver fight, string ability)
    {
        switch (ability)
        {
            case "Detonate": fight.Cast("Searing Blaze"); break;
            case "Chain Lightning": fight.Cast("Thunder Call"); break;
            case "Culling Strike": fight.SetHealth(0.3); break;
            case "Stealth Backstab" or "Stealth Skittering Blades": fight.Cast("Brooding Shadows"); break;
        }
    }

    [Fact]
    public void Every_Ability_Is_Checked_For_Hunters_Focus()
    {
        var listed = typeof(SigilHuntersFocus).GetMethod(nameof(Hunters_Focus_Comes_From_Targeted_Offensive_Abilities_Only))!
            .GetCustomAttributes(typeof(InlineDataAttribute), false).Cast<InlineDataAttribute>()
            .Select(row => new HeroAbility((string)row.GetData(null!).First()[0], (string)row.GetData(null!).First()[1])).ToHashSet();
        var missing = new[] { "Ardeos", "Rime", "Elarion", "Gunde", "Mara", "Tariq" }
            .SelectMany(hero => StepFights.Of(hero).Hero.Abilities.Select(ability => new HeroAbility(hero, ability.Name)))
            .Concat(WeaponAbilities.Keys.Select(name => new HeroAbility("Rime", name)))
            .Where(entry => !listed.Contains(entry) && !listed.Contains(new HeroAbility("Rime", entry.Ability)) && !listed.Contains(new HeroAbility("Xavian", entry.Ability)))
            .Distinct().ToList();

        Assert.True(missing.Count == 0, "not listed: " + string.Join(", ", missing.Select(entry => $"({entry.Hero}, {entry.Ability})")));
    }
}
