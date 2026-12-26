using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

public sealed class RankingEngine : ISimEngine
{
    private readonly LocalSimEngine _engine = new();

    public List<RankRequest> Requests { get; } = [];

    public Func<CharacterBuild, double>? ScoreOf { get; set; }

    public Func<RankCandidate?, double> MeanOf { get; set; } = c => 1000 + (c?.Id ?? 0);

    public Task<RankResult> RankAsync(RankRequest request, IProgress<RankProgress>? progress = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Requests.Add(request);
        if (ScoreOf is { } score) return ScoredAsync(request, score, progress, ct);
        if (request.Options.Stages is not [var only] || only != ModifierValues.StageFor(request.Options.Measure)) return _engine.RankAsync(request, progress, ct);
        progress?.Report(new RankProgress(1, 1, 1, 2));
        return Task.FromResult(new RankResult(new RankRow(null, MeanOf(null), 1, 100, 1),
            [.. request.Candidates.Select(c => new RankRow(c.Id, MeanOf(c), 1, 100, 1))], [], []));
    }

    private async Task<RankResult> ScoredAsync(RankRequest request, Func<CharacterBuild, double> score, IProgress<RankProgress>? progress, CancellationToken ct)
    {
        progress?.Report(new RankProgress(1, request.Options.Stages.Count, 1, 1));
        progress?.Report(new RankProgress(request.Options.Stages.Count, request.Options.Stages.Count, 1, 1));
        var rows = request.Candidates.Select(c => new RankRow(c.Id, score(c.Change.ApplyTo(request.Base.Build)), 0.01, 100, 1));
        var ranked = (request.Options.Measure == RankMeasure.Ehrps ? rows.OrderBy(r => r.Mean) : rows.OrderByDescending(r => r.Mean)).ToList();
        var results = new List<RankedResult>();
        if (request.Options.FullResults > 0)
        {
            foreach (var candidate in request.Candidates.Prepend(null)) results.Add(new RankedResult(candidate?.Id, await _engine.SimulateAsync(RankSims.ProfileOf(request.Base, candidate), request.Settings.WithOverridesOf(RankSims.ProfileOf(request.Base, candidate).Build), ct: ct)));
        }
        return new RankResult(new RankRow(null, score(request.Base.Build), 0.01, 100, 1), ranked, [], results);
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
