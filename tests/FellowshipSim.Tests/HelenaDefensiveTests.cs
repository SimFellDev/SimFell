using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Helena.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// Helena's defensive abilities, talents and Toughness in a sim, each value a number, on scripted hits through
/// <see cref="SimulationContext.DealDamageTo"/> (magic hits of no flag: no armor, no avoidance, no block unless scripted).
/// The tank passive (× 0.9) is on every hit.
/// </summary>
public class HelenaDefensiveTests
{
    private const double Passive = 0.9;

    private static (SimulationContext Ctx, Helena Hero, EnemyTarget Enemy, ScriptedIncomingHits Hits) Fight(params int[] talents)
    {
        var build = new CharacterBuild { Hero = "Helena", Stamina = 500, PrimaryStat = 200, Talents = [.. talents] };
        var hero = (Helena)HeroImporter.Import(build);
        hero.ResetForIteration();
        var ctx = new SimulationContext(hero) { Deaths = true };
        var hits = new ScriptedIncomingHits(ctx.Outcomes);
        ctx.Outcomes = hits;
        hero.BeginFight(ctx);
        return (ctx, hero, ctx.AddEnemy(1, 1, "Enemy"), hits);
    }

    private static IncomingHit Magic(EnemyTarget enemy, double amount) => new(enemy, 1, "Bolt", amount, DamageSchool.Magic, EffectCalculationFlags.None);

    private static void SetToughness(Helena hero, double share) => hero.Resources.Get(Helena.Toughness).Current = share * Helena.Toughness.Max;

