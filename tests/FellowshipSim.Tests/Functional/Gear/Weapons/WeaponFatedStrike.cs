using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class WeaponFatedStrike
{
    [Theory]
    [InlineData("Gunde", 1.0)]
    [InlineData("Mara", 1.04)]
    [InlineData("Tariq", 1.0)]
    public void Fated_Strike_Hits_Its_Target_For_739_Percent_Main_Stat(string hero, double balancing)
    {
        var f = StepFights.Of(hero, weaponAbilityId: FatedStrike.AbilityId).WithoutDamageSpread();

        f.Cast<FatedStrike>();

        AssertRatio(7.39 * balancing, f.Damage<FatedStrike>().Single().Value / f.MainStat());
    }

    [Theory]
    [InlineData("Gunde", 4)]
    [InlineData("Gunde", 6)]
    [InlineData("Mara", 4)]
    [InlineData("Mara", 6)]
    [InlineData("Tariq", 4)]
    [InlineData("Tariq", 6)]
    public void Fated_Strike_Cleaves_Nearby_Enemies_For_287_4_Percent_Reduced_Beyond_3(string hero, int enemies)
    {
        var f = StepFights.Of(hero, enemies: enemies, weaponAbilityId: FatedStrike.AbilityId).WithoutDamageSpread();

        f.Cast<FatedStrike>();

        var hits = f.FirstHitOnEachEnemy("Fated Strike");
        int nearby = enemies - 1;

        using var check = new Checks(f);
        check.Equal(enemies, hits.Count);
        foreach (double cleave in hits.Skip(1))
        {
            check.Ratio(2.874 / 7.39 * Math.Min(1, Math.Sqrt(3.0 / nearby)), cleave / hits[0]);
        }
    }

    [Theory]
    [InlineData("Gunde")]
    [InlineData("Mara")]
    [InlineData("Tariq")]
    public void Fated_Strike_Gives_Glorious_Purpose_For_6_Seconds(string hero)
    {
        var f = StepFights.Of(hero, weaponAbilityId: FatedStrike.AbilityId);

        f.Cast<FatedStrike>();
        double start = f.CompletedAt("Fated Strike");

        f.WaitUntil(start + 6 - 0.1);
        Assert.True(f.Has(FatedStrike.GloriousPurpose));
        f.WaitUntil(start + 6 + 0.1);
        Assert.False(f.Has(FatedStrike.GloriousPurpose));
    }

    [Theory]
    [InlineData("Gunde", "Slaughter", 30.0)]
    [InlineData("Mara", "Maiden of Death", 60.0)]
    [InlineData("Tariq", "Thunder Call", 45.0)]
    public void Glorious_Purpose_Makes_Other_Cooldowns_Recover_3_Times_As_Fast(string hero, string major, double cooldown)
    {
        var f = StepFights.Of(hero, weaponAbilityId: FatedStrike.AbilityId);
        f.FillResources();

        f.Cast<FatedStrike>();
        double purposeEnd = f.CompletedAt("Fated Strike") + 6;
        f.Cast(major);
        double start = f.CompletedAt(major);
        double end = purposeEnd + cooldown - 3 * (purposeEnd - start);

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady(major));
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady(major));
    }
}
