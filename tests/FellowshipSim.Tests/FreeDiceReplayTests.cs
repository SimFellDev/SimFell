using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class FreeDiceReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void FreeDice_Replay_Of_One_Fight()
    {
        var data = Path.Combine(TestPaths.RepositoryRoot, "data");
        var scripts = Path.Combine(data, "scripts");
        if (!Directory.Exists(scripts) || Directory.GetFiles(scripts, "*.replay.json").Length == 0)
        {
            output.WriteLine("No replay scripts downloaded; nothing to run.");
            return;
        }

        var all = Directory.GetFiles(scripts, "*.replay.json").OrderBy(f => f)
            .Select(f => Path.GetFileName(f).Replace(".replay.json", "")).ToList();
        var setting = Environment.GetEnvironmentVariable("FREEDICE_REVIEW");
        var reviews = setting is null or "all" ? all : [setting];
        var iterations = int.TryParse(Environment.GetEnvironmentVariable("FREEDICE_ITERATIONS"), out var parsedIterations) ? parsedIterations : 10;
        var seedSetting = Environment.GetEnvironmentVariable("FREEDICE_SEED");
        var seed = seedSetting == "random" ? Random.Shared.Next(1, int.MaxValue / 2) : int.TryParse(seedSetting, out var parsedSeed) ? parsedSeed : 1;

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var replayed = 0;
        foreach (var review in reviews)
        {
            var script = ReplayScript.Load(Path.Combine(scripts, $"{review}.replay.json"));
            if (!ReplayDriver.SupportsHero(script.Player.Hero) || script.Character == null) continue;
            var result = FreeDiceReplay.Run(script, iterations, seed);
            var text = $"seeds {seed}-{seed + iterations - 1}\n" + result;
            output.WriteLine($"{review}: {result.Mean / result.LogDamage:P1} of log, log at the {result.LogPercentile:P0} point ({result.Elapsed.TotalSeconds:F1}s)");
            File.WriteAllText(Path.Combine(data, "reviews", $"{review}.freedice.txt"), text);
            File.WriteAllText(Path.Combine(data, "reviews", $"{review}.freedice.json"), System.Text.Json.JsonSerializer.Serialize(result.ToSummary()));
            FreeDiceReportWriter.Write(result, Path.Combine(data, "reviews", $"{review}.freedice.html"),
                $"<nav class=\"fightnav\"><a href=\"{review}.html\">Exact replay</a></nav>");

            Assert.Equal(iterations, result.EngineTotals.Count);
            Assert.True(result.Mean > 0);
            replayed++;
            if (setting == null) break;
        }
        output.WriteLine($"{replayed} fights x {iterations} runs in {clock.Elapsed.TotalSeconds:F1}s");
    }
}
