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
        var f = StepFights.Tariq(enemies: 3, weaponAbilityId: FatedStrike.AbilityId, legendaries: [ExecutionersGrin.LegsItemId]);
        var procs = f.ForceProcs(key => key == ExecutionersGrin.ProcKey ? false : null);

        f.Cast(ability);

        Assert.Equal([0.06], procs.ChancesOf(ExecutionersGrin.ProcKey));
    }

    [Fact]
    public void Executioners_Grin_Lasts_8_Seconds()
    {
        var f = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]);
        f.ForceProcs(key => key == ExecutionersGrin.ProcKey ? true : null);

        f.Cast<WildSwing>();
        double end = f.CompletedAt("Wild Swing") + 8.0;

        f.WaitUntil(end - 0.1);
        Assert.True(f.Has(ExecutionersGrin.Buff));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(ExecutionersGrin.Buff));
    }

    [Fact]
    public void Executioners_Grin_Stacks_Up_To_2()
    {
        var f = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]);
        f.ForceProcs(key => key == ExecutionersGrin.ProcKey ? true : null);

        f.Cast<WildSwing>();
        f.CastWhenReady("Wild Swing");
        f.CastWhenReady("Wild Swing");

        Assert.Equal(2, f.Stacks(ExecutionersGrin.Buff));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Executioners_Grin_Makes_Culling_Strike_Usable_At_Full_Health(bool grin)
    {
        var f = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]);
        f.ForceProcs(key => key == ExecutionersGrin.ProcKey ? false : null);
        if (grin) f.Apply(ExecutionersGrin.Buff);

        Assert.Equal(grin, f.TryCast<CullingStrike>().Succeeded);
    }

    [Fact]
    public void Executioners_Grin_Culling_Strike_Costs_No_Fury_And_Rolls_No_Spirit_Refund()
    {
        var f = StepFights.Tariq(spirit: 0.2, legendaries: [ExecutionersGrin.LegsItemId]);
        var procs = f.ForceProcs(key => key is ExecutionersGrin.ProcKey or Hero.SpiritRefundProc ? false : null);
        f.Set(Tariq.Fury, 50);
        f.SetHealth(0.2);
        f.Apply(ExecutionersGrin.Buff);

        f.Cast<CullingStrike>();

        using var check = new Checks(f);
        check.Equal(0, f.Spends("Fury").Count);
        check.Equal(50, f.Amount(Tariq.Fury));
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
    }

    [Fact]
    public void Executioners_Grin_Culling_Strike_Deals_As_If_It_Spent_30_Fury()
    {
        double CullingStrikeHit(bool grin)
        {
            var f = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]).WithoutDamageSpread();
            f.ForceProcs(key => key == ExecutionersGrin.ProcKey ? false : null);
            f.SetHealth(0.2);
            if (grin) f.Apply(ExecutionersGrin.Buff);

            f.Cast<CullingStrike>();

            return f.Damage<CullingStrike>().Single().Value;
        }

        AssertRatio(13.0, CullingStrikeHit(true) / CullingStrikeHit(false));
    }

    [Fact]
    public void Executioners_Grin_Culling_Strike_Uses_One_Stack()
    {
        var f = StepFights.Tariq(legendaries: [ExecutionersGrin.LegsItemId]);
        f.ForceProcs(key => key == ExecutionersGrin.ProcKey ? false : null);
        f.Apply(ExecutionersGrin.Buff, stacks: 2);

        f.Cast<CullingStrike>();

        Assert.Equal(1, f.Stacks(ExecutionersGrin.Buff));
    }

    [Fact]
    public void Thundering_Vortex_Makes_Chain_Lightning_Give_1_8_Fury_Per_Hit()
    {
        var f = StepFights.Tariq(legendaries: [ThunderingVortex.ChestItemId]);

        f.Cast<ThunderCall>();
        f.Cast<ChainLightning>();

        using var check = new Checks(f);
        check.Equal(6, f.Gains("Fury").Count);
        foreach (var gain in f.Gains("Fury")) check.Equal(1.2 * 1.5, gain.Value, 1e-9, what: "a Chain Lightning hit's Fury");
    }

    [Fact]
    public void Thundering_Vortex_Gives_A_Stack_Per_Chain_Lightning_Bounce()
    {
        var f = StepFights.Tariq(enemies: 3, legendaries: [ThunderingVortex.ChestItemId]);

        f.Cast<ThunderCall>();
        f.Cast<ChainLightning>();

        Assert.Equal(5, f.Stacks(ThunderingVortex.Buff));
    }

    [Theory]
    [InlineData(19, 1.0)]
    [InlineData(20, 2.0)]
    public void Thundering_Vortex_At_20_Stacks_Doubles_The_Next_Chain_Lightning(int stacks, double times)
    {
        List<double> ChainLightningHits(int stacks)
        {
            var f = StepFights.Tariq(legendaries: [ThunderingVortex.ChestItemId]).WithoutDamageSpread();
            if (stacks > 0) f.Apply(ThunderingVortex.Buff, stacks: stacks);

            f.Cast<ThunderCall>();
            f.Cast<ChainLightning>();

            return f.Damage<ChainLightning>().Select(hit => hit.Value).ToList();
        }

        var vortexHits = ChainLightningHits(stacks);
        var plainHits = ChainLightningHits(0);

        using var check = new Checks();
        check.Equal(6, vortexHits.Count);
        for (int i = 0; i < vortexHits.Count; i++) check.Ratio(times, vortexHits[i] / plainHits[i], what: $"hit {i + 1}");
    }

    [Theory]
    [InlineData(19, 24)]
    [InlineData(20, 5)]
    [InlineData(30, 15)]
    public void Thundering_Vortex_Empowered_Chain_Lightning_Uses_20_Stacks(int stacks, int left)
    {
        var f = StepFights.Tariq(legendaries: [ThunderingVortex.ChestItemId]);
        f.Apply(ThunderingVortex.Buff, stacks: stacks);

        f.Cast<ThunderCall>();
        f.Cast<ChainLightning>();

        Assert.Equal(left, f.Stacks(ThunderingVortex.Buff));
    }

    [Fact]
    public void Thundering_Vortex_Stacks_Up_To_40()
    {
        var f = StepFights.Tariq(enemies: 10, talents: [AceOfSpades.TalentId], legendaries: [ThunderingVortex.ChestItemId]);
        f.Set(Tariq.Fury, 100);
        int rolls = 0;
        f.ForceProcs(key => key == AceOfSpades.ProcKey ? rolls++ < 10 : null);

        f.Cast<HammerStorm>();
        f.Wait(1.0);

        using var check = new Checks(f);
        check.Equal(10 * 6, f.Damage<ChainLightning>().Count);
        check.Equal(40, f.Stacks(ThunderingVortex.Buff));
    }

    [Fact]
    public void Slayers_Mosh_Marks_Every_Enemy_Leap_Smash_Hits()
    {
        var f = StepFights.Tariq(enemies: 3, legendaries: [SlayersMosh.HeadItemId]);

        f.Cast<LeapSmash>(crit: false);
        f.Wait(0.5);

        using var check = new Checks(f);
        check.Equal(3, f.Damage<LeapSmash>().Count);
        foreach (var enemy in f.Enemies()) check.True(f.Has(SlayersMosh.Debuff, on: enemy), what: $"{enemy.Name} has Slayer's Mosh");
    }

    [Fact]
    public void Slayers_Mosh_Lasts_6_Seconds()
    {
        var f = StepFights.Tariq(legendaries: [SlayersMosh.HeadItemId]);

        f.Cast<LeapSmash>(crit: false);
        f.Wait(0.5);
        double end = f.Damage<LeapSmash>().Single().Time.TotalSeconds + 6.0;

        f.WaitUntil(end - 0.1);
        Assert.True(f.Has(SlayersMosh.Debuff, on: f.Enemy));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(SlayersMosh.Debuff, on: f.Enemy));
    }

    [Theory]
    [InlineData(-0.1, 1.2)]
    [InlineData(0.1, 1.0)]
    public void Slayers_Mosh_Makes_The_Enemy_Take_20_Percent_More_Damage(double fromEnd, double times)
    {
        double SkullCrusherHit(bool leap)
        {
            var f = StepFights.Tariq(legendaries: [SlayersMosh.HeadItemId]).WithoutDamageSpread();
            f.Set(Tariq.Fury, 100);

            if (leap)
            {
                f.Cast<LeapSmash>(crit: false);
                f.Wait(0.5);
                f.WaitUntil(f.Damage<LeapSmash>().Single().Time.TotalSeconds + 6.0 + fromEnd);
            }
            f.Cast<SkullCrusher>();

            return f.Damage<SkullCrusher>().Single().Value;
        }

        AssertRatio(times, SkullCrusherHit(true) / SkullCrusherHit(false));
    }
}
