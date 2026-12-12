using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using FellowshipSim.Core.Customization.CommonAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class EngineGrowthTests
{
    private readonly record struct HeroFight(Hero Hero, SimulationContext Ctx);

    private readonly record struct TimedEvent(int Index, int At, ScheduledEvent Event);

    private static HeroFight Fight(string heroName, params int[] talents)
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = heroName, PrimaryStat = 200, Stamina = 500, Talents = [.. talents] });
        return new HeroFight(hero, Begin(hero));
    }

    private static SimulationContext Begin(Hero hero)
    {
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        hero.CurrentTarget = ctx.AddEnemy(100, 1, "Dummy", 1e9);
        return ctx;
    }

    private static int CountOf(object owner, string field) =>
        ((ICollection)owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!).Count;

    [Fact]
    public void A_Cancelled_Event_Leaves_The_Queue()
    {
        var (_, ctx) = Fight("Rime");
        var before = ctx.Kernel.Count;
        for (var i = 0; i < 1000; i++) ctx.Schedule(SimTime.FromSeconds(3600), _ => { }).Cancel();
        Assert.Equal(before, ctx.Kernel.Count);
    }

    [Fact]
    public void The_Queue_Runs_The_Events_Left_After_Cancels_In_Order_Of_Time_And_Schedule()
    {
        var kernel = new SimulationKernel();
        var random = new Random(7);
        var events = Enumerable.Range(0, 2000).Select(_ => random.Next(300)).Select((at, index) =>
            new TimedEvent(index, at, kernel.ScheduleAt(SimTime.FromMilliseconds(at), _ => { }))).ToList();
        var left = new List<TimedEvent>();
        foreach (var timed in events)
        {
            if (random.Next(3) == 0) left.Add(timed);
            else timed.Event.Cancel();
        }
        foreach (var timed in events) Assert.Equal(left.Contains(timed), timed.Event.IsPending);
        Assert.Equal(left.Count, kernel.Count);

        foreach (var timed in left.OrderBy(e => e.At).ThenBy(e => e.Index))
        {
            Assert.Equal(SimTime.FromMilliseconds(timed.At), kernel.PeekNextTime());
            Assert.True(timed.Event.IsPending);
            Assert.True(kernel.TryDequeueDue(SimTime.Infinite, out _));
            Assert.False(timed.Event.IsPending);
        }
        Assert.Equal(0, kernel.Count);
    }

    [Fact]
    public void Cancelling_An_Event_Twice_Leaves_The_Event_After_It()
    {
        var kernel = new SimulationKernel();
        var first = kernel.ScheduleAt(SimTime.FromSeconds(1), _ => { });
        first.Cancel();
        var second = kernel.ScheduleAt(SimTime.FromSeconds(2), _ => { });
        first.Cancel();
        Assert.True(second.IsPending);
        Assert.Equal(1, kernel.Count);
    }

    [Fact]
    public void A_Refreshed_Periodic_Effect_Keeps_Its_Pending_Events_Alone()
    {
        var (hero, ctx) = Fight("Rime");
        var effect = PeriodicEffect.BeginHasted(ctx, hero, "Test Dot", 8, 2, tickOnStart: false, partialFinalTick: true, onTick: (_, _) => { },
            damageLogId: 1_999_003, target: ctx.AllEnemies[0], damageOverTime: true);
        for (var i = 1; i <= 1000; i++)
        {
            ctx.RunUntil(SimTime.FromSeconds(i * 0.1));
            Assert.True(effect.Refresh(ctx, 8));
        }
        Assert.InRange(CountOf(effect, "_events"), 1, 8);
    }

    [Fact]
    public void Hits_With_A_New_String_Of_One_Name_Have_One_Damage_Entry()
    {
        var (hero, ctx) = Fight("Rime");
        for (var i = 0; i < 500; i++) ctx.ApplyDamage(hero, ctx.AllEnemies[0], 10, canCrit: false, abilityName: TallyName.Of(new string("Test Hit")));
        Assert.Equal(ctx.TotalDamage, Assert.Single(ctx.AbilityDamage, d => d.Source.Name == "Test Hit").Damage, 6);
        Assert.Equal(1, CountOf(ctx, "_damageBySource"));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference FightOf(Aeona hero)
    {
        var ctx = Begin(hero);
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(ctx.AllEnemies[0], 1, "Hit", 500, DamageSchool.Physical, EffectCalculationFlags.None));
        hero.AmendFate.Execute(ctx, ctx.AllEnemies[0]);
        Assert.True(ctx.HeroMember.Actor.Auras.HasAura(EchoesOfDivinity.Buff, ctx.CurrentTime));
        return new WeakReference(ctx.HeroMember);
    }

    [Fact]
    public void Aeona_Keeps_No_Party_Member_Of_An_Earlier_Fight()
    {
        var hero = (Aeona)HeroImporter.Import(new CharacterBuild { Hero = "Aeona", PrimaryStat = 200, Stamina = 500, Talents = { EchoesOfDivinity.TalentId } });
        var members = Enumerable.Range(0, 4).Select(_ => FightOf(hero)).ToList();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.All(members.Take(2), m => Assert.False(m.IsAlive));
        GC.KeepAlive(hero);
    }

    [Fact]
    public void Portal_Sickness_Blocks_Relic_Teleport_For_20_Seconds()
    {
        var (hero, ctx) = Fight("Rime");
        var teleport = hero.GetAbility<RelicTeleport>()!;
        Assert.True(ctx.BeginCast(hero, teleport, ctx.AllEnemies[0]).Succeeded);
        Assert.Equal(1002176, RelicTeleport.PortalSickness.LogId);
        Assert.False(ctx.BeginCast(hero, teleport, ctx.AllEnemies[0]).Succeeded);
        ctx.RunUntil(SimTime.FromSeconds(19.9));
        Assert.False(ctx.BeginCast(hero, teleport, ctx.AllEnemies[0]).Succeeded);
        ctx.RunUntil(SimTime.FromSeconds(20.1));
        Assert.True(ctx.BeginCast(hero, teleport, ctx.AllEnemies[0]).Succeeded);
    }

    [Fact]
    public void Meiko_Casts_No_Perfect_Storm()
    {
        var (hero, ctx) = Fight("Meiko");
        var kick = hero.GetAbility<PerfectStormStrike>()!;
        Assert.False(ctx.BeginCast(hero, kick, ctx.AllEnemies[0]).Succeeded);
        Assert.True(ctx.BeginCast(hero, kick, ctx.AllEnemies[0], force: true).Succeeded);
    }

    [Theory]
    [InlineData("interval=0.0004")]
    [InlineData("interval=5,period=0.0004,duration=10")]
    public void An_Incoming_Hit_Line_Has_No_Time_Under_A_Millisecond(string times) =>
        Assert.Throws<FormatException>(() => IncomingHitLine.Parse($"Hit,target=all,school=physical,preset={IncomingHitLine.PresetNames[0]},amount=1,{times}"));

    [Fact]
    public void An_Enemy_Cast_Has_No_Cooldown_Under_A_Millisecond()
    {
        Assert.NotNull(new EnemyCast("Cast", 0.0004, 0.0004).Problem());
        Assert.Null(new EnemyCast("Cast", 0.001, 0.001).Problem());
    }
}
