using FellowshipSim.Core.APL;
using FellowshipSim.Core.Import;
using Superpower;

namespace FellowshipSim.Engine.Ranking;

public sealed class RankSims
{
    public const int ChunkFights = 50;

    private readonly record struct CandidateSim(MonteCarloSimulator Simulator, FightOptions Fight);

    private readonly SimcProfile _base;
    private readonly SimSettings _settings;
    private readonly RankOptions _options;
    private readonly FightSeeds _seeds;
    private readonly AplActionLists _actions;

    public RankSims(SimcProfile baseProfile, SimSettings settings, RankOptions options)
    {
        SimChunks.CheckDungeon(settings);
        try
        {
            _actions = AplParser.ParseScript(baseProfile.ActionList);
        }
        catch (ParseException exception)
        {
            throw new SimEngineException(exception.Message, exception);
        }
        _base = baseProfile;
        _settings = settings;
        _options = options;
        _seeds = settings.Seeds ?? throw new ArgumentException("The settings of a ranking have the seeds of its run.", nameof(settings));
    }

    public IReadOnlyList<RankWorkResult> Run(IReadOnlyList<RankWork> batch, CancellationToken ct = default) =>
        batch.Select(work => new RankWorkResult(work.Index, work.FirstChunk, Run(work, ct))).ToList();

    private IReadOnlyList<RankChunk> Run(RankWork work, CancellationToken ct)
    {
        var (simulator, fight) = SimOf(work.Candidate);
        var seeds = _seeds with { Build = work.Index };
        var chunks = new List<RankChunk>(work.Chunks);
        for (var chunk = work.FirstChunk; chunk < work.FirstChunk + work.Chunks; chunk++)
        {
            chunks.Add(ChunkOf(simulator.RunMeasures(chunk * ChunkFights, ChunkFights, SimTime.FromSeconds(_settings.DurationSeconds),
                seeds, _settings.TargetCount, ct, fight), _options.Focus));
        }
        return chunks;
    }

    private CandidateSim SimOf(RankCandidate? candidate)
    {
        try
        {
            var profile = ProfileOf(_base, candidate);
            return new CandidateSim(new MonteCarloSimulator(profile.Build, _actions), _settings.FightFor(profile));
        }
        catch (Exception exception) when (exception is ParseException or InvalidOperationException)
        {
            throw new SimEngineException(candidate == null ? exception.Message : $"Candidate {candidate.Id}: {exception.Message}", exception);
        }
    }

    public static SimcProfile ProfileOf(SimcProfile baseProfile, RankCandidate? candidate) =>
        candidate == null ? baseProfile : baseProfile with { Build = candidate.Change.ApplyTo(baseProfile.Build) };

    private static RankChunk ChunkOf(FightMeasures fights, RankFocus focus)
    {
        if (focus.Survival is not { } survival) return new RankChunk(fights.Dps);
        var values = survival == RankMeasure.Ehrps ? fights.Ehrps : fights.Hps;
        if (values == null && focus.Measure != RankMeasure.Dps) throw new SimEngineException($"The sim has no {RankFocus.UnitOf(survival)} to rank by.");
        return new RankChunk(fights.Dps, values == null ? new float[fights.Dps.Length] : Array.ConvertAll(values, v => (float)v),
            fights.UnmitigatedDamage, fights.DamageTaken, fights.Seconds);
    }
}
