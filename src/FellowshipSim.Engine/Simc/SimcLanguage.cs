using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Editing;
using FellowshipSim.Engine.Services;

namespace FellowshipSim.Engine.Simc;

public sealed class SimcLanguage
{
    private readonly Vocabularies _vocabularies = new();

    public SimcCheck? Check(string? path, string text) => Safely(() =>
    {
        var file = SimcFile.Of(path, text);
        var actionList = file.Hero is { } hero ? _vocabularies.For(hero).CheckList(file.ActionList) : null;
        var tokens = SimcProfileTokens.Of(file, text, comments: actionList == null);
        if (actionList != null) tokens.AddRange(actionList.Tokens);
        return new SimcCheck(tokens, actionList, SimProfile.Problems(file.Profile));
    });

    public CompletionList? Complete(string? path, string text, int offset, bool always) => Safely(() =>
    {
        var file = SimcFile.Of(path, text);
        var onProfileLine = file.ProfileLines.Contains(text.AsSpan(0, Math.Clamp(offset, 0, text.Length)).Count('\n'));
        var actions = file.Hero is { } hero && !onProfileLine ? ListEdits.Open(_vocabularies.For(hero), file.ActionList, offset, always) : null;
        return SimcProfileEdits.Open(file, text, offset, always, actions);
    });

    public static SimcCheck? CheckLines(string text, IReadOnlyCollection<string> keys) => Safely(() =>
    {
        var file = SimcFile.Of(null, text);
        var problems = SimProfile.Problems(text).ToList();
        var lines = text.Split('\n');
        for (var n = 0; n < lines.Length; n++)
        {
            if (!file.ProfileLines.Contains(n)) continue;
            var key = SimProfile.KeyOf(lines[n].Trim());
            if (!keys.Contains(key) && problems.All(p => p.Line != n + 1)) problems.Add(new SimProfileProblem(n + 1, $"{key} is not a line of this card: its lines are {string.Join(", ", keys)}"));
        }
        return new SimcCheck(SimcProfileTokens.Of(file, text, comments: true), null, [.. problems.OrderBy(p => p.Line ?? 0)]);
    });

    public static CompletionList? CompleteLines(string text, int offset, bool always, IReadOnlyCollection<string> keys) => Safely(() =>
        SimcProfileEdits.Open(SimcFile.Of(null, text), text, offset, always, null, keys));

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
