using System.Security.Cryptography;
using System.Text.Json;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class ReplayScriptBaselineTests(ITestOutputHelper output)
{
    private static readonly string Baseline = Path.Combine(TestPaths.RepositoryRoot, "data", "script-baseline", "scripts.tsv");

    [Fact]
    public async Task Every_Players_Script_Equals_The_Baseline()
    {
        if (!File.Exists(Baseline))
        {
            output.WriteLine($"No baseline at {Baseline}.");
            return;
        }
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var expected = File.ReadAllLines(Baseline).Select(l => l.Split('\t'))
            .ToDictionary(p => new DownloadedFight(p[0], int.Parse(p[1]), int.Parse(p[2])), p => string.Join('\t', p[3..]));
        var differences = new List<string>();
        var compared = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId))
            {
                if (!expected.Remove(new DownloadedFight(reportCode, fightId, player.Id), out var want)) continue;
                string got;
                try
                {
                    var script = ReplayScriptBuilder.Build(raw, player.Id);
                    got = $"{script.Length}\t{Convert.ToHexString(SHA256.HashData(script))}";
                }
                catch (Exception exception)
                {
                    got = $"error\t{exception.GetType().Name}: {exception.Message}";
                }
                compared++;
                if (got != want) differences.Add($"{reportCode} fight {fightId} player {player.Id}: {got} (baseline {want})");
            }
        }
        output.WriteLine($"{compared} scripts compared.");
        Assert.Empty(differences);
        var fights = library.ListDownloadedFights().ToHashSet();
        Assert.Empty(expected.Keys.Where(fights.Contains));
    }

    [Fact]
    public async Task Every_Downloaded_Fight_Is_In_Time_Order()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var outOfOrder = new List<string>();
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            if (FirstOutOfOrder(raw) is { } timestamp) outOfOrder.Add($"{reportCode} fight {fightId} player {playerId} at {timestamp}");
        }
        Assert.Empty(outOfOrder);
    }

    private static double? FirstOutOfOrder(byte[] raw)
    {
        var reader = new Utf8JsonReader(raw);
        reader.Read();
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var events = reader.ValueTextEquals("events"u8);
            reader.Read();
            if (!events || reader.TokenType != JsonTokenType.StartArray)
            {
                reader.Skip();
                continue;
            }
            var last = double.NegativeInfinity;
            while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
            {
                var timestamp = 0.0;
                while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                {
                    var isTimestamp = reader.ValueTextEquals("timestamp"u8);
                    reader.Read();
                    if (isTimestamp && reader.TokenType == JsonTokenType.Number) timestamp = reader.GetDouble();
                    reader.Skip();
                }
                if (timestamp < last) return timestamp;
                last = timestamp;
            }
        }
        return null;
    }
}
