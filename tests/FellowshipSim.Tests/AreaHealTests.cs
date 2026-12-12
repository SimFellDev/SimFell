using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class AreaHealTests
{
    private sealed class TestHeal(Hero owner) : Ability(owner, 7, "Test Area Heal")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    private static SimulationContext Fight()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 })) { Deaths = true };
        ctx.MakeParty([
            new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700),
            new PartyMemberSpec("Leafy", Role.Healer, "Vigour", 500, 300),
            new PartyMemberSpec("Pointy", Role.Dps, "Rime", 500, 300)]);
        ctx.AddEnemy(1, 1, "Enemy");
        return ctx;
    }

    [Fact]
    public void A_Whole_Count_Draws_That_Many_Living_Members_Without_Repeats()
    {
        var ctx = Fight();
        var counts = ctx.Party.ToDictionary(m => m, _ => 0);
        for (var i = 0; i < 4000; i++)
        {
            var drawn = MemberRolls.Select(ctx.PartyRng, ctx.Party, 2.0);
            Assert.Equal(2, drawn.Count);
            Assert.Equal(2, drawn.Distinct().Count());
            foreach (var member in drawn) counts[member]++;
        }
        Assert.All(counts.Values, c => Assert.InRange(c, 1900, 2100));
    }

    [Fact]
    public void A_Fraction_Adds_One_Member_At_A_Roll_Under_It()
    {
        var ctx = Fight();
        var total = 0;
        for (var i = 0; i < 4000; i++) total += MemberRolls.Select(ctx.PartyRng, ctx.Party, 2.25).Count;
        Assert.InRange(total / 4000.0, 2.205, 2.295);
    }

    [Fact]
    public void A_Count_Of_The_Living_Members_Or_More_Is_Every_Living_Member_With_No_Roll()
    {
        var ctx = Fight();
        ctx.Party[3].Health.Lose(ctx.Party[3].Health.Max, ctx);
        Assert.True(ctx.Party[3].Health.IsDead);
        var copy = Fight().PartyRng;

        var drawn = MemberRolls.Select(ctx.PartyRng, ctx.Party, 3.5);
        Assert.Equal([ctx.Party[0], ctx.Party[1], ctx.Party[2]], drawn);
        Assert.Empty(MemberRolls.Select(ctx.PartyRng, ctx.Party, 0.0));
        Assert.Equal(copy.NextDouble(), ctx.PartyRng.NextDouble());
    }

    [Fact]
    public void An_Area_Heal_Heals_Each_Drawn_Member_And_Leaves_The_Hero_Dice_Alone()
    {
        var ctx = Fight();
        var script = new ScriptedHeals(ctx.Outcomes) { Outcome = new HealOutcome(false, 1.0) };
        ctx.Outcomes = script;
        foreach (var member in ctx.Party) member.Health.Lose(10000, ctx);
        var rngCopy = Fight().Rng;
        var heal = new TestHeal(ctx.Player);

        var healed = heal.HealArea(ctx, 1.0, 3.0);

        Assert.Equal(3, healed.Count);
        Assert.All(healed, m => Assert.Equal(m.Health.Max - 10000 + 300, m.Health.Current, 6));
        Assert.Single(ctx.Party, m => !healed.Contains(m) && m.Health.Current == m.Health.Max - 10000);
        Assert.Equal(3, script.Requests.Count);
        Assert.All(script.Requests, r => Assert.Equal(7, r.AbilityId));
        Assert.Equal(rngCopy.NextDouble(), ctx.Rng.NextDouble());
    }
}
