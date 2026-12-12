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
        var fight = StepFights.Of(hero, weaponAbilityId: FatedStrike.AbilityId).WithoutDamageSpread();

        fight.Cast<FatedStrike>();

        AssertRatio(7.39 * balancing, fight.Damage<FatedStrike>().Single().Value / fight.MainStat());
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
        var fight = StepFights.Of(hero, enemies: enemies, weaponAbilityId: FatedStrike.AbilityId).WithoutDamageSpread();

        fight.Cast<FatedStrike>();

        var hits = fight.FirstHitOnEachEnemy("Fated Strike");
        var nearby = enemies - 1;

        using var check = new Checks(fight);
        check.Equal(enemies, hits.Count);
        foreach (var cleave in hits.Skip(1))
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
        var fight = StepFights.Of(hero, weaponAbilityId: FatedStrike.AbilityId);

        fight.Cast<FatedStrike>();
        var start = fight.CompletedAt("Fated Strike");

        fight.WaitUntil(start + 6 - 0.1);
        Assert.True(fight.Has(FatedStrike.GloriousPurpose));
        fight.WaitUntil(start + 6 + 0.1);
        Assert.False(fight.Has(FatedStrike.GloriousPurpose));
    }

    [Theory]
    [InlineData("Gunde", "Slaughter", 30.0)]
    [InlineData("Mara", "Maiden of Death", 60.0)]
    [InlineData("Tariq", "Thunder Call", 45.0)]
    public void Glorious_Purpose_Makes_Other_Cooldowns_Recover_3_Times_As_Fast(string hero, string major, double cooldown)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: FatedStrike.AbilityId);
        fight.FillResources();

        fight.Cast<FatedStrike>();
        var purposeEnd = fight.CompletedAt("Fated Strike") + 6;
        fight.Cast(major);
        var start = fight.CompletedAt(major);
        var end = purposeEnd + cooldown - 3 * (purposeEnd - start);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(major));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(major));
    }
}
