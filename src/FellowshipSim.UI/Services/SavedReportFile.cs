using System.IO.Compression;
using System.Text.Json;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.UI.Services;

public sealed record SavedReportFile(int Schema, string EngineVersion, SavedSimSummary Summary, SavedSim Sim)
{
    public const int CurrentSchema = 1;

    public static SavedReportFile Of(SavedSim sim, string engineVersion)
    {
        var summary = SavedSimSummary.Of(sim);
        var title = summary.Title.Length > SavedReportLimits.MaxTitleLength ? summary.Title[..SavedReportLimits.MaxTitleLength] : summary.Title;
        return new SavedReportFile(CurrentSchema, engineVersion, summary with { Title = title },
            sim.Ranking != null || sim.Runs is { Count: > 0 } ? sim with { Result = null! } : sim);
    }

    public static byte[] GzipWithinLimit(SavedSim sim, string engineVersion, int maxBytes = SavedReportLimits.MaxReportBytes)
    {
        var bytes = Of(sim, engineVersion).ToGzip();
        for (var full = (sim.Ranking?.Result.Results.Count ?? 0) - 1; full > 0 && bytes.Length > maxBytes; full--)
        {
            bytes = Of(sim with { Ranking = sim.Ranking!.WithFullResults(full - 1) }, engineVersion).ToGzip();
        }
        return bytes;
    }

    public byte[] ToGzip()
    {
        using var bytes = new MemoryStream();
        using (var gzip = new GZipStream(bytes, CompressionLevel.Optimal)) JsonSerializer.Serialize(gzip, this, JsonSerializerOptions.Web);
        return bytes.ToArray();
    }

    public static SavedSim? Read(string json)
    {
        try
        {
            if (JsonSerializer.Deserialize<SavedReportFile>(json, JsonSerializerOptions.Web) is not { Schema: CurrentSchema, Sim: { } sim }) return null;
            var result = sim.Result ?? sim.Runs?.FirstOrDefault()?.Result ?? sim.Ranking?.Result.Results.FirstOrDefault()?.Result;
            return result == null ? null : sim with { Result = result };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