    private static void Cast(SimulationContext ctx, Ability ability, EnemyTarget enemy)
    {
        ctx.BeginCast(ctx.Player, ability, enemy, force: true);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(0.001));
    }

    [Theory]
    [InlineData(0.0, 1.0)]
    [InlineData(0.01, 0.95)]
    [InlineData(0.3, 0.85)]
    [InlineData(0.6, 0.75)]
    [InlineData(0.8, 0.65)]
    public void Toughness_Reduces_Damage_By_Its_Tier_And_Loses_The_Damage_It_Prevented(double share, double multiplier)
    {
        var (ctx, hero, enemy, _) = Fight();
        SetToughness(hero, share);
        var taken = ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1000));
        Assert.Equal(1000 * Passive * multiplier, taken.Amount, 6);
        double r = 1 - multiplier;
        double cost = taken.Amount * (r == 0 ? 0 : r / (1 - r));
        Assert.Equal(Math.Max(0, share - cost / hero.ToughnessMaximum(ctx.CurrentTime)), hero.ToughnessShare, 9);
    }

    [Fact]
    public void Front_Line_Defender_Adds_5_Percent_To_The_Reduction_And_Not_To_The_Cost()
    {
        var (ctx, hero, enemy, _) = Fight(FrontLineDefender.TalentId);
        SetToughness(hero, 0.8);
        var taken = ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1000));
        Assert.Equal(1000 * Passive * 0.60, taken.Amount, 6);
        Assert.Equal(0.8 - taken.Amount * 0.35 / 0.65 / hero.ToughnessMaximum(ctx.CurrentTime), hero.ToughnessShare, 9);
    }

    [Fact]
    public void A_Blocked_Hit_And_Iron_Wall_And_Shields_Ups_First_1_1_Seconds_Cost_No_Toughness()
    {
        var (ctx, hero, enemy, hits) = Fight();
        SetToughness(hero, 0.8);
        hits.Outcome = IncomingHitOutcome.Block;
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Attack", 1000, DamageSchool.Physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags));
        Assert.Equal(0.8, hero.ToughnessShare, 9);
        hits.Outcome = IncomingHitOutcome.Hit;
        hero.Auras.Apply(IronWall.Buff, ctx.CurrentTime);
        ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1000));
        Assert.Equal(0.8, hero.ToughnessShare, 9);
        hero.Auras.Remove(IronWall.Buff, ctx.CurrentTime);
        Assert.Equal(1.1, Helena.ToughnessLossProtection.Duration.TotalSeconds, 9);
        Assert.Equal(12.0, IronWall.Buff.Duration.TotalSeconds);
    }

    [Fact]
    public void Shields_Up_And_Guarded_Veteran_Raise_Block_Chance()
    {
        var (ctx, hero, enemy, _) = Fight(GuardedVeteran.TalentId);
        Assert.Equal(0.15 + 0.05, ctx.MemberStat(ctx.HeroMember, StatType.BlockChance), 9);
        Cast(ctx, hero.GetAbility<ShieldsUp>()!, enemy);
        Assert.Equal(0.15 + 0.05 + 0.25 + 0.05, ctx.MemberStat(ctx.HeroMember, StatType.BlockChance), 9);
        Assert.Equal(12.0, ShieldsUp.Buff.Duration.TotalSeconds);
    }

    [Fact]
    public void Siegebreaker_Grand_Melee_And_Lingering_Concussion_Reduce_A_Hit()
    {
        var (ctx, hero, enemy, _) = Fight();
        hero.Auras.Apply(Siegebreaker.Buff, ctx.CurrentTime);
        Assert.Equal(1000 * Passive * 0.75, ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1000)).Amount, 6);
        hero.Auras.Remove(Siegebreaker.Buff, ctx.CurrentTime);
        Cast(ctx, hero.GetAbility<GrandMelee>()!, enemy);
        Assert.Equal(10.0, GrandMelee.FriendlyAura.Duration.TotalSeconds);
        Assert.Equal(1000 * Passive * 0.8, ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1000)).Amount, 6);
        hero.Auras.Remove(GrandMelee.FriendlyAura, ctx.CurrentTime);
        enemy.Auras.Apply(ShieldSlam.LingeringConcussion, ctx.CurrentTime);
        enemy.Auras.Apply(ShieldSlam.LingeringConcussion, ctx.CurrentTime);
        Assert.Equal(1000 * Passive * 0.97 * 0.97, ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1000)).Amount, 6);
    }

    [Fact]
    public void The_Empowered_Shield_Slam_Barrier_Absorbs_17_43_Strength_For_12_Seconds()
    {
        var (ctx, hero, _, _) = Fight();
        var barrier = hero.GetAbility<HoldTheLine>()!.ApplyBarrier(ctx)!;
        double expected = 17.43 * hero.PrimaryAttribute(ctx.CurrentTime) * (1 + hero.Expertise(ctx.CurrentTime));
        Assert.Equal(expected, barrier.Amount, 6);
        Assert.Equal(12.0, (barrier.EndTime - ctx.CurrentTime).TotalSeconds, 6);
        Assert.Equal(1.0, barrier.ConsumptionScaler);
        var (ctx2, hero2, _, _) = Fight(UnscarredSoul.TalentId);
        Assert.Equal(0.8, hero2.GetAbility<HoldTheLine>()!.ApplyBarrier(ctx2)!.ConsumptionScaler, 9);
    }

    [Theory]
    [InlineData(false, 6, 0.05)]
    [InlineData(true, 12, 0.04)]
    public void Blood_Rally_Heals_A_Share_Of_Max_Health_Each_Second(bool lingeringRush, int ticks, double share)
    {
        var (ctx, hero, enemy, _) = lingeringRush ? Fight(LingeringRush.TalentId) : Fight();
        double max = ctx.HeroMember.Health.Max;
        ctx.HeroMember.Health.Lose(0.9 * max, ctx);
        var heals = new List<double>();
        hero.OnHealingDone += (done, ability, _, _) => { if (ability?.Id == 1003098) heals.Add(done.Amount); };
        Cast(ctx, hero.GetAbility<SweepingStrike>()!, enemy);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(ticks + 2));
        Assert.Equal(ticks, heals.Count);
        Assert.All(heals, h => Assert.Equal(share * max, h, 6));
    }

    [Fact]
    public void Defiance_Is_Up_Under_80_Percent_Health_With_Block_And_Healing_Taken()
    {
        var (ctx, hero, _, _) = Fight(Defiance.TalentId);
        double max = ctx.HeroMember.Health.Max;
        ctx.HeroMember.Health.Lose(0.1 * max, ctx);
        Assert.False(hero.Auras.HasAura(Defiance.Buff, ctx.CurrentTime));
        ctx.HeroMember.Health.Lose(0.15 * max, ctx);
        Assert.True(hero.Auras.HasAura(Defiance.Buff, ctx.CurrentTime));
        Assert.Equal(0.15 + 0.05, ctx.MemberStat(ctx.HeroMember, StatType.BlockChance), 9);
        Assert.Equal(1.2, ctx.MemberStat(ctx.HeroMember, StatType.IncomingHealMultiplier), 9);
    }

    [Fact]
    public void Gleaming_Shield_Adds_3_Percent_Of_The_Base_Armor_A_Stack_Before_The_Oak()
    {
        foreach (bool oak in new[] { false, true })
        {
            var build = new CharacterBuild { Hero = "Helena", Stamina = 500, PrimaryStat = 200, Armor = 1705, Talents = [GleamingShield.TalentId] };
            if (oak) build.Augmentations.Add(new BuildEntry(Core.Customization.ProtectiveEnchants.TheOak.ProtectiveEnchantId, 1, "The Oak"));
            var hero = (Helena)HeroImporter.Import(build);
            hero.ResetForIteration();
            var ctx = new SimulationContext(hero);
            hero.BeginFight(ctx);
            var buff = hero.Talents.OfType<GleamingShield>().Single().Buff;
            // The base is the build's Armor, ÷ 1.25 with The Oak: 1705 or 1364.
            double baseArmor = oak ? 1364 : 1705;
            Assert.Equal(0.03 * baseArmor, buff.Modifiers.Single().Value, 9);
            for (int i = 0; i < 10; i++) hero.Auras.Apply(buff, ctx.CurrentTime);
            // (base + 10 × 0.03 × base) × The Oak's 1.25: the build's Armor × 1.3 either way.
            Assert.Equal(1705 * 1.3, ctx.MemberStat(ctx.HeroMember, StatType.Armor), 6);
            Assert.Equal(1705 * 1.3, hero.Armor(ctx.CurrentTime), 6);
        }

        // With Stoic's Teachings - II (Diamond 1000, Armor +120) the stacks are of the gear's Armor alone: a build's Armor of
        // 1855 is (1364 + 120) × 1.25, and 10 stacks give (1364 + 409.2 + 120) × 1.25 (mThk4v1f8WGbBd7Q fight 1's build).
        var stoic = new CharacterBuild { Hero = "Helena", Stamina = 500, PrimaryStat = 200, Armor = 1855, Talents = [GleamingShield.TalentId] };
        stoic.Augmentations.Add(new BuildEntry(Core.Customization.ProtectiveEnchants.TheOak.ProtectiveEnchantId, 1, "The Oak"));
        stoic.GemPower[Core.Customization.Gems.GemColor.Diamond] = 1000;
        var helena = (Helena)HeroImporter.Import(stoic);
        helena.ResetForIteration();
        var fight = new SimulationContext(helena);
        helena.BeginFight(fight);
        var gleaming = helena.Talents.OfType<GleamingShield>().Single().Buff;
        Assert.Equal(0.03 * 1364, gleaming.Modifiers.Single().Value, 9);
        for (int i = 0; i < 10; i++) helena.Auras.Apply(gleaming, fight.CurrentTime);
        Assert.Equal((1364 + 409.2 + 120) * 1.25, fight.MemberStat(fight.HeroMember, StatType.Armor), 6);
    }

    [Fact]
    public void Second_Wind_Comes_At_30_Percent_Of_Max_Health_Prevented()
    {
        var (ctx, hero, enemy, _) = Fight(SecondWind.TalentId);
        double max = ctx.HeroMember.Health.Max;
        // At tier 4 each 1000 taken prevented 1000 × 0.35 / 0.65.
        double perHit = 1000 * Passive * 0.65 * 0.35 / 0.65;
        int needed = (int)Math.Ceiling(0.3 * max / perHit);
        for (int i = 0; i < needed - 1; i++)
        {
            SetToughness(hero, 1.0);
            ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1000));
        }
        Assert.False(hero.Auras.HasAura(SecondWind.Buff, ctx.CurrentTime));
        SetToughness(hero, 1.0);
        ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1000));
        Assert.True(hero.Auras.HasAura(SecondWind.Buff, ctx.CurrentTime));
        Assert.Equal(14.0, SecondWind.Buff.Duration.TotalSeconds);
    }

    [Fact]
    public void Toughness_Decays_1_Percent_Each_10_Seconds_From_The_First_Hit()
    {
        var (ctx, hero, enemy, _) = Fight();
        SetToughness(hero, 0.0001);
        ctx.DealDamageTo(ctx.HeroMember, Magic(enemy, 1));
        SetToughness(hero, 0.5);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(10.001));
        Assert.Equal(0.49, hero.ToughnessShare, 9);
        ctx.RunUntil(ctx.CurrentTime + SimTime.FromSeconds(10));
        Assert.Equal(0.48, hero.ToughnessShare, 9);
    }
}
