using FellowshipSim.Core.Customization.CommonAbilities;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class RelicPowerCooldownTests
{
    private readonly record struct RelicCooldown(string Name, double Cooldown);

    public static TheoryData<string, double, double> DiamondCases()
    {
        var cases = new TheoryData<string, double, double>();
        foreach (var (name, cooldown) in new[] { new RelicCooldown("Bloodrite Fervor", 90.0), new RelicCooldown("Conjure Portal", 120.0), new RelicCooldown("Rejuvenate", 120.0) })
        {
            cases.Add(name, 0, cooldown);
            cases.Add(name, 450, cooldown * 0.92);
            cases.Add(name, 1500, cooldown * 0.76);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(DiamondCases))]
    public void Relic_Cooldown_Is_Its_Cooldown_Times_The_Diamond_Relic_Factor(string ability, double diamondPower, double expected)
    {
        var fight = StepFights.Mara(gemPower: new() { [GemColor.Diamond] = diamondPower });

        Assert.Equal(expected, CooldownAfterCast(fight, ability), 6);
    }

    [Theory]
    [InlineData("Bloodrite Fervor", 90.0)]
    [InlineData("Conjure Portal", 120.0)]
    [InlineData("Rejuvenate", 120.0)]
    public void Ability_Cooldown_Reduction_Leaves_A_Relic_Cooldown_Unchanged(string ability, double cooldown)
    {
        var fight = StepFights.Mara(gemPower: new() { [GemColor.Emerald] = 450 });
        DungeonAffix.ById(16)!.ApplyToHero(fight.Hero);

        Assert.True(fight.Hero.Stats.CooldownReductionPct >= 0.04 + 0.10 - 1e-9);
        Assert.Equal(cooldown, CooldownAfterCast(fight, ability), 6);
    }

    [Theory]
    [InlineData("Revive", 300.0)]
    [InlineData("Major Dispel", 120.0)]
    [InlineData("Chickenize!", 180.0)]
    [InlineData("Major Invisibility", 360.0)]
    public void The_Other_Relics_Have_The_Diamond_Relic_Factor_And_No_Ability_Cooldown_Reduction(string ability, double cooldown)
    {
        Assert.Equal(cooldown, CooldownAfterTrigger(0, ability), 6);
        Assert.Equal(cooldown * 0.92, CooldownAfterTrigger(450, ability), 6);
        Assert.Equal(cooldown * 0.76, CooldownAfterTrigger(1500, ability), 6);
    }

    private static double CooldownAfterTrigger(double diamondPower, string name)
    {
        var fight = StepFights.Mara(gemPower: new() { [GemColor.Diamond] = diamondPower });
        DungeonAffix.ById(16)!.ApplyToHero(fight.Hero);
        var ability = fight.Hero.Abilities.OfType<RelicPower>().Single(a => a.Name == name);
        ability.TriggerCooldown(fight.Hero.SimContext!);
        return (fight.Hero.CooldownOf(ability).NextChargeAt - fight.Hero.SimContext!.CurrentTime).TotalSeconds;
    }

    private static double CooldownAfterCast(StepDriver fight, string name)
    {
        var ability = fight.Hero.Abilities.OfType<RelicPower>().Single(a => a.Name == name);
        var start = fight.Now;
        fight.Cast(ability);
        return (fight.Hero.CooldownOf(ability).NextChargeAt - start).TotalSeconds;
    }
}
