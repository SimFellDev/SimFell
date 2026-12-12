using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;

namespace FellowshipSim.Tests.Functional;

public class TariqLegendaries
{
    [Theory]
    [InlineData("Wild Swing")]
    [InlineData("Fated Strike")]
    public void Executioners_Grin_Has_A_6_Percent_Chance_On_Every_Cast(string ability)
    {
        var fight = StepFights.Tariq(enemies: 3, weaponAbilityId: FatedStrike.AbilityId, legendaries: [ExecutionersGrin.LegsItemId]);
        var procs = fight.ForceProcs(key => key == ExecutionersGrin.ProcKey ? false : null);

        fight.Cast(ability);

        Assert.Equal([0.06], procs.ChancesOf(ExecutionersGrin.ProcKey));
    }

    [Fact]
    public void Executioners_Grin_Lasts_8_Seconds()
    {
        var fight = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]);
        fight.ForceProcs(key => key == ExecutionersGrin.ProcKey ? true : null);

        fight.Cast<WildSwing>();
        var end = fight.CompletedAt("Wild Swing") + 8.0;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.Has(ExecutionersGrin.Buff));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.Has(ExecutionersGrin.Buff));
    }

    [Fact]
    public void Executioners_Grin_Stacks_Up_To_2()
    {
        var fight = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]);
        fight.ForceProcs(key => key == ExecutionersGrin.ProcKey ? true : null);

        fight.Cast<WildSwing>();
        fight.CastWhenReady("Wild Swing");
        fight.CastWhenReady("Wild Swing");

        Assert.Equal(2, fight.Stacks(ExecutionersGrin.Buff));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Executioners_Grin_Makes_Culling_Strike_Usable_At_Full_Health(bool grin)
    {
        var fight = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]);
        fight.ForceProcs(key => key == ExecutionersGrin.ProcKey ? false : null);
        if (grin) fight.Apply(ExecutionersGrin.Buff);

        Assert.Equal(grin, fight.TryCast<CullingStrike>().Succeeded);
    }

    [Fact]
    public void Executioners_Grin_Culling_Strike_Costs_No_Fury_And_Rolls_No_Spirit_Refund()
    {
        var fight = StepFights.Tariq(spirit: 0.2, legendaries: [ExecutionersGrin.LegsItemId]);
        var procs = fight.ForceProcs(key => key == ExecutionersGrin.ProcKey || key == Hero.SpiritRefundProc ? false : null);
        fight.Set(Tariq.Fury, 50);
        fight.SetHealth(0.2);
        fight.Apply(ExecutionersGrin.Buff);

        fight.Cast<CullingStrike>();

        using var check = new Checks(fight);
        check.Equal(0, fight.Spends("Fury").Count);
        check.Equal(50, fight.Amount(Tariq.Fury));
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
    }

    [Fact]
    public void Executioners_Grin_Culling_Strike_Deals_As_If_It_Spent_30_Fury()
    {
        double CullingStrikeHit(bool grin)
        {
            var fight = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]).WithoutDamageSpread();
            fight.ForceProcs(key => key == ExecutionersGrin.ProcKey ? false : null);
            fight.SetHealth(0.2);
            if (grin) fight.Apply(ExecutionersGrin.Buff);

            fight.Cast<CullingStrike>();

            return fight.Damage<CullingStrike>().Single().Value;
        }

        AssertRatio(13.0, CullingStrikeHit(true) / CullingStrikeHit(false));
    }

    [Fact]
    public void Executioners_Grin_Culling_Strike_Uses_One_Stack()
    {
        var fight = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]);
        fight.ForceProcs(key => key == ExecutionersGrin.ProcKey ? false : null);
        fight.Apply(ExecutionersGrin.Buff, stacks: 2);

        fight.Cast<CullingStrike>();

        Assert.Equal(1, fight.Stacks(ExecutionersGrin.Buff));
    }

    [Fact]
    public void Thundering_Vortex_Makes_Chain_Lightning_Give_1_8_Fury_Per_Hit()
    {
        var fight = StepFights.Tariq(legendaries: [ThunderingVortex.ChestItemId]);

        fight.Cast<ThunderCall>();
        fight.Cast<ChainLightning>();

        using var check = new Checks(fight);
        check.Equal(6, fight.Gains("Fury").Count);
        foreach (var gain in fight.Gains("Fury")) check.Equal(1.2 * 1.5, gain.Value, 1e-9, what: "a Chain Lightning hit's Fury");
    }

    [Fact]
    public void Thundering_Vortex_Gives_A_Stack_Per_Chain_Lightning_Bounce()
    {
        var fight = StepFights.Tariq(enemies: 3, legendaries: [ThunderingVortex.ChestItemId]);

        fight.Cast<ThunderCall>();
        fight.Cast<ChainLightning>();

        Assert.Equal(5, fight.Stacks(ThunderingVortex.Buff));
    }

    [Theory]
    [InlineData(19, 1.0)]
    [InlineData(20, 2.0)]
    public void Thundering_Vortex_At_20_Stacks_Doubles_The_Next_Chain_Lightning(int stacks, double times)
    {
        List<double> ChainLightningHits(int stacks)
        {
            var fight = StepFights.Tariq(legendaries: [ThunderingVortex.ChestItemId]).WithoutDamageSpread();
            if (stacks > 0) fight.Apply(ThunderingVortex.Buff, stacks: stacks);

            fight.Cast<ThunderCall>();
            fight.Cast<ChainLightning>();

            return fight.Damage<ChainLightning>().Select(hit => hit.Value).ToList();
        }

        var vortexHits = ChainLightningHits(stacks);
        var plainHits = ChainLightningHits(0);

        using var check = new Checks();
        check.Equal(6, vortexHits.Count);
        for (var i = 0; i < vortexHits.Count; i++) check.Ratio(times, vortexHits[i] / plainHits[i], what: $"hit {i + 1}");
    }

    [Theory]
    [InlineData(19, 24)]
    [InlineData(20, 5)]
    [InlineData(30, 15)]
    public void Thundering_Vortex_Empowered_Chain_Lightning_Uses_20_Stacks(int stacks, int left)
    {
        var fight = StepFights.Tariq(legendaries: [ThunderingVortex.ChestItemId]);
        fight.Apply(ThunderingVortex.Buff, stacks: stacks);

        fight.Cast<ThunderCall>();
        fight.Cast<ChainLightning>();

        Assert.Equal(left, fight.Stacks(ThunderingVortex.Buff));
    }

    [Fact]
    public void Thundering_Vortex_Stacks_Up_To_40()
    {
        var fight = StepFights.Tariq(enemies: 10, talents: [AceOfSpades.TalentId], legendaries: [ThunderingVortex.ChestItemId]);
        fight.Set(Tariq.Fury, 100);
        var rolls = 0;
        fight.ForceProcs(key => key == AceOfSpades.ProcKey ? rolls++ < 10 : null);

        fight.Cast<HammerStorm>();
        fight.Wait(1.0);

        using var check = new Checks(fight);
        check.Equal(10 * 6, fight.Damage<ChainLightning>().Count);
        check.Equal(40, fight.Stacks(ThunderingVortex.Buff));
    }

    [Fact]
    public void Slayers_Mosh_Marks_Every_Enemy_Leap_Smash_Hits()
    {
        var fight = StepFights.Tariq(enemies: 3, legendaries: [SlayersMosh.HeadItemId]);

        fight.Cast<LeapSmash>(crit: false);
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(3, fight.Damage<LeapSmash>().Count);
        foreach (var enemy in fight.Enemies()) check.True(fight.Has(SlayersMosh.Debuff, on: enemy), what: $"{enemy.Name} has Slayer's Mosh");
    }

    [Fact]
    public void Slayers_Mosh_Lasts_6_Seconds()
    {
        var fight = StepFights.Tariq(legendaries: [SlayersMosh.HeadItemId]);

        fight.Cast<LeapSmash>(crit: false);
        fight.Wait(0.5);
        var end = fight.Damage<LeapSmash>().Single().Time.TotalSeconds + 6.0;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.Has(SlayersMosh.Debuff, on: fight.Enemy));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.Has(SlayersMosh.Debuff, on: fight.Enemy));
    }

    [Theory]
    [InlineData(-0.1, 1.2)]
    [InlineData(0.1, 1.0)]
    public void Slayers_Mosh_Makes_The_Enemy_Take_20_Percent_More_Damage(double fromEnd, double times)
    {
        double SkullCrusherHit(bool leap)
        {
            var fight = StepFights.Tariq(legendaries: [SlayersMosh.HeadItemId]).WithoutDamageSpread();
            fight.Set(Tariq.Fury, 100);

            if (leap)
            {
                fight.Cast<LeapSmash>(crit: false);
                fight.Wait(0.5);
                fight.WaitUntil(fight.Damage<LeapSmash>().Single().Time.TotalSeconds + 6.0 + fromEnd);
            }
            fight.Cast<SkullCrusher>();

            return fight.Damage<SkullCrusher>().Single().Value;
        }

        AssertRatio(times, SkullCrusherHit(true) / SkullCrusherHit(false));
    }
}
