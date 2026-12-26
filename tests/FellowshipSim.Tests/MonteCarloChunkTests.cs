using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class MonteCarloChunkTests
{
    private const string Apl = """
        actions+=/flight_of_the_navir
        actions+=/ice_blitz
        actions+=/winters_blessing
        actions+=/ice_comet
        actions+=/glacial_blast
        actions+=/freezing_torrent
        actions+=/bursting_ice
        actions+=/cold_snap
        actions+=/frost_bolt
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    [Theory]
    [InlineData(250, 2, true)]
    public void Chunks_Run_Apart_Combine_To_The_Runs_Result(int iterations, int targets, bool keepFightDamage)
    {
        var build = JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "rime_character.json")))!;
        var duration = SimTime.FromSeconds(60);
        var whole = new MonteCarloSimulator(build, AplParser.ParseScript(Apl))
            .Run(duration, iterations, targets, seeds: FightSeeds.Of(5), degreeOfParallelism: 4, keepFightDamage: keepFightDamage, rollTypicalFight: true);

        var workers = new[] { new MonteCarloSimulator(build, AplParser.ParseScript(Apl)), new MonteCarloSimulator(build, AplParser.ParseScript(Apl)) };
        var chunks = Enumerable.Range(0, MonteCarloSimulator.ChunkCount(iterations))
            .Select(i => workers[i % 2].RunChunk(i, duration, iterations, FightSeeds.Of(5), targets, keepFightDamage: keepFightDamage))
            .Select(c => JsonSerializer.Deserialize<MonteCarloChunk>(JsonSerializer.Serialize(c, Json), Json)!)
            .ToList();
        var combined = MonteCarloSimulator.Combine(chunks, duration, iterations, FightSeeds.Of(5), keepFightDamage);
        var rolled = workers[1].RollFight(combined.TypicalFight!.Value, duration, FightSeeds.Of(5), targets);

        Assert.Equal(JsonSerializer.Serialize(whole.Hits, Json), JsonSerializer.Serialize(rolled.Hits, Json));
        Assert.Equal(JsonSerializer.Serialize(whole.Casts, Json), JsonSerializer.Serialize(rolled.Casts, Json));
        var wholeJson = JsonSerializer.SerializeToNode(whole, Json)!.AsObject();
        var combinedJson = JsonSerializer.SerializeToNode(combined, Json)!.AsObject();
        foreach (var rolledPart in new[] { "hits", "casts" })
        {
            wholeJson.Remove(rolledPart);
            combinedJson.Remove(rolledPart);
        }
        Assert.Equal(wholeJson.ToJsonString(), combinedJson.ToJsonString());
        Assert.Equal(iterations, combined.Distribution!.Counts.Sum());
        Assert.Equal(combined.MinDps, combined.Distribution.Min);
        Assert.Equal(combined.MaxDps, combined.Distribution.Max);
    }

    [Theory]
    [InlineData(4)]
    public void Chunks_Of_A_Run_With_Incoming_Hits_And_Heals_Combine_To_The_Runs_Result(int chunkCount)
    {
        var iterations = chunkCount;
        Assert.Equal(chunkCount, MonteCarloSimulator.ChunkCount(iterations));
        var options = new FightOptions { Party = [new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700)] };
        var duration = SimTime.FromSeconds(60);
        var whole = IncomingFights.Simulator(IncomingFights.Rolled, scripted: false)
            .Run(duration, iterations, seeds: FightSeeds.Of(3), degreeOfParallelism: 4, fight: options, rollTypicalFight: true);

        var workers = new[] { IncomingFights.Simulator(IncomingFights.Rolled, scripted: false), IncomingFights.Simulator(IncomingFights.Rolled, scripted: false) };
        var chunks = Enumerable.Range(0, chunkCount)
            .Select(i => workers[i % 2].RunChunk(i, duration, iterations, FightSeeds.Of(3), fight: options))
            .Select(c => JsonSerializer.Deserialize<MonteCarloChunk>(JsonSerializer.Serialize(c, Json), Json)!)
            .ToList();
        var combined = MonteCarloSimulator.Combine(chunks, duration, iterations, FightSeeds.Of(3));
        var rolled = workers[1].RollFight(combined.TypicalFight!.Value, duration, FightSeeds.Of(3), options: options);

        Assert.NotNull(whole.DamageTaken);
        Assert.NotNull(whole.Healing);
        Assert.NotNull(whole.PartyDamageTaken);
        Assert.NotNull(whole.HealthTimeline);
        Assert.True(whole.Deaths!.Deaths > 0);
        Assert.Equal(JsonSerializer.Serialize(whole.HitsTaken, Json), JsonSerializer.Serialize(rolled.HitsTaken, Json));
        Assert.Equal(JsonSerializer.Serialize(whole.Heals, Json), JsonSerializer.Serialize(rolled.Heals, Json));
        Assert.Equal(JsonSerializer.Serialize(whole.DeathEvents, Json), JsonSerializer.Serialize(rolled.Deaths, Json));
        Assert.NotNull(rolled.HitsTaken);
        var wholeJson = JsonSerializer.SerializeToNode(whole, Json)!.AsObject();
        var combinedJson = JsonSerializer.SerializeToNode(combined, Json)!.AsObject();
        foreach (var rolledPart in new[] { "hits", "casts", "hitsTaken", "heals", "deathEvents" })
        {
            wholeJson.Remove(rolledPart);
            combinedJson.Remove(rolledPart);
        }
        Assert.Equal(wholeJson.ToJsonString(), combinedJson.ToJsonString());
    }

    [Theory]
    [InlineData(4)]
    public void Chunks_Of_A_Tanks_Run_Combine_To_The_Runs_External_Healing(int chunkCount)
    {
        var iterations = chunkCount;
        var options = TankFights.Options();
        var duration = SimTime.FromSeconds(60);
        const double max = 50_000;
        var whole = TankFights.Simulator(max, TankFights.Rolled(max), scripted: false)
            .Run(duration, iterations, seeds: FightSeeds.Of(3), degreeOfParallelism: 4, fight: options, rollTypicalFight: true);

        var workers = new[] { TankFights.Simulator(max, TankFights.Rolled(max), scripted: false), TankFights.Simulator(max, TankFights.Rolled(max), scripted: false) };
        var chunks = Enumerable.Range(0, chunkCount)
            .Select(i => workers[i % 2].RunChunk(i, duration, iterations, FightSeeds.Of(3), fight: options))
            .Select(c => JsonSerializer.Deserialize<MonteCarloChunk>(JsonSerializer.Serialize(c, Json), Json)!)
            .ToList();
        var combined = MonteCarloSimulator.Combine(chunks, duration, iterations, FightSeeds.Of(3));

        Assert.NotNull(whole.MeanExternalHealingRequired);
        Assert.NotNull(whole.ExternalHealingTimeline);
        Assert.True(whole.MeanExternalHealingRequired > 0);
        Assert.Equal(whole.MeanExternalHealingRequired, combined.MeanExternalHealingRequired);
        Assert.Equal(whole.ExternalHealingRequiredStandardDeviation, combined.ExternalHealingRequiredStandardDeviation);
        var wholeJson = JsonSerializer.SerializeToNode(whole, Json)!.AsObject();
        var combinedJson = JsonSerializer.SerializeToNode(combined, Json)!.AsObject();
        foreach (var rolledPart in new[] { "hits", "casts", "hitsTaken", "heals", "deathEvents" })
        {
            wholeJson.Remove(rolledPart);
            combinedJson.Remove(rolledPart);
        }
        Assert.Equal(wholeJson.ToJsonString(), combinedJson.ToJsonString());
    }

    [Fact]
    public void A_Tanks_Run_To_A_Target_Error_Ends_At_The_Same_Chunk_On_Threads_And_On_The_Page()
    {
        const int most = 2000;
        const double target = 1;
        const double max = 50_000;
        var options = TankFights.Options();
        var duration = SimTime.FromSeconds(20);
        var whole = TankFights.Simulator(max, TankFights.Rolled(max), scripted: false)
            .Run(duration, most, seeds: FightSeeds.Of(3), degreeOfParallelism: 4, fight: options, targetError: target);
        var chunks = Enumerable.Range(0, MonteCarloSimulator.ChunkCount(most, target))
            .Select(i => TankFights.Simulator(max, TankFights.Rolled(max), scripted: false).RunChunk(i, duration, most, FightSeeds.Of(3), fight: options, targetError: target))
            .Select(c => JsonSerializer.Deserialize<MonteCarloChunk>(JsonSerializer.Serialize(c, Json), Json)!)
            .ToList();

        var progress = new Engine.SimChunkProgress(new Engine.SimSettings(most, duration.TotalSeconds, Seed: 3, TargetError: target));
        foreach (var chunk in chunks.AsEnumerable().Reverse()) progress.Add(chunk.Index, chunk.ErrorMoments);
        Assert.True(progress.ResultChunks < chunks.Count);
        Assert.Equal(whole.Iterations, chunks.Take(progress.ResultChunks).Sum(c => (int)c.Count));
        var result = Engine.SimResult.From(whole);
        Assert.True(result.MarginPercent < target);
        Assert.NotEqual(Core.Engine.DpsMoments.MarginPercentOf(result.StandardDeviation, result.Iterations, result.MeanDps), result.MarginPercent);

        var combined = MonteCarloSimulator.Combine(chunks.Take(progress.ResultChunks).ToList(), duration, most, FightSeeds.Of(3), targetError: target);
        Assert.Equal(JsonSerializer.Serialize(whole, Json), JsonSerializer.Serialize(combined, Json));
    }

    [Fact]
    public void Combine_Wants_Every_Chunk_In_Order()
    {
        var build = JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "rime_character.json")))!;
        var simulator = new MonteCarloSimulator(build, AplParser.ParseScript(Apl));
        var duration = SimTime.FromSeconds(30);
        var first = simulator.RunChunk(0, duration, 3, FightSeeds.Of(1));
        var second = simulator.RunChunk(1, duration, 3, FightSeeds.Of(1));
        Assert.Throws<ArgumentException>(() => MonteCarloSimulator.Combine([second, first, simulator.RunChunk(2, duration, 3, FightSeeds.Of(1))], duration, 3, FightSeeds.Of(1)));
        Assert.Throws<ArgumentException>(() => MonteCarloSimulator.Combine([first, second], duration, 3, FightSeeds.Of(1)));
    }
}
