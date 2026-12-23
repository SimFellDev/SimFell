using System.IO.Compression;
using System.Net;
using System.Text.Json;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.ReportsService;

public sealed record UploadedReport(byte[] Gzip, string Title, JsonElement Summary)
{
    public const int MaxJsonBytes = 32 * 1024 * 1024;

    private const int MaxSummaryLength = 4096;

    private const int BufferBytes = 81920;

    private const string SchemaName = "schema";

    private const string EngineVersionName = "engineVersion";

    private const string SummaryName = "summary";

    private const string SimName = "sim";

    private const string TitleName = "title";

    public static UploadedReport Read(byte[] gzip)
    {
        if (gzip.Length > OnlineReportLimits.MaxReportBytes) throw TooLarge();
        try
        {
            using var json = JsonDocument.Parse(Unzip(gzip));
            return Of(gzip, json.RootElement) ?? throw new RequestException(HttpStatusCode.BadRequest, "The report needs a schema, engineVersion, summary and sim.");
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            throw new RequestException(HttpStatusCode.BadRequest, "The report is not gzipped JSON.");
        }
    }

    public static bool IsTitle(string? title) => !string.IsNullOrWhiteSpace(title) && title.Length <= OnlineReportLimits.MaxTitleLength;

    private static UploadedReport? Of(byte[] gzip, JsonElement report)
    {
        if (report.ValueKind != JsonValueKind.Object
            || !report.TryGetProperty(SchemaName, out var schema) || schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out _)
            || !report.TryGetProperty(EngineVersionName, out var version) || version.ValueKind != JsonValueKind.String
            || !report.TryGetProperty(SimName, out var sim) || sim.ValueKind != JsonValueKind.Object
            || !report.TryGetProperty(SummaryName, out var summary) || summary.ValueKind != JsonValueKind.Object
            || !summary.TryGetProperty(TitleName, out var title) || title.ValueKind != JsonValueKind.String
            || !IsTitle(title.GetString()) || summary.GetRawText().Length > MaxSummaryLength)
        {
            return null;
        }
        return new UploadedReport(gzip, title.GetString()!, summary.Clone());
    }

    private static ReadOnlyMemory<byte> Unzip(byte[] gzip)
    {
        using var source = new GZipStream(new MemoryStream(gzip), CompressionMode.Decompress);
        using var json = new MemoryStream();
        var buffer = new byte[BufferBytes];
        while (source.Read(buffer) is var count and > 0)
        {
            if (json.Length + count > MaxJsonBytes) throw TooLarge();
            json.Write(buffer, 0, count);
        }
        return json.GetBuffer().AsMemory(0, (int)json.Length);
    }

    private static RequestException TooLarge() => new(HttpStatusCode.RequestEntityTooLarge, "This report is too large to save.");
}
