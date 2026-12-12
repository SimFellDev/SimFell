using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Tests.Functional;

public class AspectRubyStorm
{
    private const string Storm = "Ruby Storm";

    private static StepDriver Fight(string hero, int rank, double crit = 0, double mainStat = 0, double expertise = 0, int enemies = 1)
    {
        return StepFights.Of(hero, crit: crit, mainStat: mainStat, expertise: expertise, enemies: enemies,
            augmentations: [new(RubyStorm.AspectId, rank)]).WithoutDamageSpread();
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.024)]
    [InlineData("Rime", "Frost Bolt", 2, 0.040)]
    [InlineData("Rime", "Frost Bolt", 3, 0.054)]
    [InlineData("Rime", "Frost Bolt", 4, 0.070)]
    [InlineData("Ardeos", "Infernal Wave", 4, 0.070)]
    [InlineData("Elarion", "Focused Shot", 4, 0.070)]
    [InlineData("Gunde", "Double Strike", 4, 0.070)]
    [InlineData("Mara", "Backstab", 4, 0.070)]
    [InlineData("Tariq", "Heavy Strike", 4, 0.070)]
    public void A_Ruby_Storm_Deals_A_Share_Of_Your_Health(string hero, string ability, int rank, double share)
    {
        var fight = Fight(hero, rank);
        fight.ForceProcs(key => key == RubyStorm.ProcKey ? true : null);

        fight.Cast(ability);
        fight.Wait(1);

        AssertRatio(share * fight.Hero.ClassDamageTuning, fight.Damage(Storm)[0].Value / fight.Health());
    }

    [Fact]
    public void A_Ruby_Storm_Gets_Bonus_Damage_From_Expertise()
    {
        double FirstStormDamage(double expertise)
        {
            var fight = Fight("Rime", rank: 4, expertise: expertise);
            fight.ForceProcs(key => key == RubyStorm.ProcKey ? true : null);
            fight.Cast("Frost Bolt");
            fight.Wait(1);
            return fight.Damage(Storm)[0].Value;
        }

        AssertRatio(1.5, FirstStormDamage(0.5) / FirstStormDamage(0));
    }

    [Fact]
    public void A_Ruby_Storm_Can_Crit()
    {
        var fight = Fight("Rime", rank: 4, crit: 1.0);
        fight.ForceProcs(key => key == RubyStorm.ProcKey ? true : null);

        fight.Cast("Frost Bolt");
        fight.Wait(1);

        Assert.Equal(1.0, fight.Damage(Storm)[0].CritChance);
    }

    [Fact]
    public void A_Ruby_Storm_Gets_Bonus_Damage_From_Other_Effects()
    {
        double FirstStormDamage(bool blitz)
        {
            var fight = Fight("Rime", rank: 4);
            fight.ForceProcs(key => key == RubyStorm.ProcKey ? true : null);
            if (blitz) fight.Apply(IceBlitz.Buff);
            fight.Cast("Frost Bolt");
            fight.Wait(1);
            return fight.Damage(Storm)[0].Value;
        }

        AssertRatio(IceBlitz.BuffDamage, FirstStormDamage(true) / FirstStormDamage(false));
    }

    [Fact]
    public void A_Cast_Rolls_Once_For_A_Ruby_Storm()
    {
        var fight = Fight("Rime", rank: 1);
        var procs = fight.ForceProcs(key => key == RubyStorm.ProcKey ? false : null);

        fight.Cast("Bursting Ice");
        fight.Wait(4);

        Assert.Single(procs.ChancesOf(RubyStorm.ProcKey));
    }

    [Fact]
    public void A_Ruby_Storm_Hits_Every_Enemy()
    {
        var fight = Fight("Rime", rank: 4, enemies: 3);
        fight.ForceProcs(key => key == RubyStorm.ProcKey ? true : null);

        fight.Cast("Frost Bolt");
        fight.Wait(1);

        var storms = fight.FirstHitOnEachEnemy(Storm);

        using var check = new Checks(fight);
        check.Equal(3, storms.Count);
        foreach (var storm in storms) check.Ratio(0.07 * fight.Hero.ClassDamageTuning, storm / fight.Health());
    }
}
