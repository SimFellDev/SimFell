using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using FellowshipSim.Engine;
using FellowshipSim.Logs;

namespace FellowshipSim.Web;

public sealed record ReviewReply(ReviewArtifacts? Review, string? Error)
{
    private const int LengthPrefixBytes = 4;

    private sealed record Head(ReviewSummary? Summary, string? Error);

    public byte[] ToBytes()
    {
        var head = JsonSerializer.SerializeToUtf8Bytes(new Head(Review?.Summary, Error), SimChunks.Json);
        var script = Review?.ScriptJson ?? [];
        string[] texts = Review is { } review ? [review.Html, review.SummaryText, review.HitsCsv, review.FindingsJson] : [];
        var bytes = new byte[LengthPrefixBytes + head.Length + (Review is null ? 0 : LengthPrefixBytes + script.Length) + texts.Sum(t => LengthPrefixBytes + Encoding.UTF8.GetByteCount(t))];
        var rest = bytes.AsSpan();
        BinaryPrimitives.WriteInt32LittleEndian(rest, head.Length);
        head.CopyTo(rest[LengthPrefixBytes..]);
        rest = rest[(LengthPrefixBytes + head.Length)..];
        if (Review is not null)
        {
            BinaryPrimitives.WriteInt32LittleEndian(rest, script.Length);
            script.CopyTo(rest[LengthPrefixBytes..]);
            rest = rest[(LengthPrefixBytes + script.Length)..];
        }
        foreach (var text in texts)
        {
            var length = Encoding.UTF8.GetBytes(text, rest[LengthPrefixBytes..]);
            BinaryPrimitives.WriteInt32LittleEndian(rest, length);
            rest = rest[(LengthPrefixBytes + length)..];
        }
        return bytes;
    }

    public static ReviewReply FromBytes(ReadOnlySpan<byte> bytes)
    {
        var head = JsonSerializer.Deserialize<Head>(Next(ref bytes), SimChunks.Json)!;
        if (head.Summary is not { } summary) return new ReviewReply(null, head.Error);
        var scriptJson = Next(ref bytes).ToArray();
        var html = Encoding.UTF8.GetString(Next(ref bytes));
        var summaryText = Encoding.UTF8.GetString(Next(ref bytes));
        var hitsCsv = Encoding.UTF8.GetString(Next(ref bytes));
        var findingsJson = Encoding.UTF8.GetString(Next(ref bytes));
        return new ReviewReply(new ReviewArtifacts(summary, scriptJson, html, summaryText, hitsCsv, findingsJson), head.Error);
    }

    private static ReadOnlySpan<byte> Next(ref ReadOnlySpan<byte> bytes)
    {
        var length = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        var part = bytes.Slice(LengthPrefixBytes, length);
        bytes = bytes[(LengthPrefixBytes + length)..];
        return part;
    }
}
