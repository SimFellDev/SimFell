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
        for (int n = 0, lineStart = 0; n < lines.Length; lineStart += lines[n].Length + 1, n++)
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

        var eq = line.IndexOf('=');
        if (eq <= start) return;
        var key = line[start..eq].TrimEnd().TrimEnd('+').TrimEnd();
        var keyEnd = start + key.Length;
        Add(start, keyEnd, SimcProfile.HeroOf(key) != null || key.StartsWith(DungeonProfile.PullPrefix, StringComparison.Ordinal) ? AplTokenKind.List : AplTokenKind.Keyword);
        Add(keyEnd, eq + 1, AplTokenKind.Operator);
        if (key == SimcProfile.SourceKey)
        {
            var end = line.TrimEnd().Length;
            if (end > eq + 1) Add(eq + 1 + (line.Length - eq - 1 - line[(eq + 1)..].TrimStart().Length), end, AplTokenKind.Named);
            return;
        }

        for (var i = eq + 1; i < line.Length;)
        {
            var character = line[i];
            if (char.IsWhiteSpace(character))
            {
                i++;
            }
            else if (character == '"')
            {
                var close = line.IndexOf('"', i + 1);
                var end = close < 0 ? line.Length : close + 1;
                Add(i, end, AplTokenKind.Named);
                i = end;
            }
            else if (Punctuation.Contains(character))
            {
                Add(i, i + 1, AplTokenKind.Operator);
                i++;
            }
            else
            {
                var end = i;
                while (end < line.Length && !char.IsWhiteSpace(line[end]) && line[end] != '"' && !Punctuation.Contains(line[end])) end++;
                Add(i, end, KindOf(line[i..end], end < line.Length && line[end] == '='));
                i = end;
            }
        }
    }

    private static AplTokenKind KindOf(string word, bool beforeEquals) =>
        beforeEquals || word is SimcProfile.TrueText or SimcProfile.FalseText || word.StartsWith(DungeonProfile.BossPrefix, StringComparison.Ordinal) ? AplTokenKind.Keyword
        : double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? AplTokenKind.Number
        : AplTokenKind.Named;
}
