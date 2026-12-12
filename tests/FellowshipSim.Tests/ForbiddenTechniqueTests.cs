using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Meiko;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class ForbiddenTechniqueTests
{
    private readonly record struct MeikoFight(SimulationContext Ctx, Meiko Meiko, EnemyTarget Enemy);

    private static MeikoFight Fight(params int[] legendaries)
    {
        var hero = (Meiko)HeroImporter.Import(new CharacterBuild { Hero = "Meiko", PrimaryStat = 200, Stamina = 500, Talents = [104], LegendaryItemIds = [.. legendaries] });
        var ctx = new SimulationContext(hero) { Deaths = false };
        ctx.MakeParty([]);
        ctx.Outcomes = new ScriptedIncomingHits(new NoDamageSpread(ctx.Outcomes));
        var enemy = ctx.AddEnemy(1_000_000_000, 1, "Enemy");
        hero.BeginFight(ctx);
        return new MeikoFight(ctx, hero, enemy);
    }

    private static void Mark(SimulationContext ctx, Meiko meiko, EnemyTarget enemy) => meiko.GetAbility<DoublePalmStrike>()!.Execute(ctx, enemy);

    private static void Strike(SimulationContext ctx, Meiko meiko, EnemyTarget enemy, int times)
    {
        for (var i = 0; i < times; i++) ctx.ApplyDamage(meiko, enemy, 10, 1112, TallyName.Of("Earthfist Barrage"), canCrit: false, 0.0, 1.0);
    }

    private static void AssertReduction(double expected, SimulationContext ctx)
    {
        Assert.Equal(expected, ctx.MemberStat(ctx.HeroMember, StatType.PhysicalDamageReduction), 9);
        Assert.Equal(expected, ctx.MemberStat(ctx.HeroMember, StatType.MagicDamageReduction), 9);
    }

    [Fact]
    public void Each_Barrage_Hit_On_The_Marked_Enemy_Adds_A_Stack_And_An_Eruption_Leaves_1()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        Assert.Equal(1, enemy.Auras.GetStacks(ForbiddenTechnique.Debuff, ctx.CurrentTime));
        Strike(ctx, meiko, enemy, 10);
        Assert.Equal(11, enemy.Auras.GetStacks(ForbiddenTechnique.Debuff, ctx.CurrentTime));
        AssertReduction(0, ctx);
        ctx.RunUntil(SimTime.FromSeconds(6.1));
        Assert.Equal(1, enemy.Auras.GetStacks(ForbiddenTechnique.Debuff, ctx.CurrentTime));
        AssertReduction(0.132, ctx);
    }

    [Fact]
    public void The_Mark_Has_50_Stacks_At_Most()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        Strike(ctx, meiko, enemy, 80);
        ctx.RunUntil(SimTime.FromSeconds(6.1));
        AssertReduction(0.6, ctx);
    }

    [Fact]
    public void A_Later_Eruption_Restarts_The_Reduction_And_Keeps_Its_First_Value()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        Strike(ctx, meiko, enemy, 10);
        ctx.RunUntil(SimTime.FromSeconds(12.1));
        AssertReduction(0.132, ctx);
        Strike(ctx, meiko, enemy, 20);
        ctx.RunUntil(SimTime.FromSeconds(18.1));
        AssertReduction(0.132, ctx);
        ctx.RunUntil(SimTime.FromSeconds(47.9));
        AssertReduction(0.132, ctx);
        ctx.RunUntil(SimTime.FromSeconds(48.1));
        AssertReduction(0, ctx);
    }

    [Fact]
    public void A_Reduction_After_The_Last_One_Ended_Has_The_New_Marks_Value()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        Strike(ctx, meiko, enemy, 10);
        ctx.RunUntil(SimTime.FromSeconds(60));
        AssertReduction(0, ctx);
        Mark(ctx, meiko, enemy);
        Strike(ctx, meiko, enemy, 4);
        ctx.RunUntil(SimTime.FromSeconds(66.1));
        AssertReduction(0.06, ctx);
    }

    [Fact]
    public void The_Reduction_Covers_Every_Enemys_Hits_And_Sums_With_Another_Of_Its_Attribute()
    {
        var (ctx, meiko, enemy) = Fight();
        var other = ctx.AddEnemy(1_000_000_000, 2, "Other");
        Mark(ctx, meiko, enemy);
        Strike(ctx, meiko, enemy, 24);
        var full = Taken(ctx, other);
        ctx.RunUntil(SimTime.FromSeconds(6.1));
        Assert.Equal(full * 0.7, Taken(ctx, other), 6);
        Assert.Equal(full * 0.7, Taken(ctx, enemy), 6);
        meiko.Auras.Apply(AuraDef.Internal("Other Reduction", 10, 1, StatModifier.Add(StatType.MagicDamageReduction, 0.15)), ctx.CurrentTime);
        Assert.Equal(full * 0.55, Taken(ctx, other), 6);
    }

    [Fact]
    public void Everlasting_Spirit_Multiplies_With_The_Reduction()
    {
        var (ctx, meiko, enemy) = Fight(5900);
        Mark(ctx, meiko, enemy);
        Strike(ctx, meiko, enemy, 24);
        var full = Taken(ctx, enemy);
        ctx.RunUntil(SimTime.FromSeconds(6.1));
        meiko.Auras.Remove(Serenity.Stacks, ctx.CurrentTime);
        meiko.Auras.Apply(Serenity.Stacks, ctx.CurrentTime, 50);
        meiko.GetAbility<Serenity>()!.Execute(ctx, enemy);
        Assert.Equal(full * 0.7 * 0.75, Taken(ctx, enemy), 6);
    }

    [Theory]
    [InlineData(152)]
    [InlineData(1000063)]
    [InlineData(1000065)]
    public void The_Mark_Leaves_Out_Every_Hit_Of_Alzeracs_Shackle(int damageId)
    {
        var (ctx, meiko, enemy) = Fight();
        meiko.WeaponAbility = new FellowshipSim.Core.Customization.WeaponAbilities.AlzeracsShackle(meiko);
        Mark(ctx, meiko, enemy);
        ctx.RunUntil(SimTime.FromSeconds(6.5));
        var eruptions = Eruptions(meiko);
        ctx.ApplyDamage(meiko, enemy, 1000, damageId, TallyName.Of("Al'zerac's Shackle"), canCrit: false, 0.0, 1.0);
        ctx.RunUntil(SimTime.FromSeconds(12.1));
        Assert.Empty(eruptions);
    }

    [Fact]
    public void The_Mark_Ends_After_30_Seconds_And_The_Reduction_18_Seconds_Later()
    {
        Assert.Equal(1508, ForbiddenTechnique.DebuffEffectId);
        Assert.Equal(3140, ForbiddenTechnique.ReductionEffectId);
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        ctx.RunUntil(SimTime.FromSeconds(25));
        Strike(ctx, meiko, enemy, 10);
        ctx.RunUntil(SimTime.FromSeconds(30.1));
        Assert.False(enemy.Auras.HasAura(ForbiddenTechnique.Debuff, ctx.CurrentTime));
        AssertReduction(0.012, ctx);
        ctx.RunUntil(SimTime.FromSeconds(47.9));
        AssertReduction(0.012, ctx);
        ctx.RunUntil(SimTime.FromSeconds(48.1));
        AssertReduction(0, ctx);
    }

    [Fact]
    public void A_New_Mark_Erupts_The_Old_One_And_Keeps_The_Reduction_That_Is_Up()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        Strike(ctx, meiko, enemy, 10);
        ctx.RunUntil(SimTime.FromSeconds(6.1));
        ctx.RunUntil(SimTime.FromSeconds(8));
        var eruptions = 0;
        meiko.OnDamageDealtBy(1001509, (in DamageContext _) => eruptions++);
        Strike(ctx, meiko, enemy, 1);
        Mark(ctx, meiko, enemy);
        Assert.Equal(1, eruptions);
        AssertReduction(0.132, ctx);
        ctx.RunUntil(SimTime.FromSeconds(14.1));
        AssertReduction(0.132, ctx);
    }

    [Fact]
    public void The_Reduction_Takes_Its_Share_Off_A_Hit()
    {
        var (ctx, meiko, enemy) = Fight();
        var full = Taken(ctx, enemy);
        Mark(ctx, meiko, enemy);
        Strike(ctx, meiko, enemy, 24);
        ctx.RunUntil(SimTime.FromSeconds(6.1));
        Assert.Equal(full * 0.75 * 0.7, Taken(ctx, enemy), 6);
    }

    private static List<double> Eruptions(Meiko meiko)
    {
        var amounts = new List<double>();
        meiko.OnDamageDealtBy(1001509, (in DamageContext hit) => amounts.Add(hit.Amount));
        return amounts;
    }

    [Fact]
    public void The_Mark_Accumulates_18_Percent_Of_The_Double_Palm_Strike_That_Puts_It_On()
    {
        var (ctx, meiko, enemy) = Fight();
        var eruptions = Eruptions(meiko);
        var strike = 0.0;
        meiko.OnDamageDealtBy(1105, (in DamageContext hit) => strike += hit.Amount);
        Mark(ctx, meiko, enemy);
        ctx.RunUntil(SimTime.FromSeconds(6.1));
        Assert.True(strike > 0);
        Assert.Equal(0.18 * strike, Assert.Single(eruptions), 6);
    }

    [Fact]
    public void The_Mark_Accumulates_The_First_Hit_Of_A_Spirited_Vortex_Alone()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        ctx.RunUntil(SimTime.FromSeconds(6.5));
        var eruptions = Eruptions(meiko);
        var hits = new List<double>();
        meiko.OnDamageDealtBy(1120, (in DamageContext hit) => hits.Add(hit.Amount));
        meiko.GetAbility<SpiritedVortex>()!.Execute(ctx, enemy);
        ctx.RunUntil(SimTime.FromSeconds(12.1));
        Assert.True(hits.Count > 1);
        Assert.Equal(0.18 * hits[0], Assert.Single(eruptions), 6);
    }

    [Theory]
    [InlineData(6, 1.0)]
    [InlineData(21, 0.5)]
    public void An_Eruption_Falls_Off_Beyond_5_Enemies_Beside_The_Marked_One(int enemies, double falloff)
    {
        var (ctx, meiko, enemy) = Fight();
        for (var i = 1; i < enemies; i++) ctx.AddEnemy(1_000_000_000, i + 1, $"Enemy {i + 1}");
        var eruptions = Eruptions(meiko);
        var strike = 0.0;
        meiko.OnDamageDealtBy(1105, (in DamageContext hit) => strike += hit.Amount);
        Mark(ctx, meiko, enemy);
        ctx.RunUntil(SimTime.FromSeconds(6.1));
        Assert.Equal(enemies, eruptions.Count);
        Assert.All(eruptions, amount => Assert.Equal(0.18 * strike * falloff, amount, 6));
    }

    [Fact]
    public void The_Mark_Accumulates_Each_Vortex_Hit_While_The_Vortex_Is_The_Primed_Finisher()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        ctx.RunUntil(SimTime.FromSeconds(6.5));
        var eruptions = Eruptions(meiko);
        var dealt = 0.0;
        meiko.OnDamageDealtBy(1120, (in DamageContext hit) => dealt += hit.Amount);
        meiko.GetAbility<SpiritedVortex>()!.Execute(ctx, enemy);
        meiko.AddBuilder(Technique.Palm, ctx);
        meiko.AddBuilder(Technique.Fist, ctx);
        ctx.RunUntil(SimTime.FromSeconds(12.1));
        Assert.Equal(0.18 * dealt, Assert.Single(eruptions), 6);
    }

    [Fact]
    public void The_Mark_Leaves_Out_A_Vortex_Of_Will_Of_Stone()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        ctx.RunUntil(SimTime.FromSeconds(6.5));
        var eruptions = Eruptions(meiko);
        meiko.GetAbility<SpiritedVortex>()!.Activate(ctx, enemy);
        ctx.RunUntil(SimTime.FromSeconds(12.1));
        Assert.Empty(eruptions);
    }

    [Fact]
    public void The_Mark_Leaves_Out_A_Hit_Its_Eruption_Sets_Off()
    {
        var (ctx, meiko, enemy) = Fight();
        Mark(ctx, meiko, enemy);
        var eruptions = Eruptions(meiko);
        meiko.OnDamageDealtBy(1001509, (in DamageContext _) => ctx.ApplyDamage(meiko, enemy, 500, 1000093, TallyName.Of("Emerald Judgement"), canCrit: false, 0.0, 1.0));
        ctx.RunUntil(SimTime.FromSeconds(12.1));
        Assert.Single(eruptions);
    }

    private static double Taken(SimulationContext ctx, EnemyTarget enemy) =>
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 11, "Strike", 1000, DamageSchool.Magic, TestFlags.NoRoll)).Amount;
}
