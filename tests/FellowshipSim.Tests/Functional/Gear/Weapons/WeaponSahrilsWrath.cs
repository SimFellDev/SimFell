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
        var f = StepFights.Of(hero, weaponAbilityId: SahrilsWrath.AbilityId).WithoutDamageSpread();

        f.Cast<SahrilsWrath>();

        AssertRatio(21.09 * balancing, f.Damage<SahrilsWrath>().Single().Value / f.MainStat());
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
            var f = StepFights.Of(hero, enemies: enemies, weaponAbilityId: SahrilsWrath.AbilityId).WithoutDamageSpread();

            f.Cast<SahrilsWrath>();

            return f.FirstHitOnEachEnemy("Sahril's Wrath");
        }

        double aloneHit = HitOnEachEnemy(1).Single();
        var crowdHits = HitOnEachEnemy(enemies);

        using var check = new Checks();
        check.Equal(enemies, crowdHits.Count);
        foreach (double hit in crowdHits) check.Ratio(Math.Sqrt(1.0 / enemies), hit / aloneHit);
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
        var f = StepFights.Of(hero, enemies: enemies, weaponAbilityId: SahrilsWrath.AbilityId);

        f.Cast<SahrilsWrath>();

        int stacks = Math.Min(enemies, 5);

        using var check = new Checks(f);
        check.Equal(stacks, f.Stacks(SahrilsWrath.SunderingWrath));
        check.Equal(0.06 * stacks, f.CritChance());
    }

    [Theory]
    [InlineData("Gunde")]
    [InlineData("Mara")]
    [InlineData("Tariq")]
    public void Sundering_Wrath_Lasts_20_Seconds(string hero)
    {
        var f = StepFights.Of(hero, weaponAbilityId: SahrilsWrath.AbilityId);

        f.Cast<SahrilsWrath>();
        double start = f.CompletedAt("Sahril's Wrath");

        f.WaitUntil(start + 20 - 0.1);
        Assert.True(f.Has(SahrilsWrath.SunderingWrath));
        f.WaitUntil(start + 20 + 0.1);
        Assert.False(f.Has(SahrilsWrath.SunderingWrath));
    }
}
