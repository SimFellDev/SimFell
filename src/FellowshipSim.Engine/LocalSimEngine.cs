using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Engine.Services;
using Superpower;

namespace FellowshipSim.Engine;

public sealed class LocalSimEngine : ISimEngine
{
    private readonly Vocabularies _vocabularies = new();

    public Task<IReadOnlyList<string>> GetHeroesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(Catalog.Heroes.Keys.Order().ToList());

    public Task<AplVocabulary?> GetVocabularyAsync(string hero, CancellationToken ct = default) =>
        Catalog.HasHero(hero) ? Task.Run<AplVocabulary?>(() => _vocabularies.For(hero), ct) : Task.FromResult<AplVocabulary?>(null);

    public Task<AplExpressionCheck?> CheckExpressionAsync(string hero, string text, CancellationToken ct = default) =>
        Catalog.HasHero(hero)
            ? Task.Run<AplExpressionCheck?>(() => _vocabularies.For(hero).Check(text), ct)
            : Task.FromResult<AplExpressionCheck?>(null);

    public Task<AplExpressionCheck?> CheckActionListAsync(string hero, string text, CancellationToken ct = default) =>
        Catalog.HasHero(hero)
            ? Task.Run<AplExpressionCheck?>(() => _vocabularies.For(hero).CheckList(text), ct)
            : Task.FromResult<AplExpressionCheck?>(null);

    public Task<AplDocumentActions> ParseActionListAsync(string text, CancellationToken ct = default)
    {
        try
        {
            return Task.FromResult(new AplDocumentActions(AplDocument.Parse(text)));
        }
        catch (ParseException exception)
        {
            throw new SimEngineException(exception.Message, exception);
        }
    }

    public Task<AplDocumentText> WriteActionListAsync(IReadOnlyList<AplDocumentAction> actions, CancellationToken ct = default)
    {
        return Task.FromResult(AplDocument.Write(actions));
    }

    public async Task<ReviewArtifacts> ReviewAsync(Stream rawFight, int playerId, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var bytes = new MemoryStream(rawFight.CanSeek ? (int)(rawFight.Length - rawFight.Position) : 0);
        await rawFight.CopyToAsync(bytes, ct);
        return await ReviewAsync(bytes.GetBuffer().AsMemory(0, (int)bytes.Length), playerId, progress, ct);
    }

    public async Task<ReviewArtifacts> ReviewAsync(ReadOnlyMemory<byte> rawFight, int playerId, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        try
        {
            return await Task.Run(() => ReplayReview.Run(rawFight, playerId, progress: progress, cancellationToken: ct), ct);
        }
        catch (Exception exception) when (exception is NotSupportedException or ArgumentException)
        {
            throw new SimEngineException(exception.Message, exception);
        }
    }

    public async Task<ImportedProfile> ImportFightAsync(Stream wholeFight, int playerId, SimcProfile profile, SimSettings settings,
        CancellationToken ct = default)
    {
        var bytes = new MemoryStream(wholeFight.CanSeek ? (int)(wholeFight.Length - wholeFight.Position) : 0);
        await wholeFight.CopyToAsync(bytes, ct);
        return await ImportFightAsync(bytes.GetBuffer().AsMemory(0, (int)bytes.Length), playerId, profile, settings, ct);
    }

    public Task<ImportedProfile> ImportFightAsync(ReadOnlyMemory<byte> wholeFight, int playerId, SimcProfile profile, SimSettings settings,
        CancellationToken ct = default) =>
        Task.Run(() => FightImport.Run(wholeFight, playerId, profile, settings), ct);

    public Task<SimResult> SimulateAsync(SimcProfile profile, SimSettings settings, IProgress<SimProgress>? progress = null,
        CancellationToken ct = default) =>
        Task.Run(() => OverriddenSim.Run(settings.Overrides, () =>
        {
            SimChunks.CheckDungeon(settings);
            var simulator = SimChunks.NewSimulator(profile, settings);
            object? error = null;
            var result = simulator.Run(SimTime.FromSeconds(settings.DurationSeconds), settings.Iterations, settings.TargetCount,
                settings.FirstSeed, settings.DegreeOfParallelism, rollTypicalFight: true,
                progress: progress == null ? null : completed => progress.Report(SimChunks.Progress(settings, completed, (double?)error)),
                cancellationToken: ct, fight: settings.FightFor(profile), targetError: settings.TargetError,
                merged: progress == null || settings.TargetError <= 0 ? null : moments => error = moments.MarginPercent);
            progress?.Report(SimChunks.Progress(settings, result.Iterations, (double?)error, done: true));
            return OverriddenSim.Checked(SimResult.From(result) with { Overrides = OverrideCheck.Applied(profile.Build, settings.Overrides) }, settings.Overrides);
        }), ct);

    public async Task<RankResult> RankAsync(RankRequest request, IProgress<RankProgress>? progress = null, CancellationToken ct = default)
    {
        var run = new RankRun(request);
        var sims = new RankSims(request.Base, request.Settings, request.Options);
        await run.RunStagesAsync(request.Settings.DegreeOfParallelism ?? MonteCarloSimulator.DefaultDegreeOfParallelism,
            (_, batch, stop) => Task.Run(() => sims.Run(batch, stop), stop), progress, ct);
        return await run.FinishAsync((profile, fights) => SimulateAsync(profile, request.Settings.WithOverridesOf(profile.Build), fights, ct), progress);
    }

    public Task<AplFightTrace> TraceFightAsync(SimcProfile profile, SimSettings settings, CancellationToken ct = default) =>
        Task.Run(() => OverriddenSim.Run(settings.Overrides, () =>
        {
            SimChunks.CheckDungeon(settings);
            return SimChunks.NewSimulator(profile, settings).TraceFight(0, SimTime.FromSeconds(settings.DurationSeconds), settings.TargetCount,
                settings.FirstSeed, settings.FightFor(profile));
        }), ct);
}
