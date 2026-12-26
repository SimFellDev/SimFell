using FellowshipSim.Core.APL;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Simc;

public sealed record SimcSection(string Name, int FirstLine, int EndLine, int Start, int End, string ActionList, string Character)
{
    internal static IReadOnlyList<SimcSection> Of(string text, string actionList)
    {
        var profiles = SimProfileSections.Read(text).Profiles;
        var lines = actionList.Split('\n');
        var starts = new int[lines.Length + 1];
        for (var n = 0; n < lines.Length; n++) starts[n + 1] = starts[n] + lines[n].Length + 1;
        if (profiles.Count == 0) return [new SimcSection("", 0, lines.Length, 0, text.Length, actionList, "")];

        var sections = new List<SimcSection>();
        for (var i = 0; i < profiles.Count; i++)
        {
            var first = i == 0 ? 0 : profiles[i].Line - 1;
            var end = i + 1 < profiles.Count ? profiles[i + 1].Line - 1 : lines.Length;
            var applying = profiles[i].Lines();
            var inherited = applying.Where(l => l.Kind == SimProfileLineKind.Action).Select(l => l.Line.Number - 1).ToHashSet();
            var actions = lines.Select((line, n) => (n >= first && n < end) || inherited.Contains(n) ? line : Blank(line));
            var character = applying.Where(l => l.Kind is SimProfileLineKind.Hero or SimProfileLineKind.Character).Select(l => l.Line.Text);
            sections.Add(new SimcSection(profiles[i].Name, first, end, starts[first], Math.Min(starts[end], text.Length), string.Join('\n', actions), string.Join('\n', character)));
        }
        return sections;
    }

    public bool HasLine(int line) => line >= FirstLine && line < EndLine;

    public AplExpressionCheck Check(AplVocabulary vocabulary)
    {
        var check = vocabulary.CheckList(ActionList);
        var ownError = check.ErrorStart < Start ? vocabulary.CheckList(Blank(ActionList[..Start]) + ActionList[Start..]) : check;
        return check with { Tokens = [.. check.Tokens.Where(t => t.Start >= Start && t.Start < End)], Error = ownError.Error, ErrorStart = ownError.ErrorStart };
    }

    public CharacterBuild? Build()
    {
        var lines = Character.Split('\n');
        while (true)
        {
            try
            {
                return SimcProfile.Parse(string.Join('\n', lines)).Build;
            }
            catch (SimcLineException exception) when (exception.Problem != SimcProfile.NoHeroProblem)
            {
                lines[exception.Line - 1] = "";
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }

    private static string Blank(string text) => string.Concat(text.Select(c => c is '\n' or '\r' ? c : ' '));
}
