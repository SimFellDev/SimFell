using System.Globalization;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Simc;

public static class SimcProfileTokens
{
    private const string Punctuation = "=/,:%";

    public static List<AplTokenSpan> Of(SimcFile file, string text, IReadOnlyList<SimProfileProblem> problems, bool comments)
    {
        var tokens = new List<AplTokenSpan>();
        var lines = text.Split('\n');
        var lineStart = 0;
        for (var n = 0; n < lines.Length; lineStart += lines[n].Length + 1, n++)
        {
            var line = lines[n].TrimEnd('\r');
            var start = line.Length - line.TrimStart().Length;
            if (comments && start < line.Length && line[start] == '#') tokens.Add(new AplTokenSpan(lineStart + start, line.Length - start, AplTokenKind.Comment));
            if (!file.ProfileLines.Contains(n)) continue;
            var first = tokens.Count;
            if (EngineOverrideLine.IsKey(line[start..])) AddOverride(tokens, line, lineStart, start);
            else if (!SimProfile.IsCopyLine(line) || CopyLine.PlacesOf(line) is not { } places) AddLine(tokens, line, lineStart, start);
            else AddCopy(tokens, line, lineStart, start, places);
            foreach (var place in problems.Where(p => p.Line == n + 1).Select(p => p.At).OfType<LinePlace>().Select(at => at.After(lineStart)))
            {
                for (var i = first; i < tokens.Count; i++)
                {
                    if (tokens[i].Kind != AplTokenKind.Operator && place.Contains(tokens[i].Start)) tokens[i] = tokens[i] with { Kind = AplTokenKind.Unknown };
                }
            }
        }
        return tokens;
    }

    private static void AddOverride(List<AplTokenSpan> tokens, string line, int lineStart, int start)
    {
        void Add(int from, int to, AplTokenKind kind)
        {
            if (to > from) tokens.Add(new AplTokenSpan(lineStart + from, to - from, kind));
        }

        var written = line[start..];
        var key = EngineOverrideLine.PlaceOf(written, OverridePart.Key);
        var position = start;
        foreach (var (index, part) in written[..key.Length].Split(EngineOverrideLine.Separator).Index())
        {
            if (index > 0) Add(position - 1, position, AplTokenKind.Operator);
            Add(position, position + part.Length, index == (int)OverridePart.Record ? AplTokenKind.Named : AplTokenKind.Keyword);
            position += part.Length + 1;
        }
        if (!written.Contains('=')) return;
        Add(start + key.Length, line.IndexOf('=') + 1, AplTokenKind.Operator);
        var number = EngineOverrideLine.PlaceOf(written, OverridePart.Number).After(start);
        Add(number.Start, number.Start + number.Length, AplTokenKind.Number);
    }

    private static void AddCopy(List<AplTokenSpan> tokens, string line, int lineStart, int start, CopyLinePlaces places)
    {
        void Add(int from, int to, AplTokenKind kind) => tokens.Add(new AplTokenSpan(lineStart + from, to - from, kind));

        var keyEnd = start + SimProfile.Copy.Length;
        Add(start, keyEnd, AplTokenKind.Keyword);
        Add(keyEnd, line.IndexOf('=') + 1, AplTokenKind.Operator);
        var nameEnd = places.Name.Start + places.Name.Length;
        Add(places.Name.Start, nameEnd, AplTokenKind.Named);
        if (places.Source is not { } source) return;
        var commaAt = line.IndexOf(',', nameEnd);
        Add(commaAt, commaAt + 1, AplTokenKind.Operator);
        Add(source.Start, source.Start + source.Length, AplTokenKind.Named);
    }

    private static void AddLine(List<AplTokenSpan> tokens, string line, int lineStart, int start)
    {
        void Add(int from, int to, AplTokenKind kind) => tokens.Add(new AplTokenSpan(lineStart + from, to - from, kind));

        var assignAt = line.IndexOf('=');
        if (assignAt <= start) return;
        var key = line[start..assignAt].TrimEnd().TrimEnd('+').TrimEnd();
        var keyEnd = start + key.Length;
        Add(start, keyEnd, SimcProfile.HeroOf(key) != null || key.StartsWith(DungeonProfile.PullPrefix, StringComparison.Ordinal) ? AplTokenKind.List : AplTokenKind.Keyword);
        Add(keyEnd, assignAt + 1, AplTokenKind.Operator);
        if (key == SimcProfile.SourceKey)
        {
            var end = line.TrimEnd().Length;
            if (end > assignAt + 1) Add(assignAt + 1 + (line.Length - assignAt - 1 - line[(assignAt + 1)..].TrimStart().Length), end, AplTokenKind.Named);
            return;
        }

        for (var position = assignAt + 1; position < line.Length;)
        {
            var character = line[position];
            if (char.IsWhiteSpace(character))
            {
                position++;
            }
            else if (character == '"')
            {
                var close = line.IndexOf('"', position + 1);
                var end = close < 0 ? line.Length : close + 1;
                Add(position, end, AplTokenKind.Named);
                position = end;
            }
            else if (Punctuation.Contains(character))
            {
                Add(position, position + 1, AplTokenKind.Operator);
                position++;
            }
            else
            {
                var end = position;
                while (end < line.Length && !char.IsWhiteSpace(line[end]) && line[end] != '"' && !Punctuation.Contains(line[end])) end++;
                Add(position, end, KindOf(line[position..end], end < line.Length && line[end] == '='));
                position = end;
            }
        }
    }

    private static AplTokenKind KindOf(string word, bool beforeEquals) =>
        beforeEquals || word is SimcProfile.TrueText or SimcProfile.FalseText || word.StartsWith(DungeonProfile.BossPrefix, StringComparison.Ordinal) ? AplTokenKind.Keyword
        : double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? AplTokenKind.Number
        : AplTokenKind.Named;
}
