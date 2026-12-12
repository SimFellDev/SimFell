using System.Text.Json;
using System.Text.RegularExpressions;

namespace FellowshipSim.Logs;

public sealed record ReviewSummary(
    string Id,
    string ReportCode,
    int FightId,
    string FightName,
    DateTime? FightDate,
    int PlayerId,
    string PlayerName,
    string Hero,
    int PassedSteps,
    int TotalSteps,
    int MatchedHits,
    int LogHits,
    double EngineDamage,
    double LogDamage,
    int ForcedCasts,
    DateTime CreatedAt)
{
    public string HtmlFile => $"{Id}.html";

    public FreeDiceSummary? FreeDice { get; init; }
}

public sealed record FreeDiceSummary(
    int Runs, double LogDamage, double EngineMean, double Engine5, double Engine95, double LogPercentile, DateTime CreatedAt);

public sealed record ReviewArtifacts(ReviewSummary Summary, byte[] ScriptJson, string Html, string SummaryText, string HitsCsv, string FindingsJson);

public sealed partial class ReplayLibrary
{
    private const int ReportCodeGroup = 1;

    private const int FightIdGroup = 2;

    private const int PlayerIdGroup = 3;

    public const string FightsFolder = "fights";

    public const string ScriptsFolder = "scripts";

    public const string ReviewsFolder = "reviews";

    public const string RawFightSuffix = ".raw.json";

    public const string SummarySuffix = ".summary.json";

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public ReplayLibrary(string dataDirectory)
    {
        DataDirectory = Path.GetFullPath(dataDirectory);
        Directory.CreateDirectory(FightsDirectory);
        Directory.CreateDirectory(ScriptsDirectory);
        Directory.CreateDirectory(ReviewsDirectory);
    }

    public string DataDirectory { get; }
    public string FightsDirectory => Path.Combine(DataDirectory, FightsFolder);
    public string ScriptsDirectory => Path.Combine(DataDirectory, ScriptsFolder);
    public string ReviewsDirectory => Path.Combine(DataDirectory, ReviewsFolder);

    public static string ReviewId(string reportCode, int fightId, int playerId) => $"{reportCode}_fight{fightId}_p{playerId}";

    private string RawFightPath(string reportCode, int fightId, int playerId) =>
        Path.Combine(FightsDirectory, $"{ReviewId(reportCode, fightId, playerId)}{RawFightSuffix}");

    public bool HasRawFight(string reportCode, int fightId, int playerId) => File.Exists(RawFightPath(reportCode, fightId, playerId));

    public async Task<JsonDocument> GetRawFightDocumentAsync(FellowshipLogsClient? client, string reportCode, int fightId,
        int playerId, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var path = await GetRawFightFileAsync(client, reportCode, fightId, playerId, progress, ct);
        return JsonDocument.Parse(await File.ReadAllBytesAsync(path, ct));
    }

    public async Task<byte[]> GetRawFightBytesAsync(FellowshipLogsClient? client, string reportCode, int fightId, int playerId,
        IProgress<string>? progress = null, CancellationToken ct = default) =>
        await File.ReadAllBytesAsync(await GetRawFightFileAsync(client, reportCode, fightId, playerId, progress, ct), ct);

    public async Task<string> GetRawFightFileAsync(FellowshipLogsClient? client, string reportCode, int fightId, int playerId,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var path = RawFightPath(reportCode, fightId, playerId);
        await _oneDownloadAtATime.WaitAsync(ct);
        try
        {
            if (File.Exists(path))
            {
                progress?.Report("Using the downloaded fight");
                return path;
            }
            if (client == null) throw new FellowshipLogsException("Sign in with FellowshipLogs to download fights.");
            progress?.Report("Downloading the fight from FellowshipLogs");
            var part = path + ".part";
            try
            {
                await using (var file = File.Create(part))
                {
                    await client.DownloadFightAsync(reportCode, fightId, playerId, file, progress, ct);
                }
                File.Move(part, path, overwrite: true);
            }
            finally
            {
                File.Delete(part);
            }
            return path;
        }
        finally
        {
            _oneDownloadAtATime.Release();
        }
    }

    private readonly SemaphoreSlim _oneDownloadAtATime = new(1, 1);

