using System.Net;
using System.Text;
using FellowshipSim.Core.APL;

namespace FellowshipSim.UI.Apl;

public sealed record HighlightSegment(string Text, AplTokenKind? Kind = null, bool Error = false)
{
    public static string? ClassOf(AplTokenKind? kind, bool error)
    {
        var kindClass = kind is { } named ? $"tok-{named.ToString().ToLowerInvariant()}" : null;
        return error ? (kindClass == null ? "tok-error" : $"{kindClass} tok-error") : kindClass;
    }

    public static string Html(string text, AplExpressionCheck? check)
    {
        var html = new StringBuilder(text.Length * 2);
        foreach (var segment in Of(text, check))
        {
            var encoded = WebUtility.HtmlEncode(segment.Text);
            if (ClassOf(segment.Kind, segment.Error) is { } classes) html.Append("<span class=\"").Append(classes).Append("\">").Append(encoded).Append("</span>");
            else html.Append(encoded);
        }
        return html.ToString();
    }

    public static IReadOnlyList<HighlightSegment> Of(string text, AplExpressionCheck? check)
    {
        var parts = new List<HighlightSegment>();
        var errorAt = check?.ErrorStart;
        var at = 0;
        void Plain(int end)
        {
            end = Math.Min(end, text.Length);
            if (end <= at) return;
            if (errorAt is { } errorStart && errorStart >= at && errorStart < end)
            {
                if (errorStart > at) parts.Add(new HighlightSegment(text[at..errorStart]));
                parts.Add(new HighlightSegment(text[errorStart].ToString(), Error: true));
                at = errorStart + 1;
            }
            if (end > at) parts.Add(new HighlightSegment(text[at..end]));
            at = Math.Max(at, end);
        }
        foreach (var token in check?.Tokens ?? [])
        {
            Plain(token.Start);
            var end = Math.Min(token.Start + token.Length, text.Length);
            var error = errorAt is { } errorStart && errorStart >= token.Start && errorStart < token.Start + token.Length;
            parts.Add(new HighlightSegment(token.Start < end ? text[token.Start..end] : "", token.Kind, error));
            at = token.Start + token.Length;
        }
        Plain(text.Length);
        if (errorAt is { } last && last >= text.Length) parts.Add(new HighlightSegment(" ", Error: true));
        return parts;
    }
}
