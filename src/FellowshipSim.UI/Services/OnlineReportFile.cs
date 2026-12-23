using System.IO.Compression;
using System.Text.Json;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.UI.Services;

public sealed record OnlineReportFile(int Schema, string EngineVersion, SavedSimSummary Summary, SavedSim Sim)
{
    public const int CurrentSchema = 1;

    public static OnlineReportFile Of(SavedSim sim, string engineVersion)
    {
        var summary = SavedSimSummary.Of(sim);
        var title = summary.Title.Length > OnlineReportLimits.MaxTitleLength ? summary.Title[..OnlineReportLimits.MaxTitleLength] : summary.Title;
        return new OnlineReportFile(CurrentSchema, engineVersion, summary with { Title = title },
            sim.Runs is { Count: > 0 } ? sim with { Result = null! } : sim);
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
            if (JsonSerializer.Deserialize<OnlineReportFile>(json, JsonSerializerOptions.Web) is not { Schema: CurrentSchema, Sim: { } sim }) return null;
            var result = sim.Result ?? sim.Runs?.FirstOrDefault()?.Result;
            return result == null ? null : sim with { Result = result };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
