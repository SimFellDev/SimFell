using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>The living member with the least health share (<see cref="PartyTargets.LeastHealth"/>).</summary>
public class PartyTargetsTests
{
    private static SimulationContext Fight()
    {
        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 })) { Deaths = true };
        ctx.MakeParty([
            new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700),
            new PartyMemberSpec("Leafy", Role.Dps, "Rime", 500, 300),
            new PartyMemberSpec("Sparky", Role.Dps, "Ardeos", 500, 300)]);
        return ctx;
    }

    private static double Pct(SimulationContext ctx) =>
        PropertyExpression.Named["party.health.pct.min"].Value(null!, ctx);

    [Fact]
    public void It_Is_The_Lowest_Health_Share_Not_The_Lowest_Health()
    {
        var ctx = Fight();
        var (tank, leafy) = (ctx.Party[1], ctx.Party[2]);
        tank.Health.Lose(tank.Health.Max * 0.4, ctx);
        leafy.Health.Lose(leafy.Health.Max * 0.5, ctx);
        Assert.Same(leafy, PartyTargets.LeastHealth(ctx));
        Assert.Equal(50.0, Pct(ctx), 9);
    }

    [Fact]
    public void Of_Equal_Shares_It_Is_The_First_In_Party_Order()
    {
        var ctx = Fight();
        Assert.Same(ctx.HeroMember, PartyTargets.LeastHealth(ctx));
        ctx.Party[3].Health.Lose(ctx.Party[3].Health.Max * 0.25, ctx);
        ctx.Party[2].Health.Lose(ctx.Party[2].Health.Max * 0.25, ctx);
        Assert.Same(ctx.Party[2], PartyTargets.LeastHealth(ctx));
    }

    [Fact]
    public void A_Dead_Member_Is_Skipped_And_None_Alive_Is_Null()
    {
        var ctx = Fight();
        ctx.Party[2].Health.Lose(ctx.Party[2].Health.Max, ctx);
        ctx.Party[1].Health.Lose(ctx.Party[1].Health.Max * 0.1, ctx);
        Assert.True(ctx.Party[2].Health.IsDead);
        Assert.Same(ctx.Party[1], PartyTargets.LeastHealth(ctx));
        foreach (var member in ctx.Party) member.Health.Lose(member.Health.Max, ctx);
        Assert.Null(PartyTargets.LeastHealth(ctx));
        Assert.Equal(0.0, Pct(ctx));
    }
}
