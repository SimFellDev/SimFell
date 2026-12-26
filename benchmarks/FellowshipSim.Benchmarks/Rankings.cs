using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Benchmarks;

public static class Rankings
{
    public const string FixedFights = "fixed";
    public const string FirstStage = "stage1";
    public const string EveryStage = "stages";

    public const string EveryDrop = "droptimizer";

    private const int HeroArgument = 1;
    private const int StagesArgument = 2;
    private const int CandidatesArgument = 3;
    private const int ThreadsArgument = 4;
    private const int RequestFileArgument = 5;
    private const int ResultFileArgument = 6;
    private const string DefaultHero = "Rime";
    private const string DefaultCandidates = "2000";
    private const string DefaultThreads = "8";
    private const string ProfilesFolder = "profiles";
    private const string PatchFolder = "winter-reset";
    private const int CandidateSeed = 1;
    private const int MicrosecondsPerSecond = 1_000_000;

    public static async Task RunAsync(string[] args)
    {
        var hero = args.ElementAtOrDefault(HeroArgument) ?? DefaultHero;
        var stages = args.ElementAtOrDefault(StagesArgument) ?? FixedFights;
        var candidates = int.Parse(args.ElementAtOrDefault(CandidatesArgument) ?? DefaultCandidates, CultureInfo.InvariantCulture);
        var threads = int.Parse(args.ElementAtOrDefault(ThreadsArgument) ?? DefaultThreads, CultureInfo.InvariantCulture);
        if (stages == EveryDrop)
        {
            await RankDropsAsync(hero, threads, args.ElementAtOrDefault(ResultFileArgument));
            return;
        }
        var request = Request(hero, stages, candidates, threads);
        if (args.ElementAtOrDefault(RequestFileArgument) is { } file)
        {
            await File.WriteAllTextAsync(file, JsonSerializer.Serialize(request, SimChunks.Json));
        }

        var actions = AplParser.ParseScript(request.Base.ActionList);
        _ = new MonteCarloSimulator(request.Base.Build, actions);
        var clock = Stopwatch.StartNew();
        foreach (var candidate in request.Candidates) _ = new MonteCarloSimulator(candidate.Change.ApplyTo(request.Base.Build), actions);
        var buildSeconds = clock.Elapsed.TotalSeconds;

        clock.Restart();
        var result = await new LocalSimEngine().RankAsync(request);
        var seconds = clock.Elapsed.TotalSeconds;
        var fights = result.Stages.Sum(s => s.Fights);
        Console.WriteLine($"{hero}, {stages}, {candidates:N0} candidates, {threads} threads: {fights:N0} fights in {seconds:F1} s, "
            + $"{fights / seconds:N0} fights/s, {candidates / seconds:N1} candidates/s; one hero built in {buildSeconds / candidates * MicrosecondsPerSecond:N0} µs");
        foreach (var stage in result.Stages) Console.WriteLine($"  {stage}");
        if (args.ElementAtOrDefault(ResultFileArgument) is { } resultFile)
        {
            await File.WriteAllTextAsync(resultFile, JsonSerializer.Serialize(result, SimChunks.Json));
        }
    }

    private static async Task RankDropsAsync(string hero, int threads, string? resultFile)
    {
        var steps = new StepClock();
        var result = await DroptimizerRun.RunAsync(new LocalSimEngine(), Profile(hero), Settings(threads), DungeonRun.Default, GearItem.DungeonsOf(hero), progress: steps);
        steps.Write();
        foreach (var stage in result.Result.Stages) Console.WriteLine($"  {stage}");
        if (resultFile != null) await File.WriteAllTextAsync(resultFile, JsonSerializer.Serialize(result.ToSaved(), SimChunks.Json));
    }

    private sealed class StepClock : IProgress<RankingProgress>
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly List<StepTime> _steps = [];

        private readonly record struct StepTime(RankingStep Step, RankPrecision? Stage, double Start, double End, long Fights);

        public void Report(RankingProgress value)
        {
            lock (_steps)
            {
                var now = _clock.Elapsed.TotalSeconds;
                if (_steps.Count > 0 && _steps[^1].Step == value.Step && _steps[^1].Stage == value.Stage)
                {
                    _steps[^1] = _steps[^1] with { End = now, Fights = value.FightsDone };
                }
                else _steps.Add(new StepTime(value.Step, value.Stage, _steps.Count > 0 ? _steps[^1].End : 0, now, value.FightsDone));
            }
        }

        public void Write()
        {
            foreach (var (step, stage, start, end, fights) in _steps)
            {
                Console.WriteLine($"{step}{(stage is { } precision ? $", {RankPrecisions.NameOf(precision)}" : "")}: {end - start:F1} s, {fights:N0} fights, {fights / (end - start):N0} fights/s");
            }
            Console.WriteLine($"{_clock.Elapsed.TotalSeconds:F1} s in all");
        }
    }

    private static SimcProfile Profile(string hero) =>
        SimcProfile.Load(Path.Combine(RepositoryRoot(), ProfilesFolder, PatchFolder, $"{PatchFolder}_{hero.ToLowerInvariant()}.simc")) with
        {
            ActionList = DefaultActionLists.Read(hero, DefaultActionLists.Names(hero)[0])!,
        };

    private static SimSettings Settings(int threads) => new(Iterations: 1, DurationSeconds: Fight.Duration.TotalSeconds, DegreeOfParallelism: threads);

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, Fight.SolutionFile))) folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException($"No folder above {AppContext.BaseDirectory} has {Fight.SolutionFile}.");
    }

    private static RankRequest Request(string hero, string stages, int candidates, int threads)
    {
        var profile = Profile(hero);
        var settings = Settings(threads);
        var options = RankOptions.For(RankingKind.BestInBag, hero, settings, candidates) with { FullResults = 0 };
        options = stages switch
        {
            FixedFights => options with { Stages = [new RankStage(TargetError: 0, MostFights: StatScreen.FightsPerCandidate, MostSurvivors: int.MaxValue)] },
            FirstStage => options with { Stages = [options.Stages[0]] },
            EveryStage => options,
            _ => throw new ArgumentException($"Unknown stages '{stages}' ({FixedFights}, {FirstStage} or {EveryStage})"),
        };
        var random = new Random(CandidateSeed);
        var gear = profile.Build.Gear;
        var worn = profile with { Build = new BuildChange(Gear: [.. gear.Select(p => p with { Tempers = p.Tempers / 2 })]).ApplyTo(profile.Build) };
        return new RankRequest(worn, settings, [.. Enumerable.Range(1, candidates).Select(id => new RankCandidate(id, new BuildChange(
            Gear: [.. gear.Select(p => p with { Tempers = random.Next(p.Tempers + 1) })])))], options);
    }
}