    public static string PartyFightId(string reportCode, int fightId) => $"{reportCode}_fight{fightId}";

    private string PartyFightPath(string reportCode, int fightId) =>
        Path.Combine(FightsDirectory, $"{PartyFightId(reportCode, fightId)}{RawFightSuffix}");

    public bool HasPartyFight(string reportCode, int fightId) => File.Exists(PartyFightPath(reportCode, fightId));

    public async Task<string> GetPartyFightFileAsync(FellowshipLogsClient? client, string reportCode, int fightId,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var path = PartyFightPath(reportCode, fightId);
        await _oneDownloadAtATime.WaitAsync(ct);
        try
        {
            if (File.Exists(path))
            {
                progress?.Report("Using the downloaded fight");
                return path;
            }
            if (client == null) throw new FellowshipLogsException("Sign in with FellowshipLogs to download fights.");
            progress?.Report("Downloading the fight's party from FellowshipLogs");
            var part = path + ".part";
            try
            {
                await using (var file = File.Create(part))
                {
                    await client.DownloadFightAsync(reportCode, fightId, file, progress, ct);
                }
                File.Move(part, path, overwrite: true);
            }
            finally
            {
                File.Delete(part);
            }
            return path;
        }
        finally
        {
            _oneDownloadAtATime.Release();
        }
    }

    public void Save(ReviewArtifacts review)
    {
        var id = review.Summary.Id;
        File.WriteAllBytes(Path.Combine(ScriptsDirectory, $"{id}.replay.json"), review.ScriptJson);
        File.WriteAllText(Path.Combine(ReviewsDirectory, review.Summary.HtmlFile), review.Html);
        File.WriteAllText(Path.Combine(ReviewsDirectory, $"{id}{SummarySuffix}"), JsonSerializer.Serialize(review.Summary, Indented));

        File.WriteAllText(Path.Combine(ReviewsDirectory, $"{id}.summary.txt"), review.SummaryText);
        File.WriteAllText(Path.Combine(ReviewsDirectory, $"{id}.hits.csv"), review.HitsCsv);
        File.WriteAllText(Path.Combine(ReviewsDirectory, $"{id}.findings.json"), review.FindingsJson);
    }

    public IReadOnlyList<ReviewSummary> ListReviews() =>
        Directory.GetFiles(ReviewsDirectory, $"*{SummarySuffix}")
            .Select(f => JsonSerializer.Deserialize<ReviewSummary>(File.ReadAllText(f)))
            .Where(s => s != null && File.Exists(Path.Combine(ReviewsDirectory, s.HtmlFile)))
            .Select(s => s! with { FreeDice = LoadFreeDice(s.Id) })
            .OrderByDescending(s => s!.CreatedAt)
            .ToList()!;

    public ReviewSummary? GetReview(string id)
    {
        var path = Path.Combine(ReviewsDirectory, $"{Path.GetFileName(id)}{SummarySuffix}");
        if (!File.Exists(path) || JsonSerializer.Deserialize<ReviewSummary>(File.ReadAllText(path)) is not { } summary) return null;
        return File.Exists(Path.Combine(ReviewsDirectory, summary.HtmlFile)) ? summary with { FreeDice = LoadFreeDice(summary.Id) } : null;
    }

    private FreeDiceSummary? LoadFreeDice(string id)
    {
        var path = Path.Combine(ReviewsDirectory, $"{id}.freedice.json");
        return File.Exists(path) ? JsonSerializer.Deserialize<FreeDiceSummary>(File.ReadAllText(path)) : null;
    }

    public IReadOnlyList<DownloadedFight> ListDownloadedFights() =>
        Directory.GetFiles(FightsDirectory, $"*{RawFightSuffix}")
            .Select(f => RawFightName().Match(Path.GetFileName(f)))
            .Where(m => m.Success)
            .Select(m => new DownloadedFight(m.Groups[ReportCodeGroup].Value, int.Parse(m.Groups[FightIdGroup].Value), int.Parse(m.Groups[PlayerIdGroup].Value)))
            .ToList();

    [GeneratedRegex(@"^(.+)_fight(\d+)_p(\d+)\.raw\.json$")]
    private static partial Regex RawFightName();
}
