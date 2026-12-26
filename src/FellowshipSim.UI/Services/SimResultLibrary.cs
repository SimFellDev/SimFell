using System.Text.Json;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed class SimResultLibrary(IBlobStore store)
{
    private const string ResultExtension = ".json";

    public const int DefaultKeep = 20;

    public int? Keep { get; init; } = DefaultKeep;

    public async Task SaveAsync(Visitor visitor, SavedSim sim, CancellationToken ct = default)
    {
        await store.WriteAsync(KeyOf(visitor, sim.Id), JsonSerializer.Serialize(sim, JsonSerializerOptions.Web), ct);
        await WriteSummaryAsync(visitor, SavedSimSummary.Of(sim), ct);
        if (Keep is not { } keep) return;
        foreach (var old in (await ListAsync(visitor, ct)).Where(s => !s.Favorite).Skip(keep)) await RemoveAsync(visitor, old.Id, ct);
    }

    public async Task UpdateAsync(Visitor visitor, SavedSimSummary summary, CancellationToken ct = default)
    {
        if (await HasAsync(visitor, summary.Id, ct)) await WriteSummaryAsync(visitor, summary, ct);
    }

    public async Task DeleteAsync(Visitor visitor, string id, CancellationToken ct = default)
    {
        if (await HasAsync(visitor, id, ct)) await RemoveAsync(visitor, id, ct);
    }

    public async Task<SavedSim?> GetAsync(Visitor visitor, string id, CancellationToken ct = default)
    {
        if (!DiskBlobStore.IsSegment(id) || await store.ReadAsync(KeyOf(visitor, id), ct) is not { } json || Parse<SavedSim>(json) is not { } sim)
        {
            return null;
        }
        return await ReadSummaryAsync(visitor, id, ct) is { } summary ? sim with { Title = summary.Title, Favorite = summary.Favorite } : sim;
    }

    public async Task<IReadOnlyList<SavedSimSummary>> ListAsync(Visitor visitor, CancellationToken ct = default)
    {
        var sims = new List<SavedSimSummary>();
        foreach (var key in await store.ListAsync(visitor.Key(DataFolderNames.ResultsFolder), ct))
        {
            if (!key.EndsWith(ResultExtension, StringComparison.Ordinal) || key.EndsWith(DataFolderNames.SummarySuffix, StringComparison.Ordinal)) continue;
            var id = Path.GetFileNameWithoutExtension(key);
            if (await ReadSummaryAsync(visitor, id, ct) is { } summary)
            {
                sims.Add(summary);
            }
            else if (await store.ReadAsync(key, ct) is { } json && Parse<SummarySource>(json) is { Result: { } result } source)
            {
                summary = new SavedSimSummary(source.Id, source.Title, source.Hero, result.MeanDps, source.CreatedAt, source.Favorite,
                    result.MeanExternalHealingRequired, result.MeanDtps, result.MeanHps, result.Deaths?.Deaths, result.Dtps?.Dtps,
                    result.MeanExternalHealingRequired != null ? result.Dtps?.Ehrps : null, source.Ranking?.Kind,
                    result.PartyDeathsAFight, result.HealingDeficit?.PerSecond);
                await WriteSummaryAsync(visitor, summary, ct);
                sims.Add(summary);
            }
        }
        return sims.OrderByDescending(s => s.CreatedAt).ToList();
    }

    private async Task<bool> HasAsync(Visitor visitor, string id, CancellationToken ct) =>
        DiskBlobStore.IsSegment(id) && (await store.ListAsync(visitor.Key(DataFolderNames.ResultsFolder), ct)).Contains(KeyOf(visitor, id));

    private async Task RemoveAsync(Visitor visitor, string id, CancellationToken ct)
    {
        await store.DeleteAsync(KeyOf(visitor, id), ct);
        await store.DeleteAsync(SummaryKeyOf(visitor, id), ct);
    }

    private async Task<SavedSimSummary?> ReadSummaryAsync(Visitor visitor, string id, CancellationToken ct) =>
        await store.ReadAsync(SummaryKeyOf(visitor, id), ct) is { } json ? Parse<SavedSimSummary>(json) : null;

    private Task WriteSummaryAsync(Visitor visitor, SavedSimSummary summary, CancellationToken ct) =>
        store.WriteAsync(SummaryKeyOf(visitor, summary.Id), JsonSerializer.Serialize(summary, JsonSerializerOptions.Web), ct);

    private static string KeyOf(Visitor visitor, string id) => visitor.Key($"{DataFolderNames.ResultsFolder}/{id}{ResultExtension}");

    private static string SummaryKeyOf(Visitor visitor, string id) => visitor.Key($"{DataFolderNames.ResultsFolder}/{id}{DataFolderNames.SummarySuffix}");

    private static T? Parse<T>(string json) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record SummarySource(string Id, string Title, string Hero, DateTime CreatedAt, SourceResult Result, bool Favorite = false,
        SourceRanking? Ranking = null);

    private sealed record SourceRanking(RankingKind Kind);

    private sealed record SourceResult(double MeanDps, double? MeanExternalHealingRequired = null, double? MeanDtps = null, double? MeanHps = null, SourceDeaths? Deaths = null,
        SourceDtps? Dtps = null, SourcePartyDeaths? PartyDeaths = null, SourceDeficit? HealingDeficit = null)
    {
        public double? PartyDeathsAFight => HealingDeficit == null ? null : (Deaths?.Deaths ?? 0) + (PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0);
    }

    private sealed record SourcePartyDeaths(IReadOnlyList<SourceDeaths> Members);

    private sealed record SourceDeficit(double PerSecond);

    private sealed record SourceDtps(double Dtps, double Ehrps);

    private sealed record SourceDeaths(double Deaths);
}
