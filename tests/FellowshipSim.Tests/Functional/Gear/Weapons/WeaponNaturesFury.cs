using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class WeaponNaturesFury
{
    [Theory]
    [InlineData("Rime", 0.0)]
    [InlineData("Rime", 0.2)]
    [InlineData("Rime", 0.5)]
    [InlineData("Ardeos", 0.0)]
    [InlineData("Ardeos", 0.2)]
    [InlineData("Ardeos", 0.5)]
    [InlineData("Elarion", 0.0)]
    [InlineData("Elarion", 0.2)]
    [InlineData("Elarion", 0.5)]
    public void Natures_Furys_Cast_Takes_1_5_Seconds_Shortened_By_Haste(string hero, double haste)
    {
        var f = StepFights.Of(hero, haste: haste, weaponAbilityId: NaturesFury.AbilityId);

        f.Cast<NaturesFury>();

        AssertSeconds(1.5 / (1 + haste), f.LastCastDuration("Nature's Fury"));
    }

    [Theory]
    [InlineData("Rime", 1.04)]
    [InlineData("Ardeos", 1.1)]
    [InlineData("Elarion", 1.08)]
    public void Each_Natures_Fury_Hit_Deals_1397_7_Percent_Main_Stat(string hero, double balancing)
    {
        var f = StepFights.Of(hero, enemies: 4, weaponAbilityId: NaturesFury.AbilityId).WithoutDamageSpread();

        f.Cast<NaturesFury>(crit: false);
        f.Wait(1);

        var hits = f.Damage<NaturesFury>();

        using var check = new Checks(f);
        check.Equal(4, hits.Count);
        foreach (var hit in hits.Skip(1))
        {
            check.Ratio(13.977 * balancing, hit.Value / f.MainStat(), what: $"hit at {hit.Time.TotalSeconds:F3}s");
        }
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    public void Natures_Furys_First_Hit_Deals_Twice_As_Much(string hero)
    {
        var f = StepFights.Of(hero, enemies: 4, weaponAbilityId: NaturesFury.AbilityId).WithoutDamageSpread();

        f.Cast<NaturesFury>(crit: false);
        f.Wait(1);

        var hits = f.Damage<NaturesFury>();

        AssertRatio(2.0, hits[0].Value / hits[1].Value);
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    public void Natures_Fury_Has_30_Percent_More_Crit_Chance(string hero)
    {
        var f = StepFights.Of(hero, crit: 0.2, enemies: 4, weaponAbilityId: NaturesFury.AbilityId);

        f.Cast<NaturesFury>(crit: false);
        f.Wait(1);

        var hits = f.Damage<NaturesFury>();

        using var check = new Checks(f);
        check.Equal(4, hits.Count);
        foreach (var hit in hits) check.Equal(0.2 + 0.3, hit.CritChance, what: $"hit at {hit.Time.TotalSeconds:F3}s");
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    public void Natures_Fury_Hits_4_Times_In_All_Among_Many_Enemies(string hero)
    {
        var f = StepFights.Of(hero, enemies: 6, weaponAbilityId: NaturesFury.AbilityId);

        f.Cast<NaturesFury>();
        f.Wait(1);

        var hits = f.Damage<NaturesFury>();

        using var check = new Checks(f);
        check.Equal(4, hits.Count);
        check.True(hits[0].Target == f.Enemy.Name);
    }

    [Theory]
    [InlineData("Rime", 1)]
    [InlineData("Rime", 2)]
    [InlineData("Rime", 3)]
    public void Natures_Fury_Bounces_Only_Once_To_Each_Enemy(string hero, int enemies)
    {
        var f = StepFights.Of(hero, enemies: enemies, weaponAbilityId: NaturesFury.AbilityId);

        f.Cast<NaturesFury>();
        f.Wait(1);

        var hits = f.Damage<NaturesFury>();

        using var check = new Checks(f);
        check.Equal(enemies, hits.Count, what: "hits");
        check.Equal(enemies, hits.Select(hit => hit.Target).Distinct().Count(), what: "enemies hit");
        check.True(hits[0].Target == f.Enemy.Name, "the first hit is on your target");
    }
}
