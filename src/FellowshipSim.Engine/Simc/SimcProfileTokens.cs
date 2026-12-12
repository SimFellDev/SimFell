using System.Globalization;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Simc;

public static class SimcProfileTokens
{
    private const string Punctuation = "=/,:%";

    public static List<AplTokenSpan> Of(SimcFile file, string text, bool comments)
    {
        var tokens = new List<AplTokenSpan>();
        var lines = text.Split('\n');
        var lineStart = 0;
        for (var n = 0; n < lines.Length; lineStart += lines[n].Length + 1, n++)
        {
            var line = lines[n].TrimEnd('\r');
            var start = line.Length - line.TrimStart().Length;
            if (comments && start < line.Length && line[start] == '#') tokens.Add(new AplTokenSpan(lineStart + start, line.Length - start, AplTokenKind.Comment));
            if (file.ProfileLines.Contains(n)) AddLine(tokens, line, lineStart, start);
        }
        return tokens;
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
