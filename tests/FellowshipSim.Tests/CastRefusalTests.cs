using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class CastRefusalTests
{
    private readonly record struct Fight(Hero Hero, SimulationContext Context, EnemyTarget Enemy);

    private static Fight Rime()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Rime", PrimaryStat = 1000 });
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        var enemy = ctx.AddEnemy(100, 1, "Mob", maxHealth: 1e9);
        hero.CurrentTarget = enemy;
        hero.GainResource(Hero.SpiritPoints, 100, ctx);
        return new Fight(hero, ctx, enemy);
    }

    [Fact]
    public void A_Cast_On_The_Global_Cooldown_Is_Refused_For_The_Global_Cooldown()
    {
        var fight = Rime();

        Assert.True(fight.Context.BeginCast(fight.Hero, fight.Hero.GetAbility<ColdSnap>()!, fight.Enemy).Succeeded);
        var attempt = fight.Context.BeginCast(fight.Hero, fight.Hero.GetAbility<FrostBolt>()!, fight.Enemy);

        Assert.Equal(CastRefusalKind.GlobalCooldown, attempt.Refusal.Kind);
        Assert.StartsWith("on global cooldown (", attempt.Reason);
    }

    [Fact]
    public void A_Cast_Of_An_Ability_On_Its_Cooldown_Is_Refused_For_The_Cooldown()
    {
        var fight = Rime();

        Assert.True(fight.Context.BeginCast(fight.Hero, fight.Hero.GetAbility<IceBlitz>()!, fight.Enemy).Succeeded);
        var attempt = fight.Context.BeginCast(fight.Hero, fight.Hero.GetAbility<IceBlitz>()!, fight.Enemy);

        Assert.Equal(CastRefusalKind.Cooldown, attempt.Refusal.Kind);
        Assert.StartsWith($"{IceBlitz.AbilityName} on cooldown (", attempt.Reason);
    }

    [Fact]
    public void A_Cast_During_Another_Cast_Is_Refused_As_Already_Casting()
    {
        var fight = Rime();

        Assert.True(fight.Context.BeginCast(fight.Hero, fight.Hero.GetAbility<FrostBolt>()!, fight.Enemy).Succeeded);
        var attempt = fight.Context.BeginCast(fight.Hero, fight.Hero.GetAbility<WrathOfWinter>()!, fight.Enemy);

        Assert.Equal(CastRefusalKind.AlreadyCasting, attempt.Refusal.Kind);
        Assert.Equal($"already casting {FrostBolt.AbilityName}", attempt.Reason);
    }

    [Fact]
    public void A_Cast_Short_Of_Its_Resource_Is_Refused_For_A_Requirement()
    {
        var fight = Rime();

        var attempt = fight.Context.BeginCast(fight.Hero, fight.Hero.GetAbility<GlacialBlast>()!, fight.Enemy);

        Assert.Equal(CastRefusalKind.Requirement, attempt.Refusal.Kind);
        Assert.False(attempt.Succeeded);
    }
}
