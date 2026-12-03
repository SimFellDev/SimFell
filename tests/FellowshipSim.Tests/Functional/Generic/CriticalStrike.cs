using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Tests.Functional;

public class CriticalStrike
{
    private const string NoCritPower = "no crit power";
    private const string BitingColdTalent = "Biting Cold";
    private const string Deathdealer = "Blessing of the Deathdealer - II";

    private static StepDriver Rime(string source, double critChance = 0) => source switch
    {
        NoCritPower => StepFights.Rime(crit: critChance),
        BitingColdTalent => StepFights.Rime(crit: critChance, talents: [BitingCold.TalentId]),
        Deathdealer => StepFights.Rime(crit: critChance, gemPower: new() { [GemColor.Amethyst] = 1500 }),
        _ => throw new ArgumentException(source),
    };

    [Theory]
    [InlineData(0.2, NoCritPower, 0.0)]
    [InlineData(0.5, NoCritPower, 0.0)]
    [InlineData(0.2, BitingColdTalent, 0.1)]
    [InlineData(0.5, BitingColdTalent, 0.1)]
    [InlineData(0.2, Deathdealer, 0.06)]
    [InlineData(0.5, Deathdealer, 0.06)]
    public void Crit_Power_Scales_Critical_Strikes(double critChance, string source, double critPower)
    {
        var plainScenario = Rime(source).WithoutDamageSpread();

        plainScenario.Cast<FrostBolt>(crit: false);
        double plainDamage = plainScenario.Damage<FrostBolt>().First().Value;

        var critScenario = Rime(source, critChance).WithoutDamageSpread();
        Assert.True(critScenario.CritChance() < 1.0);

        critScenario.Cast<FrostBolt>(crit: true);
        double critDamage = critScenario.Damage<FrostBolt>().First().Value;

        AssertRatio(2 * (1 + critPower), critDamage / plainDamage);
    }

    [Theory]
    [InlineData(1.5, NoCritPower, 0.0)]
    [InlineData(2.0, NoCritPower, 0.0)]
    [InlineData(1.5, BitingColdTalent, 0.1)]
    [InlineData(2.0, BitingColdTalent, 0.1)]
    [InlineData(1.5, Deathdealer, 0.06)]
    [InlineData(2.0, Deathdealer, 0.06)]
    public void Crit_Power_And_Crit_Chance_Over_100_Percent_Scale_Grievous_Crits(double critChance, string source, double critPower)
    {
        var plainScenario = Rime(source).WithoutDamageSpread();

        plainScenario.Cast<FrostBolt>(crit: false);
        double plainDamage = plainScenario.Damage<FrostBolt>().First().Value;

        var critScenario = Rime(source, critChance).WithoutDamageSpread();
        double heroCritChance = critScenario.CritChance();

        critScenario.Cast<FrostBolt>(crit: true);
        double critDamage = critScenario.Damage<FrostBolt>().First().Value;

        AssertRatio(2 * (1 + critPower) + (heroCritChance - 1), critDamage / plainDamage);
    }
}
