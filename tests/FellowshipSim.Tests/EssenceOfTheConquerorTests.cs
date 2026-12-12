using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class EssenceOfTheConquerorTests
{
    private readonly record struct HealAndAbsorbTotals(double Heal, double Absorb);

    [Theory]
    [InlineData(4, 1.05)]
    [InlineData(9, 1.15)]
    public void The_Essence_Multiplies_Heals_And_Absorbs(int node, double multiplier)
    {
        var essence = Ruby.AllNodes[node].Grants!;
        var (plainHeal, plainAbsorb) = HealAndAbsorb(null);
        var (heal, absorb) = HealAndAbsorb(essence);
        Assert.Equal(multiplier, heal / plainHeal, 9);
        Assert.Equal(multiplier, absorb / plainAbsorb, 9);
    }

    private static HealAndAbsorbTotals HealAndAbsorb(AuraDef? essence)
    {
        var hero = (Vigour)HeroImporter.Import(new CharacterBuild { Hero = "Vigour", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(hero);
        ctx.Outcomes = new ScriptedHeals(ctx.Outcomes) { Outcome = new HealOutcome(false, 1.0) };
        ctx.AddEnemy(1, 1, "Enemy");
        hero.CurrentTarget = ctx.ActiveEnemies[0];
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        if (essence != null) hero.Auras.Apply(essence with { Duration = SimTime.Infinite }, ctx.CurrentTime);
        ctx.HeroMember.Health.Lose(ctx.HeroMember.Health.Max * 0.9, ctx);
        var heal = 0.0;
        hero.OnHealingDone += (done, _, _, _) => heal += done.Raw;
        hero.GreaterHeal.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.LuminousBarrier.Execute(ctx, ctx.ActiveEnemies[0]);
        return new HealAndAbsorbTotals(heal, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime));
    }
}
