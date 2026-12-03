using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using FellowshipSim.Engine;
using FellowshipSim.Logs;

namespace FellowshipSim.Web;

public sealed record ReviewReply(ReviewArtifacts? Review, string? Error)
{
    private sealed record Head(ReviewSummary? Summary, string? Error);

    public byte[] ToBytes()
    {
        byte[] head = JsonSerializer.SerializeToUtf8Bytes(new Head(Review?.Summary, Error), SimChunks.Json);
        byte[] script = Review?.ScriptJson ?? [];
        string[] texts = Review is { } r ? [r.Html, r.SummaryText, r.HitsCsv, r.FindingsJson] : [];
        var bytes = new byte[4 + head.Length + (Review is null ? 0 : 4 + script.Length) + texts.Sum(t => 4 + Encoding.UTF8.GetByteCount(t))];
        var rest = bytes.AsSpan();
        BinaryPrimitives.WriteInt32LittleEndian(rest, head.Length);
        head.CopyTo(rest[4..]);
        rest = rest[(4 + head.Length)..];
        if (Review is not null)
        {
            BinaryPrimitives.WriteInt32LittleEndian(rest, script.Length);
            script.CopyTo(rest[4..]);
            rest = rest[(4 + script.Length)..];
        }
        foreach (string text in texts)
        {
            int length = Encoding.UTF8.GetBytes(text, rest[4..]);
            BinaryPrimitives.WriteInt32LittleEndian(rest, length);
            rest = rest[(4 + length)..];
        }
        return bytes;
    }

    public static ReviewReply FromBytes(ReadOnlySpan<byte> bytes)
    {
        var head = JsonSerializer.Deserialize<Head>(Next(ref bytes), SimChunks.Json)!;
        if (head.Summary is not { } summary) return new ReviewReply(null, head.Error);
        byte[] scriptJson = Next(ref bytes).ToArray();
        string html = Encoding.UTF8.GetString(Next(ref bytes));
        string summaryText = Encoding.UTF8.GetString(Next(ref bytes)), hitsCsv = Encoding.UTF8.GetString(Next(ref bytes)),
            findingsJson = Encoding.UTF8.GetString(Next(ref bytes));
        return new ReviewReply(new ReviewArtifacts(summary, scriptJson, html, summaryText, hitsCsv, findingsJson), head.Error);
    }

    private static ReadOnlySpan<byte> Next(ref ReadOnlySpan<byte> bytes)
    {
        int length = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        var part = bytes.Slice(4, length);
        bytes = bytes[(4 + length)..];
        return part;
    }
}
