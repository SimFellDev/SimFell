using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Meiko;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class EverlastingSpiritTests
{
    private readonly record struct Pulse(double At, double Amount);

    private readonly record struct MeikoFight(SimulationContext Ctx, Meiko Meiko, List<Pulse> Pulses);

    private static MeikoFight Fight(int enemies = 1)
    {
        var hero = (Meiko)HeroImporter.Import(new CharacterBuild
        {
            Hero = "Meiko", PrimaryStat = 200, Stamina = 500, LegendaryItemIds = [5900],
        });
        var ctx = new SimulationContext(hero) { Deaths = false };
        ctx.MakeParty([]);
        ctx.Outcomes = new ScriptedHeals(new ScriptedIncomingHits(new NoDamageSpread(ctx.Outcomes)))
            { Outcome = new HealOutcome(false, 1.0) };
        for (var i = 0; i < enemies; i++) ctx.AddEnemy(1_000_000_000, i + 1, $"Enemy {i + 1}");
        hero.BeginFight(ctx);
        var pulses = new List<Pulse>();
        hero.OnDamageDealtBy(1002450, (in DamageContext hit) => pulses.Add(new Pulse(hit.Timestamp.TotalSeconds, hit.IsCrit ? hit.Amount / hero.CritMultiplier(hit.Timestamp) : hit.Amount)));
        return new MeikoFight(ctx, hero, pulses);
    }

    private static void Soothe(SimulationContext ctx, Meiko meiko, int stacks)
    {
        if (stacks > 0) meiko.Auras.Apply(Serenity.Stacks, ctx.CurrentTime, stacks);
        meiko.GetAbility<Serenity>()!.Execute(ctx, ctx.ActiveEnemies[0]);
    }

    private static double Taken(SimulationContext ctx) =>
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(ctx.ActiveEnemies[0], 11, "Strike", 1000, DamageSchool.Magic, TestFlags.NoRoll)).Amount;

    [Fact]
    public void The_Pulse_Comes_At_The_Serenity_Cast_And_None_When_The_Buff_Ends()
    {
        var (ctx, meiko, pulses) = Fight();
        Soothe(ctx, meiko, 10);
        Assert.Single(pulses);
        Assert.Equal(0.0, pulses[0].At, 6);
        Assert.Equal(9.0, EverlastingSpirit.Buff.Duration.TotalSeconds, 9);
        ctx.RunUntil(SimTime.FromSeconds(20));
        Assert.Single(pulses);
        Assert.False(meiko.Auras.HasAura(EverlastingSpirit.Buff, ctx.CurrentTime));
    }

    [Theory]
    [InlineData(0, 0.35)]
    [InlineData(10, 1.75)]
    [InlineData(50, 7.35)]
    public void The_Pulse_Is_35_Percent_Of_Agility_And_40_Percent_More_Of_It_A_Stack(int stacks, double coefficient)
    {
        var (ctx, meiko, pulses) = Fight();
        Soothe(ctx, meiko, stacks);
        var now = ctx.CurrentTime;
        var expected = coefficient * meiko.PrimaryAttribute(now) * (1 + meiko.Expertise(now)) * meiko.DamageScale(now);
        Assert.Equal(expected, Assert.Single(pulses).Amount, 6);
    }

    [Fact]
    public void The_Pulse_Falls_Off_Beyond_5_Enemies()
    {
        var (ctx, meiko, pulses) = Fight(enemies: 5);
        Soothe(ctx, meiko, 10);
        var (more, other, falling) = Fight(enemies: 20);
        Soothe(more, other, 10);
        Assert.Equal(5, pulses.Count);
        Assert.Equal(20, falling.Count);
        Assert.All(falling, pulse => Assert.Equal(pulses[0].Amount * 0.5, pulse.Amount, 6));
    }

    [Fact]
    public void Each_Serenity_Stack_Takes_Half_A_Percent_Off_Each_Hit_For_9_Seconds()
    {
        var (ctx, meiko, _) = Fight();
        var full = Taken(ctx);
        Soothe(ctx, meiko, 50);
        Assert.Equal(full * 0.75, Taken(ctx), 6);
        ctx.RunUntil(SimTime.FromSeconds(8.9));
        Assert.Equal(full * 0.75, Taken(ctx), 6);
        ctx.RunUntil(SimTime.FromSeconds(9.1));
        Assert.Equal(full, Taken(ctx), 6);
    }

    [Fact]
    public void A_Serenity_With_Fewer_Stacks_Replaces_The_Reduction()
    {
        var (ctx, meiko, _) = Fight();
        var full = Taken(ctx);
        Soothe(ctx, meiko, 50);
        Soothe(ctx, meiko, 10);
        Assert.Equal(full * 0.95, Taken(ctx), 6);
        Soothe(ctx, meiko, 0);
        Assert.Equal(full, Taken(ctx), 6);
        Assert.True(meiko.Auras.HasAura(EverlastingSpirit.Buff, ctx.CurrentTime));
    }
}
