using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class StatScreenTests(ITestOutputHelper output)
{
    private static readonly Dictionary<Modifier, double> NoValues = [];

    public static TheoryData<string> CheckBags => [.. Directory.EnumerateFiles(CheckBag.Folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Order()];

    [Theory]
    [MemberData(nameof(CheckBags))]
    public async Task With_A_Limit_Of_A_Tenth_Of_A_Check_Bag_The_Picks_Have_The_Best_Of_The_Full_Ranking_Or_A_Tie_Of_It(string name)
    {
        var bag = CheckBag.Load(name);
        var sim = bag.Sim();
        var options = RankOptions.For(sim.Profile.Build.Hero, sim.Settings);
        var limit = bag.Rows.Count / 10;
        var rows = bag.Rows.ToDictionary(r => r.Choices);
        var fightsOfStageOne = ExpectedFights.OfCandidate(options.Stages[0], MeasuredFights.Of(sim.Profile.Build.Hero, options.Measure));
        RankRow Best(IEnumerable<RankRow> ranked) => options.Measure == RankMeasure.Ehrps ? ranked.MinBy(r => r.Mean)! : ranked.MaxBy(r => r.Mean)!;
        var problems = new List<string>();
        for (var sample = 0; sample < bag.Samples; sample++)
        {
            var engine = new CheckBagEngine(bag, sample);
            var screened = await StatScreen.RunAsync(engine, sim.Profile, sim.Settings, options, CheckBag.Request(sim, limit), NoValues);
            var counts = screened.Counts;
            Assert.True((counts.Sampled + counts.Checked) * StatScreen.FightsPerCandidate + screened.Picked.Count * fightsOfStageOne <= limit * fightsOfStageOne);
            var top = Best(screened.Picked.Select(c => bag.FullRowOf(rows[c.Choices], sample)));
            var best = Best(bag.Rows.Select(r => bag.FullRowOf(r, sample)));
            var lost = -RankComparison.Gain(options.Measure, top, best);
            output.WriteLine($"{name} {sample}: {counts}, lost {lost:F1} of {best.Mean:F0} ({lost / best.Mean:P3}), margin {RankComparison.Margin(top, best):F1}");
            if (!RankComparison.Tie(top, best)) problems.Add($"sample {sample}: {top} is below {best}");
        }
        Assert.Empty(problems);
    }

    private static BagRequest Bag(string hero, int options, int limit = 100)
    {
        var profile = RankingFixture.Profile(hero);
        foreach (var kind in GearItem.Of(hero).GroupBy(i => i.Kind))
        {
            var count = kind.Key is GearKind.Weapon or GearKind.Relic ? 1 : options;
            foreach (var item in kind.Where(i => !i.Legendary && profile.Build.Gear.All(p => p.ItemId != i.Id)).Take(count)) profile.Build.AddToBag(new BagItem(item.Id, item.MaxTempers));
        }
        return new BagRequest(profile.Build, BagPicks.Every.SelectionOf(profile.Build, 1), false, limit);
    }

    private static double Value(CombinationKey key) => 20_000 + 30 * key.Stats.Crit + 45 * key.Stats.Haste - 0.08 * key.Stats.Haste * key.Stats.Haste
        + 0.05 * key.Stats.Crit * key.Stats.Expertise + 10 * key.Stats.Spirit + (key.WeaponAbilityId % 7 + 1) * (100 + key.Stats.Crit) + key.Relics.First % 5 * 90;

    [Fact]
    public void A_Sample_Has_The_Lowest_And_Highest_Of_Each_Stat_And_Each_Combination_Of_Weapon_Relics_And_Legendary_Evenly()
    {
        var bag = Bag("Rime", 1);
        var keys = new CombinationKeys(bag.Selection, false);
        var every = BagCombinations.Distinct(bag.Selection, false);
        var screened = new ScreenedBag(bag);
        var sample = screened.Sample(120);
        Assert.Equal(120, sample.Distinct().Count());
        Assert.Equal(sample, new ScreenedBag(bag).Sample(120));
        foreach (var stat in new Func<CombinationKey, int>[] { k => k.Stats.Stamina, k => k.Stats.Primary, k => k.Stats.Crit, k => k.Stats.Expertise, k => k.Stats.Haste, k => k.Stats.Spirit })
        {
            Assert.Equal(every.Min(c => stat(keys.Of(c))), sample.Min(c => stat(keys.Of(c))));
            Assert.Equal(every.Max(c => stat(keys.Of(c))), sample.Max(c => stat(keys.Of(c))));
        }
        var identities = sample.GroupBy(c => CandidateIdentity.Of(keys.Of(c))).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(every.Select(c => CandidateIdentity.Of(keys.Of(c))).Distinct().Count(), identities.Count);
        Assert.InRange(identities.Values.Min(), 120 / identities.Count - 6, 120 / identities.Count);
        Assert.Equal(screened.Enumeration().BesidesWorn, screened.Sample(int.MaxValue).Count);
    }

    [Theory]
    [InlineData(RankMeasure.Dps)]
    [InlineData(RankMeasure.Ehrps)]
    public void The_Picks_Of_A_Quadratic_Measure_Are_Its_Best_Candidates_In_Order(RankMeasure measure)
    {
        var bag = Bag("Rime", 2);
        var keys = new CombinationKeys(bag.Selection, false);
        var screened = new ScreenedBag(bag);
        var sign = measure == RankMeasure.Ehrps ? -1 : 1;
        var rows = screened.Sample(600).Select(c => new ScreenRow(c, sign * Value(keys.Of(c)), 0)).ToList();
        var picks = screened.Pick(new PickRequest(bag, measure, rows, 50, LeastError: 200));
        var best = screened.Sample(int.MaxValue).Select(c => Value(keys.Of(c))).OrderDescending().ToList();
        Assert.InRange(picks.Reaching, 51, best.Count);
        Assert.Equal(50, picks.Picks.Count);
        Assert.All(picks.Picks.Zip(best), p => Assert.Equal(p.Second, sign * p.First.Fit, 20.0));
        Assert.Equal(best[0], Value(keys.Of(picks.Picks[0].Candidate)), 20.0);
        Assert.Equal(200, picks.Error);
    }

    [Fact]
    public void The_Error_Of_A_Noisy_Fit_Is_At_Least_The_Noise_In_The_Fit()
    {
        var bag = Bag("Rime", 1);
        var keys = new CombinationKeys(bag.Selection, false);
        var screened = new ScreenedBag(bag);
        var random = new Random(3);
        double Noise() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        var rows = screened.Sample(400).Select(c => new ScreenRow(c, Value(keys.Of(c)) + 1000 * Noise(), 1.96 * 1100)).ToList();
        Assert.InRange(screened.Pick(new PickRequest(bag, RankMeasure.Dps, rows, 10)).Error, 100, 1000);
    }

    [Fact]
    public async Task A_Bag_Above_The_Limit_Is_Screened_And_A_Bag_Within_It_Is_Not()
    {
        var bag = Bag("Rime", 1);
        var profile = RankingFixture.Profile("Rime") with { Build = bag.Worn };
        var settings = new SimSettings(20, 10, DegreeOfParallelism: 4);
        var options = RankOptions.For("Rime", settings) with { Stages = [new(5, 100, 6), new(2, 200, int.MaxValue)], FullResults = 1 };
        var engine = new RankingEngine();
        var steps = new List<RankingProgress>();
        var result = await BestInBagRun.RunAsync(engine, profile, settings, BagPicks.Every, 200, options, new Steps(steps));
        var screen = result.Counts.Screen!;
        Assert.True(result.Counts.Distinct > 200);
        Assert.Equal(50, screen.Sampled);
        Assert.Equal(screen.Picked, result.Counts.Simmed);
        Assert.InRange(screen.Sampled + screen.Checked + screen.Picked, 50, 200);
        Assert.Equal(screen.LimitReached, result.ToSaved().Notes.Count == 1);
        Assert.Equal([RankingStep.Combinations, RankingStep.ModifierValues, RankingStep.Sample, RankingStep.Candidates], steps.Select(s => s.Step).Distinct());
        Assert.Equal("Finding the combinations with different stats", steps[0].Text);
        Assert.Contains(steps, s => s.Text.StartsWith("Sample: "));
        Assert.Equal(steps.Select(s => s.Fraction).Order(), steps.Select(s => s.Fraction));
        Assert.All(engine.Requests.Where(r => r.Options.Stages is [{ TargetError: 0 }]), r => Assert.NotEqual(settings.FirstSeed, r.Settings.FirstSeed));

        engine.Requests.Clear();
        var whole = await BestInBagRun.RunAsync(engine, profile, settings, BagPicks.Every, result.Counts.Distinct, options);
        Assert.Null(whole.Counts.Screen);
        Assert.Equal(whole.Counts.Distinct - 1, whole.Counts.Simmed);
        Assert.Equal(2, engine.Requests.Count);
    }

    [Fact]
    public async Task A_Cancel_Ends_The_Enumeration_The_Sample_And_The_Pick()
    {
        ISimEngine engine = new LocalSimEngine();
        var bag = Bag("Rime", 1);
        var cancelled = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => engine.EnumerateBagAsync(bag, cancelled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => engine.SampleBagAsync(new SampleRequest(bag, 10), cancelled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => engine.PickBagAsync(new PickRequest(bag, RankMeasure.Dps, [], 10), cancelled));
        Assert.Throws<OperationCanceledException>(() => new ScreenedBag(bag, cancelled));
    }

    [Fact]
    public void The_Requests_And_Replies_Of_The_Screen_Read_Back_From_Their_Json()
    {
        var bag = Bag("Rime", 1);
        var screened = new ScreenedBag(bag);
        var sample = screened.Sample(60);
        var request = new PickRequest(bag, RankMeasure.Dps, [.. sample.Select((c, i) => new ScreenRow(c, 1000 + i, 5))], 20);
        static T Read<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, SimChunks.Json), SimChunks.Json)!;
        var read = Read(request);
        Assert.Equal(sample, new ScreenedBag(Read(new SampleRequest(bag, 60)).Bag).Sample(60));
        Assert.Equal(screened.Pick(request).Picks, new ScreenedBag(read.Bag).Pick(read).Picks);
        Assert.Equal(sample, Read(sample));
        Assert.Equal(screened.Enumeration().Distinct, Read(screened.Enumeration()).Distinct);
    }

    private sealed class Steps(List<RankingProgress> steps) : IProgress<RankingProgress>
    {
        public void Report(RankingProgress value)
        {
            lock (steps) steps.Add(value);
        }
    }
}
