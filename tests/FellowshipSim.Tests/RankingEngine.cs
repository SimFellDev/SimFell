using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

public sealed class RankingEngine : ISimEngine
{
    private readonly LocalSimEngine _engine = new();

    public List<RankRequest> Requests { get; } = [];

    public List<SimmedFight>? Fights { get; init; }

    public readonly record struct SimmedFight(FightSeeds Seeds, FightSeed Seed);

    public Func<CharacterBuild, double>? ScoreOf { get; set; }

    public Func<CharacterBuild, SideValues>? SidesOf { get; set; }

    public Func<RankCandidate?, double> MeanOf { get; set; } = c => 1000 + (c?.Id ?? 0);

    public Task<RankResult> RankAsync(RankRequest request, IProgress<RankProgress>? progress = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Requests.Add(request);
        if (Fights != null) return RecordedAsync(request, progress, ct);
        if (ScoreOf is { } score) return ScoredAsync(request, score, progress, ct);
        if (request.Options.Stages is not [{ Precision: RankPrecision.Medium }]) return _engine.RankAsync(request, progress, ct);
        progress?.Report(new RankProgress(1, 1, 1, 2));
        return Task.FromResult(new RankResult(new RankRow(null, MeanOf(null), 1, 100, 1),
            [.. request.Candidates.Select(c => new RankRow(c.Id, MeanOf(c), 1, 100, 1))], [], []));
    }

    private async Task<RankResult> RecordedAsync(RankRequest request, IProgress<RankProgress>? progress, CancellationToken ct)
    {
        var run = new RankRun(request);
        await run.RunStagesAsync(1, (_, batch, _) => Task.FromResult<IReadOnlyList<RankWorkResult>>([.. batch.Select(work =>
        {
            var seeds = request.Settings.Seeds!.Value with { Build = work.Index };
            Record(seeds, work.FirstChunk * RankSims.ChunkFights, work.Chunks * RankSims.ChunkFights);
            return new RankWorkResult(work.Index, work.FirstChunk, [.. Enumerable.Range(work.FirstChunk, work.Chunks).Select(chunk => new RankChunk(
                [.. Enumerable.Range(chunk * RankSims.ChunkFights, RankSims.ChunkFights).Select(f => 1000 + 100 * new SimulationRng(seeds[f]).NextDouble())]))]);
        })]), progress, ct);
        return await run.FinishAsync(async (profile, settings, fights) =>
        {
            var result = await _engine.SimulateAsync(profile, settings, fights, ct);
            Assert.Equal(settings.Seeds, result.Seeds);
            Record(result.Seeds!.Value, 0, result.Iterations);
            return result;
        }, progress);
    }

    private void Record(FightSeeds seeds, int first, int fights) =>
        Fights!.AddRange(Enumerable.Range(first, fights).Select(f => new SimmedFight(seeds, seeds[f])));

    private async Task<RankResult> ScoredAsync(RankRequest request, Func<CharacterBuild, double> score, IProgress<RankProgress>? progress, CancellationToken ct)
    {
        progress?.Report(new RankProgress(1, request.Options.Stages.Count, 1, 1));
        progress?.Report(new RankProgress(request.Options.Stages.Count, request.Options.Stages.Count, 1, 1));
        RankRow RowOf(int? id, CharacterBuild build) => SidesOf?.Invoke(build) is { } sides
            ? new RankRow(id, score(build), 0.01, 100, 1, Dps: new(sides.Dps, 0.01, 0.01), Survival: new(sides.Survival, 0.01, 0.01))
            : new RankRow(id, score(build), 0.01, 100, 1);
        var worn = RowOf(null, request.Base.Build);
        var rows = request.Candidates.Select(c => RowOf(c.Id, c.Change.ApplyTo(request.Base.Build)));
        var ranked = (request.Options.Measure == RankMeasure.Ehrps ? rows.OrderBy(r => r.Mean) : rows.OrderByDescending(r => r.Mean))
            .OrderBy(r => request.Options.LossLimit?.OverOf(request.Options.Focus, r, worn) != null).ToList();
        var results = new List<RankedResult>();
        if (request.Options.FullResults > 0)
        {
            progress?.Report(new RankProgress(request.Options.Stages.Count + 1, request.Options.Stages.Count, 1, 1));
            foreach (var candidate in request.Candidates.Prepend(null)) results.Add(new RankedResult(candidate?.Id, await _engine.SimulateAsync(RankSims.ProfileOf(request.Base, candidate), request.Settings, ct: ct)));
        }
        return new RankResult(worn, ranked, [], results);
    }

    public Task<IReadOnlyList<string>> GetHeroesAsync(CancellationToken ct = default) => _engine.GetHeroesAsync(ct);

    public Task<AplVocabulary?> GetVocabularyAsync(string hero, CancellationToken ct = default) => _engine.GetVocabularyAsync(hero, ct);

    public Task<AplExpressionCheck?> CheckExpressionAsync(string hero, string text, CancellationToken ct = default) => _engine.CheckExpressionAsync(hero, text, ct);

    public Task<AplExpressionCheck?> CheckActionListAsync(string hero, string text, CancellationToken ct = default) => _engine.CheckActionListAsync(hero, text, ct);

    public Task<AplDocumentActions> ParseActionListAsync(string text, CancellationToken ct = default) => _engine.ParseActionListAsync(text, ct);

    public Task<AplDocumentText> WriteActionListAsync(IReadOnlyList<AplDocumentAction> actions, CancellationToken ct = default) => _engine.WriteActionListAsync(actions, ct);

    public Task<ReviewArtifacts> ReviewAsync(Stream rawFight, int playerId, IProgress<string>? progress = null, CancellationToken ct = default) =>
        _engine.ReviewAsync(rawFight, playerId, progress, ct);

    public Task<ImportedProfile> ImportFightAsync(Stream wholeFight, int playerId, SimcProfile profile, SimSettings settings, CancellationToken ct = default) =>
        _engine.ImportFightAsync(wholeFight, playerId, profile, settings, ct);

    public Task<SimResult> SimulateAsync(SimcProfile profile, SimSettings settings, IProgress<SimProgress>? progress = null, CancellationToken ct = default) =>
        _engine.SimulateAsync(profile, settings, progress, ct);

    public Task<AplFightTrace> TraceFightAsync(SimcProfile profile, SimSettings settings, CancellationToken ct = default) => _engine.TraceFightAsync(profile, settings, ct);
}
