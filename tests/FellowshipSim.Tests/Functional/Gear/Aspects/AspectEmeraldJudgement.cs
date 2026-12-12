using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Tests.Functional;

public class AspectEmeraldJudgement
{
    private const string Spike = "Emerald Judgement";

    private static StepDriver Fight(string hero = "Rime", double crit = 0, double expertise = 0, int enemies = 1)
    {
        var fight = StepFights.Of(hero, crit: crit, expertise: expertise, enemies: enemies, augmentations: [new(EmeraldJudgement.AspectId, 1)])
            .WithoutDamageSpread();
        fight.ForceProcs(key => key == EmeraldJudgement.ProcKey ? true : null);
        return fight;
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1.04)]
    [InlineData("Ardeos", "Infernal Wave", 1.1)]
    [InlineData("Elarion", "Focused Shot", 1.08)]
    [InlineData("Gunde", "Double Strike", 1.0)]
    [InlineData("Mara", "Skittering Blades", 1.04)]
    [InlineData("Tariq", "Heavy Strike", 1.0)]
    public void An_Emerald_Spike_Deals_800_Percent_Main_Stat(string hero, string ability, double balancing)
    {
        var fight = Fight(hero);

        fight.Cast(ability);
        fight.Wait(1);

        AssertRatio(8.0 * balancing, fight.Damage(Spike)[0].Value / fight.MainStat());
    }

    [Fact]
    public void An_Emerald_Spike_Can_Crit()
    {
        var fight = Fight(crit: 0.3);

        fight.Cast("Frost Bolt", crit: false);

        Assert.Equal(0.3, fight.Damage(Spike)[0].CritChance, 1e-9);
    }

    [Fact]
    public void An_Emerald_Spike_Gains_From_Expertise()
    {
        double FirstSpike(double expertise)
        {
            var fight = Fight(expertise: expertise);

            fight.Cast("Frost Bolt");

            return fight.Damage(Spike)[0].Value;
        }

        AssertRatio(1.1, FirstSpike(expertise: 0.1) / FirstSpike(expertise: 0));
    }

    [Fact]
    public void An_Emerald_Spike_Does_Not_Bring_Another()
    {
        var fight = Fight();

        for (var cast = 0; cast < 3; cast++) fight.Cast("Frost Bolt");

        var spikes = fight.Damage(Spike).Count;
        Assert.Equal(fight.AllDamage().Count - spikes, spikes);
    }

    [Fact]
    public void An_Emerald_Spike_Erupts_Under_The_Enemy_Hit()
    {
        var fight = Fight(enemies: 2);

        fight.Cast("Frost Bolt", target: fight.Enemies()[1]);

        Assert.Equal(fight.Enemies()[1].Name, fight.Damage(Spike).Single().Target);
    }

    [Fact]
    public void An_Emerald_Spike_Starts_First_Strike_Again()
    {
        var firstStrike = Emerald.AllNodes[0].Grants!;
        var fight = StepFights.Of("Rime", augmentations: [new(EmeraldJudgement.AspectId, 1)], gemPower: new() { [GemColor.Emerald] = 80 });
        var spike = false;
        fight.ForceProcs(key => key == EmeraldJudgement.ProcKey ? spike : null);

        fight.Cast("Frost Bolt");
        fight.WaitUntil(10);
        spike = true;
        fight.Cast("Frost Bolt");
        fight.Wait(1);
        spike = false;
        var end = fight.Damage(Spike).Single().Time.TotalSeconds + 15;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.Has(firstStrike));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.Has(firstStrike));
    }
}
