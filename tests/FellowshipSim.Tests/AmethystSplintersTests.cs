using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class AmethystSplintersTests
{
    private const int CritLogId = 999_999;

    private readonly record struct SplinterTick(double Time, double Amount);

    private readonly record struct SplinterHealTick(double Time, double Raw, bool Periodic);

    private static List<SplinterTick> Ticks(params double[] crits) => Ticks(diedAt: null, crits);

    private static List<SplinterTick> Ticks(double? diedAt, params double[] crits)
    {
        var hero = HeroImporter.Import(new CharacterBuild
        {
            Hero = "Mara",
            PrimaryStat = 1000,
            Augmentations = [new BuildEntry(AmethystSplinters.AspectId, 4)],
        });
        var ctx = new SimulationContext(hero);
        var target = ctx.AddEnemy(101, 1, "Training Dummy 1", maxHealth: 100_000_000);
        hero.CurrentTarget = target;
        var ticks = new List<SplinterTick>();
        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.AbilityId == LogIds.Effect(AmethystSplinters.DotEffectId)) ticks.Add(new SplinterTick(ctx.CurrentTime.TotalSeconds, dmg.Amount));
        };
        foreach (var crit in crits)
            ctx.ScheduleAt(SimTime.FromSeconds(crit), c => c.ApplyDamage(hero, target, 1000.0, CritLogId, TallyName.Of("Crit"), canCrit: true, 1.0, 1.0, forcedCrit: true));
        if (diedAt is { } died) ctx.ScheduleAt(SimTime.FromSeconds(died), hero.TriggerDied);
        ctx.RunUntil(SimTime.FromSeconds(20));
        return ticks;
    }

    [Fact]
    public void A_Crit_Keeps_The_Rhythm_And_The_Eight_Seconds_End_With_A_Partial_Tick()
    {
        var ticks = Ticks(0.0, 1.0);

        Assert.Equal([2.0, 4.0, 6.0, 8.0, 9.0 + AuraContainer.ExpiryLagSeconds], ticks.Select(t => Math.Round(t.Time, 3)), (a, b) => Math.Abs(a - b) < 0.002);
        Assert.InRange(ticks[4].Amount / ticks[3].Amount, 0.4, 0.62);
    }

    [Fact]
    public void The_Heros_Death_Ends_The_Splinter_With_No_Partial_Tick()
    {
        var ticks = Ticks(diedAt: 5.0, crits: 0.0);

        Assert.Equal([2.0, 4.0], ticks.Select(t => Math.Round(t.Time, 3)), (a, b) => Math.Abs(a - b) < 0.002);
    }

    [Fact]
    public void A_Crit_After_The_Eight_Seconds_Starts_A_New_Rhythm()
    {
        var ticks = Ticks(0.0, 1.0, 9.5);

        Assert.Equal(11.5, ticks[5].Time, 3);
    }

    private sealed class TestHeal(Hero owner) : Ability(owner, 1, "Test Heal")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    [Fact]
    public void A_Crit_Heal_Heals_The_Share_Of_Its_Raw_Heal_Over_Eight_Seconds()
    {
        var hero = HeroImporter.Import(new CharacterBuild
        {
            Hero = "Xavian",
            PrimaryStat = 1000,
            Augmentations = [new BuildEntry(AmethystSplinters.AspectId, 4)],
        });
        var ctx = new SimulationContext(hero);
        ctx.AddEnemy(101, 1, "Training Dummy 1", maxHealth: 100_000_000);
        var member = ctx.HeroMember;
        var heal = new TestHeal(hero);
        var ticks = new List<SplinterHealTick>();
        hero.OnHealingDone += (done, ability, _, c) =>
        {
            if (ability != heal) ticks.Add(new SplinterHealTick(c.CurrentTime.TotalSeconds, done.Amount + done.Overheal, done.IsPeriodic));
        };
        ctx.ScheduleAt(SimTime.Zero, c => c.ApplyHeal(hero, heal, member, 2000.0, canCrit: true, critChance: 1.0, critMultiplier: 2.0, spread: 0.0));
        ctx.ScheduleAt(SimTime.FromSeconds(3), c => c.ApplyHeal(hero, heal, member, 1000.0, canCrit: true, critChance: 1.0, critMultiplier: 2.0, spread: 0.0));
        ctx.RunUntil(SimTime.FromSeconds(20));

        Assert.All(ticks, t => Assert.True(t.Periodic));
        Assert.Equal(2.0, ticks[0].Time, 3);
        Assert.Equal(110.0, ticks[0].Raw, 6);
        Assert.Equal(4.0, ticks[1].Time, 3);
        Assert.Equal(123.75, ticks[1].Raw, 6);
        Assert.Equal([2.0, 4.0, 6.0, 8.0, 10.0], ticks.Take(5).Select(t => Math.Round(t.Time, 3)));
        Assert.Equal(123.75 / 2, ticks[^1].Raw, 6);
        Assert.Equal(6, ticks.Count);
    }
}
