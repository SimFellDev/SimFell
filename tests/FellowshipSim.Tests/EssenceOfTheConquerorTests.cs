using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// Ruby's Essence of the Conqueror (effects 1951 and 1952) raises the hero's damage, healing and absorbs: a Xavian's heal of
/// coefficient 1 and an absorb of 1000 he casts, under each rank. Combat logs: Luminous Barrier's log amount over the engine's
/// is 1.003 under 1951 and 0.998 without it in VTghN4MvYn73PW9k fight 1, 1.011 under 1952 and 1.008 without it in
/// 7Zmfx9gq6HjvThzc fight 2.
/// </summary>
public class EssenceOfTheConquerorTests
{
    [Theory]
    [InlineData(4, 1.05)]
    [InlineData(9, 1.15)]
    public void The_Essence_Multiplies_Heals_And_Absorbs(int node, double multiplier)
    {
        var essence = Ruby.AllNodes[node].Grants!;
        var (plainHeal, plainAbsorb) = HealAndAbsorb(null);
        var (heal, absorb) = HealAndAbsorb(essence);
        Assert.Equal(1000, plainAbsorb, 9);
        Assert.Equal(multiplier, heal / plainHeal, 9);
        Assert.Equal(multiplier, absorb / plainAbsorb, 9);
    }

    private static (double Heal, double Absorb) HealAndAbsorb(AuraDef? essence)
    {
        var hero = (Xavian)HeroImporter.Import(new CharacterBuild { Hero = "Xavian", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(hero);
        ctx.Outcomes = new ScriptedHeals(ctx.Outcomes) { Outcome = new HealOutcome(false, 1.0) };
        ctx.AddEnemy(1, 1, "Enemy");
        hero.CurrentTarget = ctx.ActiveEnemies[0];
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        if (essence != null) hero.Auras.Apply(essence with { Duration = SimTime.Infinite }, ctx.CurrentTime);
        ctx.HeroMember.Health.Lose(ctx.HeroMember.Health.Max * 0.9, ctx);
        double heal = hero.SolarShield.Heal(ctx, ctx.HeroMember, 1.0).Raw;
        var absorb = ctx.ApplyAbsorb(ctx.HeroMember, hero, 1, 1000, 10, 1.0);
        return (heal, absorb!.Amount);
    }
}
