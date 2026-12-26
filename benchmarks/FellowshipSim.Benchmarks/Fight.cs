using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Benchmarks;

public static class Fight
{
    public const string SingleTargetWorkload = "mc";
    public const string MultiTargetWorkload = "mc8";
    public const string SingleTargetIdleWorkload = "mc-idle";
    public const string MultiTargetIdleWorkload = "mc8-idle";
    public const string FreeDiceWorkload = "freedice";
    public const int MultiTargetCount = 8;
    private const string FrostBoltActionName = "frost_bolt";
    private const int EnemyIdOffset = 100;
    private const int TrainingDummyMaxHealth = 100_000_000;
    private const string FixturesFolder = "Fixtures";
    internal const string SolutionFile = "FellowshipSim.slnx";
    private const string BenchmarksFolder = "benchmarks";
    private const string BenchmarksProject = "FellowshipSim.Benchmarks";
    private const string TestsFolder = "tests";
    private const string TestsProject = "FellowshipSim.Tests";

    public static readonly SimTime Duration = SimTime.FromSeconds(300);

    public static readonly FightSeeds Seeds = FightSeeds.Of(1);

    public static readonly SimTime MidFight = SimTime.FromSeconds(60);

    public static CharacterBuild Build { get; } =
        JsonSerializer.Deserialize<CharacterBuild>(File.ReadAllText(FixturePath("rime_character.json")))!;

    public static string AplText { get; } = File.ReadAllText(FixturePath("rime.simc"));

    public static AplActionLists Actions() => AplParser.ParseScript(AplText);

    public static string IdleAplText { get; } = string.Join('\n', AplText.Split('\n').Where(line =>
        line.Trim() is not { Length: > 0 } action || action.StartsWith('#') || AplParser.ParseActionLine(action) is not { AbilityName: FrostBoltActionName }));

    public static AplActionLists IdleActions() => AplParser.ParseScript(IdleAplText);

    public static AplActionLists Actions(bool idle) => idle ? IdleActions() : Actions();

    public static MonteCarloWorkloadSetup? MonteCarloWorkload(string workload) => workload switch
    {
        SingleTargetWorkload => new MonteCarloWorkloadSetup(1, false),
        MultiTargetWorkload => new MonteCarloWorkloadSetup(MultiTargetCount, false),
        SingleTargetIdleWorkload => new MonteCarloWorkloadSetup(1, true),
        MultiTargetIdleWorkload => new MonteCarloWorkloadSetup(MultiTargetCount, true),
        _ => null,
    };

    public static Hero NewHero() => HeroImporter.Import(Build);

    public static SimulationContext Start(Hero hero, int targets)
    {
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        for (var i = 1; i <= targets; i++)
        {
            ctx.AddEnemy(EnemyIdOffset + i, i, $"Training Dummy {i}", maxHealth: TrainingDummyMaxHealth);
        }
        ctx.Player.CurrentTarget = ctx.AllEnemies.First();
        return ctx;
    }

    public static void RunTo(Hero hero, SimulationContext ctx, AplActionLists actions, SimTime until, LoopCounts? counts = null)
    {
        while (ctx.CurrentTime < until)
        {
            var free = hero.CurrentCast == null && hero.CurrentChannel == null && ctx.CurrentTime >= hero.GlobalCooldownEndTime;
            var acted = free && actions.TryAct(hero, ctx);
            if (counts != null)
            {
                counts.Passes++;
                if (free) counts.Decisions++;
                if (free && !acted) counts.EmptyDecisions++;
            }

            var next = hero.GlobalCooldownEndTime;
            if (hero.CurrentCast != null && hero.CurrentCast.EndTime > next) next = hero.CurrentCast.EndTime;
            if (hero.CurrentChannel != null && hero.CurrentChannel.Ticks.End > next) next = hero.CurrentChannel.Ticks.End;
            if (!acted && next <= ctx.CurrentTime)
            {
                next = actions.NextDecision(hero, ctx);
                if (counts != null) counts.IdleWakes++;
            }
            ctx.RunUntil(next < until ? next : until);
        }
    }

    public static MidFightState AtMidFight(int targets)
    {
        var hero = NewHero();
        var ctx = Start(hero, targets);
        var actions = Actions();
        RunTo(hero, ctx, actions, MidFight);
        return new MidFightState(hero, ctx, actions);
    }

    private static string FixturePath(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var local = Path.Combine(dir.FullName, FixturesFolder, name);
            if (File.Exists(local)) return local;
            if (File.Exists(Path.Combine(dir.FullName, SolutionFile)))
            {
                foreach (var path in new[]
                         {
                             Path.Combine(dir.FullName, BenchmarksFolder, BenchmarksProject, FixturesFolder, name),
                             Path.Combine(dir.FullName, TestsFolder, TestsProject, FixturesFolder, name),
                         })
                {
                    if (File.Exists(path)) return path;
                }
            }
        }
        throw new FileNotFoundException($"Fixture {name} not found from {AppContext.BaseDirectory}");
    }
}

public sealed class LoopCounts
{
    public int Passes;
    public int Decisions;
    public int EmptyDecisions;
    public int IdleWakes;
}
