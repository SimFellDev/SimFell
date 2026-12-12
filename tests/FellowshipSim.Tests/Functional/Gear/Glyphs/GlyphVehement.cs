using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Tests.Functional;

public class GlyphVehement
{
    private const string Eruption = "The Vehement's Disdain";

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 6)]
    [InlineData("Rime", "Frost Bolt", 2, 5)]
    [InlineData("Rime", "Frost Bolt", 3, 4)]
    [InlineData("Ardeos", "Infernal Wave", 4, 3)]
    [InlineData("Elarion", "Celestial Shot", 4, 3)]
    [InlineData("Elarion", "Focused Shot", 4, 3)]
    [InlineData("Gunde", "Double Strike", 4, 3)]
    [InlineData("Gunde", "Reaver's Edge", 4, 3)]
    [InlineData("Helena", "Measured Strike", 4, 3)]
    [InlineData("Helena", "Power Strike", 4, 3)]
    [InlineData("Mara", "Backstab", 4, 3)]
    [InlineData("Mara", "Skittering Blades", 4, 3)]
    [InlineData("Mara", "Stealth Backstab", 4, 3)]
    [InlineData("Mara", "Stealth Skittering Blades", 4, 3)]
    [InlineData("Meiko", "Earth Fist", 4, 3)]
    [InlineData("Meiko", "Spirit Palm", 4, 3)]
    [InlineData("Meiko", "Wind Kick", 4, 3)]
    [InlineData("Rime", "Cold Snap", 4, 3)]
    [InlineData("Rime", "Frost Bolt", 4, 3)]
    [InlineData("Tariq", "Face Breaker", 4, 3)]
    [InlineData("Tariq", "Wild Swing", 4, 3)]
    [InlineData("Xavian", "Blinding Slash", 4, 3)]
    [InlineData("Xavian", "Sun Strike", 4, 3)]
    [InlineData("Aeona", "Time Shard", 4, 3)]
    [InlineData("Sylvie", "Nettlebolt", 4, 3)]
    [InlineData("Vigour", "Dawnflare", 4, 3)]
    public void The_Vehement_Erupts_Every_Few_Basic_Abilities(string hero, string basic, int rank, int castsPerEruption)
    {
        const int Enemies = 3;
        var fight = StepFights.Of(hero, enemies: Enemies, glyphs: [new(TheVehement.GlyphId, rank)]);

        var erupted = new List<bool>();
        for (var cast = 1; cast <= 2 * castsPerEruption; cast++)
        {
            var before = fight.Damage(Eruption).Count;
            fight.FillResources();
            fight.Hero.CooldownOf(fight.Ability(basic)).ResetAll();
            if (basic.StartsWith("Stealth "))
            {
                fight.Hero.CooldownOf(fight.Ability("Brooding Shadows")).ResetAll();
                fight.Cast("Brooding Shadows");
            }
            fight.Cast(basic);
            fight.Wait(1);
            erupted.Add(fight.Damage(Eruption).Count > before);
        }

        var expected = Enumerable.Range(1, 2 * castsPerEruption).Select(cast => cast % castsPerEruption == 0);
        Assert.Equal(expected, erupted);
    }

    [Fact]
    public void Every_Basic_Ability_Is_Checked_For_The_Vehement()
    {
        var listed = typeof(GlyphVehement).GetMethod(nameof(The_Vehement_Erupts_Every_Few_Basic_Abilities))!
            .GetCustomAttributes(typeof(InlineDataAttribute), false).Cast<InlineDataAttribute>()
            .SelectMany(row => row.GetData(null!)).Select(row => $"{row[0]}: {row[1]}").ToHashSet();
        var basics = FellowshipSim.Core.Catalog.Heroes.Keys
            .SelectMany(hero => StepFights.Of(hero).Hero.Abilities.Where(a => a.Category == FellowshipSim.Core.Domain.AbilityCategory.Basic)
                .Select(a => $"{hero}: {a.Name}"))
            .ToHashSet();
        Assert.Empty(basics.Except(listed));
    }

    [Fact]
    public void A_Cast_Hitting_Several_Enemies_Counts_Once_And_Repeats_One_Hit()
    {
        const int enemies = 4;
        var fight = StepFights.Of("Mara", enemies: enemies, glyphs: [new(TheVehement.GlyphId, 4)]).WithoutDamageSpread();

        var eruptionsPerCast = new List<int>();
        for (var cast = 0; cast < 3; cast++)
        {
            var before = fight.Damage(Eruption).Count;
            fight.FillResources();
            fight.Cast("Skittering Blades", crit: false);
            fight.Wait(1);
            eruptionsPerCast.Add(fight.Damage(Eruption).Count - before);
        }

        Assert.Equal([0, 0, enemies], eruptionsPerCast);
        using var check = new Checks(fight);
        check.Equal(enemies, fight.Damage("Skittering Blades").Count / 3, what: "Skittering Blades hits per cast");
        var firstHitOfThird = fight.Damage("Skittering Blades")[2 * enemies];
        foreach (var eruption in fight.Damage(Eruption)) check.Ratio(1 + Math.Min(fight.Hero.CritChance(eruption.Time), 0.5), eruption.Value / firstHitOfThird.Value);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(0.8)]
    public void The_Vehements_Eruption_Repeats_The_Hit_Raised_By_Your_Crit_Chance(double crit)
    {
        var fight = StepFights.Of("Rime", crit: crit, glyphs: [new(TheVehement.GlyphId, 4)]).WithoutDamageSpread();

        for (var cast = 0; cast < 3; cast++) fight.Cast("Frost Bolt", crit: false);
        fight.Wait(1);

        var eruption = fight.Damage(Eruption).Single();

        using var check = new Checks(fight);
        check.Ratio(1 + Math.Min(crit, 0.5), eruption.Value / fight.Damage("Frost Bolt")[2].Value);
        check.Equal(0, eruption.CritChance);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(20)]
    public void The_Vehements_Eruption_Hits_Every_Enemy_For_Less_Beyond_5(int enemies)
    {
        var fight = StepFights.Of("Rime", enemies: enemies, glyphs: [new(TheVehement.GlyphId, 4)]).WithoutDamageSpread();

        for (var cast = 0; cast < 3; cast++) fight.Cast("Frost Bolt");
        fight.Wait(1);

        var eruptions = fight.FirstHitOnEachEnemy(Eruption);
        var thirdBolt = fight.Damage("Frost Bolt")[2].Value;

        using var check = new Checks(fight);
        check.Equal(enemies, eruptions.Count);
        foreach (var eruption in eruptions) check.Ratio(Math.Min(1, Math.Sqrt(5.0 / enemies)), eruption / thirdBolt);
    }

    [Fact]
    public void Only_Basic_Abilities_Count_Toward_The_Vehement()
    {
        var fight = StepFights.Of("Rime", glyphs: [new(TheVehement.GlyphId, 4)]);

        foreach (var ability in new[] { "Frost Bolt", "Ice Comet", "Frost Bolt", "Ice Comet", "Frost Bolt" })
        {
            fight.FillResources();
            fight.Cast(ability);
        }
        fight.Wait(3);

        var eruption = fight.Damage(Eruption).Single();

        Assert.Equal(fight.Damage("Frost Bolt")[2].Time, eruption.Time);
    }
}
