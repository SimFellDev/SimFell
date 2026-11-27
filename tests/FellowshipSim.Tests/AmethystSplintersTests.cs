using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>Amethyst Splinter is a damage over time: its duration ends with a partial tick, and the next crit starts a new rhythm.</summary>
public class AmethystSplintersTests
{
    private const int CritLogId = 999_999;

    /// <summary>The splinter ticks of crits at <paramref name="crits"/> on one enemy, until 20s.</summary>
    private static List<(double Time, double Amount)> Ticks(params double[] crits) => Ticks(diedAt: null, crits);

    private static List<(double Time, double Amount)> Ticks(double? diedAt, params double[] crits)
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
        var ticks = new List<(double Time, double Amount)>();
        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.AbilityId == LogIds.Effect(AmethystSplinters.DotEffectId)) ticks.Add((ctx.CurrentTime.TotalSeconds, dmg.Amount));
        };
        foreach (double crit in crits)
            ctx.ScheduleAt(SimTime.FromSeconds(crit), c => c.ApplyDamage(hero, target, 1000.0, CritLogId, "Crit", canCrit: true, 1.0, 1.0, forcedCrit: true));
        if (diedAt is { } died) ctx.ScheduleAt(SimTime.FromSeconds(died), hero.TriggerDied);
        ctx.RunUntil(SimTime.FromSeconds(20));
        return ticks;
    }

    [Fact]
    public void A_Crit_Keeps_The_Rhythm_And_The_Eight_Seconds_End_With_A_Partial_Tick()
    {
        // The crit restarts the duration: ticks on its period, and a part of a period's progress at the end.
        var ticks = Ticks(0.0, 1.0);

        Assert.Equal([2.0, 4.0, 6.0, 8.0, 9.0 + AuraContainer.ExpiryLagSeconds], ticks.Select(t => Math.Round(t.Time, 3)), (a, b) => Math.Abs(a - b) < 0.002);
        // A simulated hit rolls the engine's damage spread.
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

        // The new rhythm's first tick is one period after the crit.
        Assert.Equal(11.5, ticks[5].Time, 3);
    }

    /// <summary>A test heal of an amount of 0 Strength: its crit and spread come from the heals' script.</summary>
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
        var ticks = new List<(double Time, double Raw, bool Periodic)>();
        hero.OnHealingDone += (done, ability, _, c) =>
        {
            if (ability != heal) ticks.Add((c.CurrentTime.TotalSeconds, done.Amount + done.Overheal, done.IsPeriodic));
        };
        // A crit of 4000, all overhealing at full health, at 0 s; a second crit of 2000 at 3 s.
        ctx.ScheduleAt(SimTime.Zero, c => c.ApplyHeal(hero, heal, member, 2000.0, canCrit: true, critChance: 1.0, critMultiplier: 2.0, spread: 0.0));
        ctx.ScheduleAt(SimTime.FromSeconds(3), c => c.ApplyHeal(hero, heal, member, 1000.0, canCrit: true, critChance: 1.0, critMultiplier: 2.0, spread: 0.0));
        ctx.RunUntil(SimTime.FromSeconds(20));

        // Rank 4's 11%: 4000 x 0.11 / 4 = 110 a tick every 2 s, with no tick at the crit.
        Assert.All(ticks, t => Assert.True(t.Periodic));
        Assert.Equal(2.0, ticks[0].Time, 3);
        Assert.Equal(110.0, ticks[0].Raw, 6);
        // At 3 s: the 5 s left are 2.5 unhasted ticks of 110, and 2000 x 0.11 joins them: (275 + 220) / 4 = 123.75, on the
        // same rhythm, the duration restarted to 11 s.
        Assert.Equal(4.0, ticks[1].Time, 3);
        Assert.Equal(123.75, ticks[1].Raw, 6);
        Assert.Equal([2.0, 4.0, 6.0, 8.0, 10.0], ticks.Take(5).Select(t => Math.Round(t.Time, 3)));
        // The last tick is partial: 1 s of a 2 s period at 11 s, half a tick.
        Assert.Equal(123.75 / 2, ticks[^1].Raw, 6);
        Assert.Equal(6, ticks.Count);
    }
}
