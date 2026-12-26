using System.Diagnostics;
using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class CheckBagWriter(ITestOutputHelper output)
{
    private const string WriteVariable = "SIMFELL_WRITE_CHECK_BAG";
    private const string DungeonSuffix = "-dungeon";
    private const int FirstSampleSeed = 1_000_001;
    private const int Samples = 3;
    private const int LeastCandidates = 350;
    private const int MostCandidates = 600;

    private static readonly IReadOnlyList<RankStage> DpsStages = [new(0, 300, 100), new(0, 1500, 20), new(0, 10_000, 5), new(0, 40_000, int.MaxValue)];
    private static readonly IReadOnlyList<RankStage> TankStages = [new(0, 1000, 100), new(0, 4000, 20), new(0, 12_000, 5), new(0, 40_000, int.MaxValue)];
    private static readonly IReadOnlyList<RankStage> HealerStages = [new(0, 1500, 100), new(0, 6000, 20), new(0, 15_000, int.MaxValue)];

    [Fact]
    public async Task Write_The_Check_Bag_Of_The_Environment_Variable()
    {
        if (Environment.GetEnvironmentVariable(WriteVariable) is not { Length: > 0 } name) return;
        var dungeon = name.EndsWith(DungeonSuffix);
        var data = GameHeroData.ByName(name.Split('-')[0])!;
        var profile = RankingFixture.Profile(data.Name);
        CheckBag.Fill(profile.Build, randomTempers: data.Name is "Mara" or "Vigour", armorCounts: data.Role != Role.Dps, LeastCandidates, MostCandidates);
        var settings = new SimSettings(1, 300, DegreeOfParallelism: 4, Dungeon: dungeon ? DefaultDungeons.Default : null, Seed: 1);
        profile = SimProfile.Parse(new SimProfile(profile, settings).Format()).Profile;
        var focus = data.Role switch
        {
            Role.Healer => new RankFocus(RankMeasure.Hps, RankMeasure.Hps),
            Role.Tank => new RankFocus(RankMeasure.Ehrps, RankMeasure.Ehrps),
            _ => new RankFocus(RankMeasure.Dps),
        };
        var engine = new LocalSimEngine();
        var bag = CheckBag.Request(new SimProfile(profile, settings), int.MaxValue);
        var candidates = new ScreenedBag(bag).Enumeration().WithinLimit!;
        var values = await ModifierValues.MeasureAsync(engine, profile, settings, focus);
        var changes = candidates.Select((c, i) => new RankCandidate(i, c.ToChange(bag.Selection, profile.Build, values))).ToList();

        Task<RankResult> Rank(int seed, IReadOnlyList<RankCandidate> rows, IReadOnlyList<RankStage> stages) =>
            engine.RankAsync(new RankRequest(profile, settings with { Seed = seed }, rows, new RankOptions(stages, focus, FullResults: 0)));

        var clock = Stopwatch.StartNew();
        output.WriteLine($"{name}: {candidates.Count} candidates");
        var samples = new List<Dictionary<int, RankRow>>();
        for (var sample = 0; sample < Samples; sample++)
        {
            var ranked = await Rank(FirstSampleSeed + sample, changes, [new(0, StatScreen.FightsPerCandidate, int.MaxValue)]);
            samples.Add(ranked.Rows.ToDictionary(r => r.CandidateId!.Value));
        }
        var full = await Rank(1, changes, data.Role switch { Role.Healer => HealerStages, Role.Tank => TankStages, _ => DpsStages });
        var rows = full.Rows.Select(r => new CheckBag.Row(candidates[r.CandidateId!.Value].Choices, [.. samples.Select(s => Math.Round(s[r.CandidateId!.Value].Mean, 1))],
            Math.Round(samples.Average(s => s[r.CandidateId!.Value].GainMargin!.Value), 1), Math.Round(r.Mean, 2), Math.Round(r.GainMargin!.Value, 2))).ToList();
        var written = new CheckBag(new SimProfile(profile, settings).Format(), Commit(), FirstSampleSeed, data.Role switch { Role.Healer => HealerStages, Role.Tank => TankStages, _ => DpsStages }, rows);
        output.WriteLine($"Samples and full ranking: {clock.Elapsed.TotalMinutes:F1} min");
        await File.WriteAllTextAsync(CheckBag.FileOf(name), JsonSerializer.Serialize(written, CheckBag.Json));
    }

    private static string Commit()
    {
        using var git = Process.Start(new ProcessStartInfo("git", "rev-parse HEAD") { WorkingDirectory = TestPaths.RepositoryRoot, RedirectStandardOutput = true })!;
        return git.StandardOutput.ReadToEnd().Trim();
    }
}
