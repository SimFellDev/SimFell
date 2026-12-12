using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class WeaponSahrilsWrath
{
    [Theory]
    [InlineData("Gunde", 1.0)]
    [InlineData("Mara", 1.04)]
    [InlineData("Tariq", 1.0)]
    public void Sahrils_Wrath_Deals_2109_Percent_Main_Stat(string hero, double balancing)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: SahrilsWrath.AbilityId).WithoutDamageSpread();

        fight.Cast<SahrilsWrath>();

        AssertRatio(21.09 * balancing, fight.Damage<SahrilsWrath>().Single().Value / fight.MainStat());
    }

    [Theory]
    [InlineData("Gunde", 2)]
    [InlineData("Gunde", 5)]
    [InlineData("Mara", 2)]
    [InlineData("Mara", 5)]
    [InlineData("Tariq", 2)]
    [InlineData("Tariq", 5)]
    public void Sahrils_Wrath_Hits_Every_Enemy_For_Less_Beyond_1(string hero, int enemies)
    {
        List<double> HitOnEachEnemy(int enemies)
        {
            var fight = StepFights.Of(hero, enemies: enemies, weaponAbilityId: SahrilsWrath.AbilityId).WithoutDamageSpread();

            fight.Cast<SahrilsWrath>();

            return fight.FirstHitOnEachEnemy("Sahril's Wrath");
        }

        var aloneHit = HitOnEachEnemy(1).Single();
        var crowdHits = HitOnEachEnemy(enemies);

        using var check = new Checks();
        check.Equal(enemies, crowdHits.Count);
        foreach (var hit in crowdHits) check.Ratio(Math.Sqrt(1.0 / enemies), hit / aloneHit);
    }

    [Theory]
    [InlineData("Gunde", 1)]
    [InlineData("Gunde", 3)]
    [InlineData("Gunde", 5)]
    [InlineData("Gunde", 7)]
    [InlineData("Mara", 1)]
    [InlineData("Mara", 3)]
    [InlineData("Mara", 5)]
    [InlineData("Mara", 7)]
    [InlineData("Tariq", 1)]
    [InlineData("Tariq", 3)]
    [InlineData("Tariq", 5)]
    [InlineData("Tariq", 7)]
    public void Sahrils_Wrath_Gives_A_Sundering_Wrath_Stack_Per_Enemy_Hit_Up_To_5_For_6_Percent_Crit_Each(string hero, int enemies)
    {
        var fight = StepFights.Of(hero, enemies: enemies, weaponAbilityId: SahrilsWrath.AbilityId);

        fight.Cast<SahrilsWrath>();

        var stacks = Math.Min(enemies, 5);

        using var check = new Checks(fight);
        check.Equal(stacks, fight.Stacks(SahrilsWrath.SunderingWrath));
        check.Equal(0.06 * stacks, fight.CritChance());
    }

    [Theory]
    [InlineData("Gunde")]
    [InlineData("Mara")]
    [InlineData("Tariq")]
    public void Sundering_Wrath_Lasts_20_Seconds(string hero)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: SahrilsWrath.AbilityId);

        fight.Cast<SahrilsWrath>();
        var start = fight.CompletedAt("Sahril's Wrath");

        fight.WaitUntil(start + 20 - 0.1);
        Assert.True(fight.Has(SahrilsWrath.SunderingWrath));
        fight.WaitUntil(start + 20 + 0.1);
        Assert.False(fight.Has(SahrilsWrath.SunderingWrath));
    }
}
