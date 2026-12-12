using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using Superpower;

namespace FellowshipSim.Engine;

public sealed class SimChunks
{
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerOptions.Web)
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private readonly MonteCarloSimulator _simulator;
    private readonly SimSettings _settings;
    private readonly FightOptions _fight;

    public SimChunks(SimcProfile profile, SimSettings settings)
    {
        CheckDungeon(settings);
        _simulator = NewSimulator(profile);
        _settings = settings;
        _fight = settings.FightFor(profile);
    }

    public static int Count(SimSettings settings) => MonteCarloSimulator.ChunkCount(settings.Iterations, settings.TargetError);

    public static SimProgress Progress(SimSettings settings, int completed, double? error, bool done = false) =>
        settings.TargetError > 0
            ? new SimProgress(completed, done ? completed : settings.Iterations, error, settings.TargetError)
            : new SimProgress(completed, settings.Iterations);

    public MonteCarloChunk Run(int chunk, CancellationToken ct = default) =>
        _simulator.RunChunk(chunk, SimTime.FromSeconds(_settings.DurationSeconds), _settings.Iterations, _settings.TargetCount,
            _settings.FirstSeed, cancellationToken: ct, fight: _fight, targetError: _settings.TargetError);

    public SimResult Combine(IReadOnlyList<MonteCarloChunk> chunks)
    {
        var duration = SimTime.FromSeconds(_settings.DurationSeconds);
        var combined = MonteCarloSimulator.Combine(chunks, duration, _settings.Iterations, targetError: _settings.TargetError);
        var result = SimResult.From(combined);
        if (combined.TypicalFight is not { } typical) return result;
        var rolled = _simulator.RollFight(typical, duration, _settings.TargetCount, _settings.FirstSeed, _fight);
        return result with { Casts = rolled.Casts, Hits = rolled.Hits, HitsTaken = rolled.HitsTaken, Heals = rolled.Heals, DeathEvents = rolled.Deaths };
    }

    public static void CheckDungeon(SimSettings settings)
    {
        if (settings.Dungeon?.Problem() is { } problem) throw new SimEngineException(problem);
    }

    public static MonteCarloSimulator NewSimulator(SimcProfile profile)
    {
        try
        {
            return new MonteCarloSimulator(profile.Build, AplParser.ParseScript(profile.ActionList));
        }
        catch (Exception exception) when (exception is ParseException or InvalidOperationException)
        {
            throw new SimEngineException(exception.Message, exception);
        }
    }
}
