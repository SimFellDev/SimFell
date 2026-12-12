using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public class GlyphMysticHealing
{
    private const double Raised = 1 + 0.012 * 30 / 3;

    private readonly record struct HealingFight(SimulationContext Context, Hero Hero, List<double> Heals);

    private static HealingFight Fight(string heroName, int rank)
    {
        var build = new CharacterBuild { Hero = heroName, PrimaryStat = 200, Stamina = 500, Glyphs = [.. StepFights.Ranked(TheMystic.GlyphId, rank)] };
        var hero = StatPins.Import(build, spirit: 0.3);
        var ctx = new SimulationContext(hero);
        ctx.Outcomes = new ScriptedHeals(new NoDamageSpread(ctx.Outcomes));
        hero.CurrentTarget = ctx.AddEnemy(1, 1, "Enemy", maxHealth: 100_000_000);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        var heals = new List<double>();
        hero.OnHealingDone += (done, _, _, _) => heals.Add(done.Raw);
        return new HealingFight(ctx, hero, heals);
    }

    private static double Ratio(string hero, Func<SimulationContext, Hero, List<double>, double> value)
    {
        var (plainCtx, plainHero, plainHeals) = Fight(hero, rank: 0);
        var (ctx, wearer, heals) = Fight(hero, rank: 4);
        return value(ctx, wearer, heals) / value(plainCtx, plainHero, plainHeals);
    }

    [Theory]
    [InlineData("Meiko", "Lashing Stormkick", Raised)]
    [InlineData("Meiko", "Earthfist Barrage", Raised)]
    [InlineData("Meiko", "Serenity", 1.0)]
    [InlineData("Sylvie", "Life Petal", Raised)]
    [InlineData("Sylvie", "Heart Bloom", Raised)]
    [InlineData("Vigour", "Dawnbreaker Orb", Raised)]
    [InlineData("Vigour", "Rune of Renewal", Raised)]
    [InlineData("Vigour", "Greater Heal", 1.0)]
    [InlineData("Aeona", "Oblivion", Raised)]
    [InlineData("Xavian", "Brilliant Flash", Raised)]
    public void The_Mystic_Raises_The_Heals_Of_Power_Abilities_Alone(string hero, string ability, double ratio)
    {
        Ability Of(Hero candidate) => candidate.Abilities.Single(a => a.Name == ability);
        AssertRatio(ratio, Ratio(hero, (ctx, h, _) => Of(h).Heal(ctx, ctx.HeroMember, 1.0).Raw));
        AssertRatio(ratio, Ratio(hero, (ctx, h, _) => Of(h).HealAmount(ctx, ctx.HeroMember, 100).Raw));
        AssertRatio(ratio, Ratio(hero, (ctx, h, _) => Of(h).HealHealthShare(ctx, ctx.HeroMember, 0.05).Raw));
    }

    [Fact]
    public void The_Mystic_Raises_The_Blood_Rally_Of_Sweeping_Strike()
    {
        AssertRatio(Raised, Ratio("Helena", (ctx, hero, heals) =>
        {
            hero.GetAbility<SweepingStrike>()!.Execute(ctx, hero.CurrentTarget!);
            ctx.RunUntil(SimTime.FromSeconds(3));
            return heals[0];
        }));
    }

    [Theory]
    [InlineData("Greater Heal", 1.0)]
    [InlineData("Dawnbreaker Orb", Raised)]
    public void Rune_Of_Renewals_Echo_Has_The_Raise_Of_The_Heal_It_Echoes_Alone(string echoed, double ratio)
    {
        AssertRatio(ratio, Ratio("Vigour", (ctx, hero, heals) =>
        {
            hero.GetAbility<RuneOfRenewal>()!.Execute(ctx, hero.CurrentTarget!);
            hero.Abilities.Single(a => a.Name == echoed).Heal(ctx, ctx.HeroMember, 1.0);
            ctx.RunUntil(SimTime.FromSeconds(0.1));
            return heals[^1];
        }));
    }

    [Fact]
    public void The_Mystic_Raises_Luminous_Barriers_Shield()
    {
        AssertRatio(Raised, Ratio("Vigour", (ctx, hero, _) =>
        {
            hero.GetAbility<LuminousBarrier>()!.Execute(ctx, hero.CurrentTarget!);
            return ctx.HeroMember.AbsorbAmount(ctx.CurrentTime);
        }));
    }

    [Fact]
    public void The_Mystic_Raises_Amend_Fates_Heal()
    {
        AssertRatio(Raised, Ratio("Aeona", (ctx, hero, heals) =>
        {
            var aeona = (Aeona)hero;
            ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(hero.CurrentTarget!, 1, "Hit", 1000, DamageSchool.Magic, TestFlags.NoRoll, false));
            aeona.GainChrona(ctx, 30);
            aeona.AmendFate.Execute(ctx, hero.CurrentTarget!);
            return heals[^1];
        }));
    }
}
