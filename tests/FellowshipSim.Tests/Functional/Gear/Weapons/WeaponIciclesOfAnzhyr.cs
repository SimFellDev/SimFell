using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class WeaponIciclesOfAnzhyr
{
    [Theory]
    [InlineData("Rime", 1.04)]
    [InlineData("Ardeos", 1.1)]
    [InlineData("Elarion", 1.08)]
    public void Each_Icicles_Wave_Deals_144_Percent_Main_Stat(string hero, double balancing)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: IciclesOfAnzhyr.AbilityId).WithoutDamageSpread();

        fight.Cast<IciclesOfAnzhyr>();
        fight.Wait(3);

        var waves = fight.Damage<IciclesOfAnzhyr>();

        using var check = new Checks(fight);
        check.Equal(3, waves.Count);
        foreach (var wave in waves) check.Ratio(1.44 * balancing, wave.Value / fight.MainStat(), what: $"wave at {wave.Time.TotalSeconds:F3}s");
    }

    [Theory]
    [InlineData("Rime", 15)]
    [InlineData("Rime", 20)]
    [InlineData("Ardeos", 15)]
    [InlineData("Ardeos", 20)]
    [InlineData("Elarion", 15)]
    [InlineData("Elarion", 20)]
    public void Icicles_Waves_Hit_Every_Enemy_For_Less_Beyond_15(string hero, int enemies)
    {
        List<double> FirstWaveOnEachEnemy(int enemies)
        {
            var fight = StepFights.Of(hero, enemies: enemies, weaponAbilityId: IciclesOfAnzhyr.AbilityId).WithoutDamageSpread();

            fight.Cast<IciclesOfAnzhyr>();
            fight.Wait(3);

            return fight.FirstHitOnEachEnemy("Icicles of An'zhyr");
        }

        var aloneWave = FirstWaveOnEachEnemy(1).Single();
        var crowdWaves = FirstWaveOnEachEnemy(enemies);

        using var check = new Checks();
        check.Equal(enemies, crowdWaves.Count);
        foreach (var wave in crowdWaves) check.Ratio(Math.Min(1, Math.Sqrt(15.0 / enemies)), wave / aloneWave);
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    public void The_Final_Icicles_Wave_Curses_Its_Enemies_For_Good(string hero)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: IciclesOfAnzhyr.AbilityId);

        fight.Cast<IciclesOfAnzhyr>();
        var finalWave = fight.CompletedAt("Icicles of An'zhyr") + 2.27;

        using var check = new Checks(fight);
        fight.WaitUntil(finalWave - 0.1);
        check.False(fight.Has(IciclesOfAnzhyr.Curse, on: fight.Enemy));
        fight.WaitUntil(finalWave + 0.1);
        check.True(fight.Has(IciclesOfAnzhyr.Curse, on: fight.Enemy));
        fight.WaitUntil(100);
        check.True(fight.Has(IciclesOfAnzhyr.Curse, on: fight.Enemy));
    }

    [Theory]
    [InlineData("Rime", 0.0)]
    [InlineData("Rime", 0.5)]
    [InlineData("Ardeos", 0.0)]
    [InlineData("Ardeos", 0.5)]
    [InlineData("Elarion", 0.0)]
    [InlineData("Elarion", 0.5)]
    public void Curse_Of_Anzhyr_Deals_38_4_Percent_Every_3_Hasted_Seconds(string hero, double haste)
    {
        var fight = StepFights.Of(hero, haste: haste, weaponAbilityId: IciclesOfAnzhyr.AbilityId).WithoutDamageSpread();

        fight.Cast<IciclesOfAnzhyr>();
        fight.Wait(30);

        var waves = fight.Damage<IciclesOfAnzhyr>();
        var ticks = fight.Damage("Curse of An'zhyr");
        var finalWave = waves[^1].Time.TotalSeconds;
        var period = 3.0 / (1 + haste);

        using var check = new Checks(fight);
        check.Equal(FullTicks(fight.Seconds() - finalWave, period), ticks.Count);
        for (var i = 0; i < ticks.Count; i++)
        {
            check.Seconds(finalWave + (i + 1) * period, ticks[i].Time.TotalSeconds, what: $"tick {i + 1}");
            check.Ratio(0.384 / 1.44, ticks[i].Value / waves[0].Value, what: $"tick {i + 1}");
        }
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    public void A_Cursed_Enemy_Takes_3_Times_The_Damage_From_Icicles(string hero)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: IciclesOfAnzhyr.AbilityId).WithoutDamageSpread();

        fight.Cast<IciclesOfAnzhyr>();
        fight.Wait(40);
        fight.Cast<IciclesOfAnzhyr>();
        fight.Wait(3);

        var waves = fight.Damage<IciclesOfAnzhyr>();

        using var check = new Checks(fight);
        check.Equal(6, waves.Count);
        foreach (var wave in waves.Skip(3))
        {
            check.Ratio(3.0, wave.Value / waves[0].Value, what: $"wave at {wave.Time.TotalSeconds:F3}s");
        }
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt")]
    [InlineData("Ardeos", "Infernal Wave")]
    [InlineData("Elarion", "Focused Shot")]
    public void Curse_Of_Anzhyr_Does_Not_Raise_Your_Other_Damage(string hero, string ability)
    {
        double FirstHit(bool cursed)
        {
            var fight = StepFights.Of(hero, weaponAbilityId: IciclesOfAnzhyr.AbilityId).WithoutDamageSpread();
            fight.FillResources();

            if (cursed)
            {
                fight.Cast<IciclesOfAnzhyr>();
                fight.Wait(3);
            }

            fight.Cast(ability);
            fight.Wait(1);

            return fight.Damage(ability)[0].Value;
        }

        AssertRatio(1.0, FirstHit(cursed: true) / FirstHit(cursed: false));
    }
}
