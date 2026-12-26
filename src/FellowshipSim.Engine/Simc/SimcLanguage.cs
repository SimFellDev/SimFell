using FellowshipSim.Core.APL.Editing;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Services;

namespace FellowshipSim.Engine.Simc;

public sealed class SimcLanguage
{
    private readonly Vocabularies _vocabularies = new();

    public SimcCheck? Check(string? path, string text) => Safely(() =>
    {
        var file = SimcFile.Of(path, text);
        var problems = SimProfileFile.Problems(file.Profile);
        var actionLists = file.Hero is { } hero ? file.Sections.Select(s => s.Check(_vocabularies.For(hero))).ToList() : [];
        var tokens = SimcProfileTokens.Of(file, text, problems, comments: file.Hero == null);
        return new SimcCheck([.. tokens, .. actionLists.SelectMany(l => l.Tokens)], actionLists, problems);
    });

    public CompletionList? Complete(string? path, string text, int offset, bool always) => Safely(() =>
    {
        var file = SimcFile.Of(path, text);
        var line = text.AsSpan(0, Math.Clamp(offset, 0, text.Length)).Count('\n');
        var actions = file.Hero is { } hero && !file.ProfileLines.Contains(line)
            ? ListEdits.Open(_vocabularies.For(hero), file.SectionAt(line).ActionList, offset, always)
            : null;
        return SimcProfileEdits.Open(file, text, offset, always, actions);
    });

    public static SimcCheck? CheckLines(string text, IReadOnlyCollection<string> keys, IReadOnlyList<CharacterBuild>? builds = null) => Safely(() =>
    {
        var file = SimcFile.Of(null, text);
        var problems = LineProblems(text, builds is [var first, ..] ? first : null);
        foreach (var build in (builds ?? []).Skip(1))
        {
            if (problems.Count == 0) break;
            var ofBuild = LineProblems(text, build);
            problems.RemoveAll(p => ofBuild.All(other => other.Line != p.Line));
        }
        var lines = text.Split('\n');
        for (var n = 0; n < lines.Length; n++)
        {
            if (!file.ProfileLines.Contains(n)) continue;
            var key = SimProfile.SettingKeyOf(lines[n]);
            if (!keys.Contains(key) && problems.All(p => p.Line != n + 1)) problems.Add(new SimProfileProblem(n + 1, $"{key} is not a line of this card: its lines are {string.Join(", ", keys)}"));
        }
        return new SimcCheck(SimcProfileTokens.Of(file, text, problems, comments: true), [], [.. problems.OrderBy(p => p.Line ?? 0)]);
    });

    public static CompletionList? CompleteLines(string text, int offset, bool always, IReadOnlyCollection<string> keys, CharacterBuild? build = null) => Safely(() =>
        SimcProfileEdits.Open(SimcFile.Of(null, text), text, offset, always, null, keys, build));

    private static List<SimProfileProblem> LineProblems(string text, CharacterBuild? build)
    {
        var character = build == null ? "" : new SimcProfile(build, "").Format();
        var above = character.Count(c => c == '\n');
        return SimProfile.Problems(character + text).Select(p => p with { Line = p.Line - above }).Where(p => p.Line is null or > 0).ToList();
    }

    private static T? Safely<T>(Func<T?> work) where T : class
    {
        try
        {
            return work();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return null;
        }
    }
}
