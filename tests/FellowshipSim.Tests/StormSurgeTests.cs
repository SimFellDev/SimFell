using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class StormSurgeTests
{
    private static CharacterBuild Build(string hero) => JsonSerializer.Deserialize<CharacterBuild>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{hero.ToLowerInvariant()}_character.json")))!;

    private const string Trash = "Trash Mob";

    private static DungeonProfile Dungeon(string affixes = "storm_surge", int count = 2) => DungeonProfile.Parse(
        $"dungeon=Test\ndifficulty=20\ntime_limit=600\naffixes={affixes}\n"
        + $"pull.1=/duration=200\npull.1+=/count={count},name={Trash},hit_points=100000000\n");

    private sealed class Rolls(IOutcomeSource inner, bool firstStrike, List<Discharge> discharges) : OutcomeSourceDecorator(inner)
    {
        public override bool RollProc(ProcKey procKey, double chance, SimulationContext ctx, EnemyTarget? target = null)
        {
            if (procKey == StormSurge.FirstSpawnStrikeKey) return firstStrike;
            if (procKey == StormSurge.LaterSpawnStrikeKey || procKey == StormSurge.RepeatStrikeKey) return false;
            return Inner.RollProc(procKey, chance, ctx, target);
        }

        public override double RollDelay(double maxSeconds, SimulationContext ctx) => 0;

        public override double RollIncomingSpread(double spread, SimulationContext ctx) => 1;

        public override HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx)
        {
            if (hit.AbilityId != StormSurge.StaticChargeAbilityId) return Inner.ResolveHit(hit, ctx);
            var hero = hit.Source;
            var time = hit.Time.TotalSeconds;
            var coefficient = hit.BaseDamage / (hero.PrimaryAttribute(hit.Time) * (1.0 + hero.Expertise(hit.Time)) * hero.DamageScale(hit.Time)
                * hero.DamageMultiplierAgainst(hit.Target, hit.Time));
            if (discharges.Count > 0 && Math.Abs(discharges[^1].Time - time) < 0.001)
            {
                discharges[^1] = discharges[^1] with { Targets = discharges[^1].Targets + 1 };
            }
            else discharges.Add(new Discharge(time, 1, coefficient));
            return new HitOutcome(IsCrit: false);
        }
    }

    private readonly record struct Sample(double Time, int Stacks);

    private readonly record struct Discharge(double Time, int Targets, double Coefficient);

    private readonly record struct Strike(double Time, double Unmitigated);

    private sealed record Run(List<Sample> Samples, List<Discharge> Discharges, List<Strike> Strikes, DifficultyLevel Level, double EnemyPrimaryStat);

    private static Run Fight(DungeonProfile dungeon, bool firstStrike = false, int iterations = 1)
    {
        var samples = new List<Sample>();
        var discharges = new List<Discharge>();
        var strikes = new List<Strike>();
        var primaryStat = 0.0;
        var simulator = new MonteCarloSimulator(() =>
        {
            var imported = HeroImporter.Import(Build("Helena"));
            imported.FightBegun += ctx =>
            {
                ctx.Outcomes = new Rolls(ctx.Outcomes, firstStrike, discharges);
                primaryStat = ctx.Composition.EnemyPrimaryStat;
                ctx.HeroMember.DamageTaken += (_, taken, hit, c) =>
                {
                    if (hit.AbilityId == StormSurge.AffixAbilityId) strikes.Add(new Strike(c.CurrentTime.TotalSeconds, taken.Unmitigated));
                };
                for (var i = 1; i < 400; i++)
                {
                    ctx.ScheduleAt(SimTime.FromSeconds(i * 0.25), c => samples.Add(new Sample(c.CurrentTime.TotalSeconds,
                        imported.Auras.GetStacks(StormSurge.StaticCharge, c.CurrentTime))));
                }
            };
            return imported;
        }, AplParser.ParseScript("actions=attack,if=time>9999"));
        simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations: iterations, seeds: FightSeeds.Of(1), degreeOfParallelism: 1,
            fight: new FightOptions(Dungeon: dungeon) { IncomingDamage = true, Pattern = DamagePattern.None, Deaths = false });
        return new Run(samples, discharges, strikes, dungeon.Level!, primaryStat);
    }

    [Fact]
    public void The_Affix_Values_Are_The_Game_Data()
    {
        Assert.Equal(34, StormSurge.AffixId);
        Assert.Equal("storm_surge", DungeonAffix.ById(34)!.Key);
        Assert.Equal(2389, StormSurge.AffixAbilityId);
        Assert.Equal(4, StormSurge.AffixAbilityDuration);
        Assert.Equal(50, StormSurge.Constants.ActivationMinTimer);
        Assert.Equal(70, StormSurge.Constants.ActivationMaxTimer);
        Assert.Equal(0.25, StormSurge.Constants.SpawnPeriod);
        Assert.Equal(2, StormSurge.Constants.LightningActivationDelay);
        Assert.Equal(5, StormSurge.Constants.BuffMaxStacks);
        Assert.Equal(2390, StormSurge.StaticChargeAbilityId);
        Assert.Equal(3374, StormSurge.StaticChargeEffectId);
        Assert.Equal(6, StormSurge.StaticChargeDuration);
        Assert.Equal(2, StormSurge.StaticChargePeriod);
        Assert.Equal(5, StormSurge.StaticChargeMaxStacks);
        Assert.Equal(1.5, StormSurge.Constants.StaticChargeDamageCoefficient);
        Assert.Equal(0.1, StormSurge.Constants.StaticChargeStackDamageBonusCoefficient);
        Assert.Equal(5, StormSurge.Constants.StaticChargeMaxTargetsPerTick);
        Assert.Equal(3, StormSurge.Constants.StaticChargeTargetScalingThreshold);
        Assert.Equal(17, StormSurge.LightningSpawns);
        Assert.Equal(0.8, StormSurge.StackSeconds, 9);
        Assert.Equal(756, StormSurge.LightningStrikeHit.EffectId);
        Assert.Equal(4.41, StormSurge.LightningStrikeHit.Coefficient);
        Assert.Equal(0.2, StormSurge.LightningStrikeHit.Spread);
        Assert.Equal("EnemyMagicalFiller", StormSurge.LightningStrikeHit.CalculationPreset);
        Assert.Equal(120, WarlordBroggGameCreature.INTELLECT);
    }

    [Fact]
    public void A_Storm_Gives_Five_Stacks_That_Discharge_Every_Two_Seconds_And_Drop_One_Every_Six()
    {
        var run = Fight(Dungeon());
        Assert.All(run.Samples.Where(s => s.Time < 50.75), s => Assert.Equal(0, s.Stacks));
        Assert.Equal(1, run.Samples.Single(s => s.Time == 51.0).Stacks);
        Assert.Equal(3, run.Samples.Single(s => s.Time == 52.5).Stacks);
        Assert.All(run.Samples.Where(s => s.Time is > 54.1 and < 60), s => Assert.Equal(5, s.Stacks));
        Assert.All(run.Samples.Where(s => s.Time is > 60.1 and < 66), s => Assert.Equal(4, s.Stacks));
        Assert.All(run.Samples.Where(s => s.Time is > 78.2 and < 84), s => Assert.Equal(1, s.Stacks));
        Assert.All(run.Samples.Where(s => s.Time is > 84.2 and < 100), s => Assert.Equal(0, s.Stacks));

        var storm = run.Discharges.Where(d => d.Time < 100).ToList();
        Assert.Equal(15, storm.Count);
        Assert.Equal(56.0, storm[0].Time, 6);
        Assert.All(storm.Zip(storm.Skip(1)), pair => Assert.Equal(2.0, pair.Second.Time - pair.First.Time, 6));
        Assert.All(storm, d => Assert.Equal(2, d.Targets));
    }

    [Fact]
    public void Each_Fight_Of_A_Run_Has_The_Same_Discharges()
    {
        var discharges = Fight(Dungeon(), iterations: 3).Discharges.Where(d => d.Time < 100).ToList();
        Assert.Equal(3 * 15, discharges.Count);
        Assert.All(discharges, d => Assert.Equal(2, d.Targets));
    }

    [Fact]
    public void A_Discharge_Hits_Five_Enemies_At_Most_With_Its_Damage_Falling_Off_Beyond_Three()
    {
        var two = Fight(Dungeon(count: 2)).Discharges.Where(d => d.Time < 100).ToList();
        var eight = Fight(Dungeon(count: 8)).Discharges.Where(d => d.Time < 100).ToList();
        Assert.All(eight, d => Assert.Equal(5, d.Targets));
        Assert.Equal(two.Count, eight.Count);
        Assert.All(two.Zip(eight), p => Assert.Equal(Math.Sqrt(3.0 / 8), p.Second.Coefficient / p.First.Coefficient, 9));
    }

    [Fact]
    public void Each_Stack_Adds_A_Tenth_Of_Primary_Stat_To_The_Coefficient()
    {
        var storm = Fight(Dungeon()).Discharges.Where(d => d.Time < 100).ToList();
        Assert.Equal([2.0, 2.0, 2.0, 1.9, 1.9, 1.9, 1.8, 1.8, 1.8, 1.7, 1.7, 1.7, 1.6, 1.6, 1.6], storm.Select(d => Math.Round(d.Coefficient, 9)));
    }

    [Fact]
    public void A_Struck_Member_Takes_Lightning_Strike_Damage_And_Loses_Its_Static_Charge()
    {
        var run = Fight(Dungeon(), firstStrike: true);
        var strike = run.Strikes.First();
        Assert.Equal(52.0, strike.Time, 6);
        Assert.Equal(4.41 * 120 * run.Level.Damage * run.EnemyPrimaryStat, strike.Unmitigated, 6);
        Assert.Equal(0, run.Samples.Single(s => s.Time == 52.25).Stacks);
        Assert.Equal(1, run.Samples.Single(s => s.Time == 52.5).Stacks);
        Assert.Equal(3, run.Samples.Single(s => s.Time == 54.25).Stacks);
        Assert.Equal(56.0, run.Discharges.First().Time, 6);
    }

    [Fact]
    public void The_Replay_Applies_The_Logged_Static_Charge()
    {
        var buff = PartyBuffs.Find(LogIds.Effect(StormSurge.StaticChargeEffectId));
        Assert.NotNull(buff);
        Assert.Same(StormSurge.StaticCharge, buff.Aura);
    }

    [Fact]
    public void Without_The_Affix_No_Storm_Comes()
    {
        var run = Fight(Dungeon("ultimatum"), firstStrike: true);
        Assert.Empty(run.Discharges);
        Assert.Empty(run.Strikes);
        Assert.All(run.Samples, s => Assert.Equal(0, s.Stacks));
    }
}
