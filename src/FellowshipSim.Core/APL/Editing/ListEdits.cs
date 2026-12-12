using System.Text.RegularExpressions;

namespace FellowshipSim.Core.APL.Editing;

public static partial class ListEdits
{
    private const int ArgumentValueGroup = 2;

    [GeneratedRegex(@"^\s*[A-Za-z0-9_.]*\z")]
    private static partial Regex Prefix();

    [GeneratedRegex(@"^\s*[A-Za-z0-9_.]+\s*\+?=\s*/?\s*([A-Za-z0-9_]*)\z")]
    private static partial Regex ActionName();

    [GeneratedRegex(@"^\s*[A-Za-z0-9_.]+\s*\+?=\s*/?\s*([A-Za-z0-9_]+)")]
    private static partial Regex ActionOf();

    [GeneratedRegex(@"^\s*([A-Za-z0-9_]*)\z")]
    private static partial Regex Key();

    [GeneratedRegex(@"^\s*([A-Za-z0-9_]+)\s*=(.*)\z", RegexOptions.Singleline)]
    private static partial Regex Argument();

    private static readonly Regex ListLine = new(
        $@"^\s*{Regex.Escape(AplActionLine.ListPrefix)}\.([A-Za-z0-9_]+)\s*\+?=", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly Regex VariableLine = new(
        $@"\b{Regex.Escape(AplVariable.ActionName)}\s*,(?:[^\n]*?,)?\s*{Regex.Escape(AplVariable.NameKey)}\s*=\s*([A-Za-z0-9_]+)",
        RegexOptions.CultureInvariant);

    public static CompletionList? Open(AplVocabulary vocabulary, string text, int at, bool always)
    {
        at = Math.Min(at, text.Length);
        var lineStart = at == 0 ? 0 : text.LastIndexOf('\n', at - 1) + 1;
        var before = text[lineStart..at];
        if (before.TrimStart().StartsWith('#')) return null;

        var lineEnd = text.IndexOf('\n', at) is var end and >= 0 ? end : text.Length;
        var items = Items(vocabulary, () => text[..lineStart] + text[lineEnd..], before, always);
        if (items == null || items.Count == 0) return null;
        var (from, to) = CodeEdits.PartAt(text, at);
        return new CompletionList(items.Take(CodeEdits.MaxItems).ToList(), from, to);
    }

    private static IReadOnlyList<Completion>? Items(AplVocabulary vocabulary, Func<string> otherLines, string before, bool always)
    {
        var comma = LastTopLevelComma(before);
        if (comma < 0)
        {
            if (ActionName().Match(before) is { Success: true } action)
            {
                return Filter(Actions(vocabulary), action.Groups[1].Value, always);
            }
            if (!Prefix().IsMatch(before)) return null;
            var prefix = before.Trim();
            var dot = prefix.IndexOf('.');
            return dot < 0
                ? Filter([Item(AplActionLine.ListPrefix, AplTokenKind.List), .. Actions(vocabulary)], prefix, always)
                : prefix[..dot] == AplActionLine.ListPrefix ? Filter(Lists(otherLines()), prefix[(dot + 1)..], always) : null;
        }

        var actionName = ActionOf().Match(before) is { Success: true } named ? named.Groups[1].Value : "";
        var segment = before[(comma + 1)..];
        if (Key().Match(segment) is { Success: true } key)
        {
            return Filter(Keys(vocabulary, actionName), key.Groups[1].Value, always);
        }
        if (Argument().Match(segment) is not { Success: true } argument) return null;

        var value = argument.Groups[ArgumentValueGroup].Value;
        var partial = CodeEdits.PartBefore().Match(value).Value;
        switch (argument.Groups[1].Value.ToLowerInvariant())
        {
            case AplActionLine.ListNameKey when vocabulary.ListActions.Contains(actionName):
                return Filter(Lists(otherLines()), partial, always);
            case AplVariable.NameKey when actionName == AplVariable.ActionName:
                return Filter(Variables(otherLines()).Select(n => Item(n, AplTokenKind.Named)).ToList(), partial, always);
            case AplVariable.OpKey when actionName == AplVariable.ActionName:
                return Filter(Enum.GetValues<AplVariableOp>().Select(op => Item(op.ToString().ToLowerInvariant(), AplTokenKind.Keyword)).ToList(),
                    partial, always);
            case AplActionLine.TargetIfKey when !value.Contains(':') && Key().IsMatch(value):
                return Filter(vocabulary.TargetSelections.Select(s => Item(s.Prefix, AplTokenKind.Keyword, s.Label))
                    .Concat(Completions.For(vocabulary, value.Trim(), Variables(otherLines()))).ToList(), partial, always);
            case AplActionLine.ConditionKey or AplActionLine.TargetIfKey or AplVariable.ValueKey:
                var path = CodeEdits.PathBefore().Match(value).Value;
                if ((path.Length > 0 && char.IsAsciiDigit(path[0])) || (path.Length == 0 && !always)) return null;
                return Completions.For(vocabulary, path, Variables(otherLines()));
            default:
                return null;
        }
    }

    private static int LastTopLevelComma(string line)
    {
        var depth = 0;
        var comma = -1;
        for (var i = 0; i < line.Length; i++)
        {
            switch (line[i])
            {
                case '(': depth++; break;
                case ')': depth = Math.Max(0, depth - 1); break;
                case ',' when depth == 0: comma = i; break;
            }
        }
        return comma;
    }

    private static List<Completion> Actions(AplVocabulary vocabulary) =>
    [
        .. vocabulary.Abilities.Select(a => Item(a.Slug, AplTokenKind.Cooldown, a.Name == a.Slug ? "" : a.Name)),
        .. vocabulary.ListActions.Select(a => Item(a, AplTokenKind.Keyword)),
        Item(AplVariable.ActionName, AplTokenKind.Keyword),
        Item(AplSwitchTarget.ActionName, AplTokenKind.Keyword),
    ];

    private static List<Completion> Keys(AplVocabulary vocabulary, string action)
    {
        var keys = new List<string> { AplActionLine.ConditionKey };
        if (vocabulary.ListActions.Contains(action)) keys.Add(AplActionLine.ListNameKey);
        else if (action == AplVariable.ActionName) keys.AddRange([AplVariable.NameKey, AplVariable.ValueKey, AplVariable.OpKey, AplVariable.DefaultKey]);
        else if (action == AplSwitchTarget.ActionName) keys.Add(AplActionLine.TargetIfKey);
        else keys.AddRange([AplActionLine.TargetIfKey, AplActionLine.UseOffGcdKey, AplActionLine.UseWhileCastingKey]);
        if (vocabulary.Channels.Any(c => c.Slug == action)) keys.AddRange([AplActionLine.InterruptIfKey, AplActionLine.InterruptImmediateKey]);
        if (vocabulary.AllyTargets.Contains(action)) keys.Add(AplActionLine.TargetAllyKey);
        return keys.Select(k => Item(k, AplTokenKind.Keyword)).ToList();
    }

    private static List<string> Variables(string text) => VariableLine.Matches(text).Select(m => m.Groups[1].Value).Distinct().ToList();

    private static List<Completion> Lists(string text) =>
        ListLine.Matches(text).Select(m => m.Groups[1].Value).Distinct().Select(l => Item(l, AplTokenKind.List)).ToList();

    private static Completion Item(string text, AplTokenKind kind, string detail = "") =>
        new(text, new CompletionNode(kind) { Leaf = true, Detail = detail });

    public static List<Completion>? Filter(IReadOnlyList<Completion> items, string partial, bool always)
    {
        if (partial.Length == 0 && !always) return null;
        var found = items.Where(i => i.Text.StartsWith(partial, StringComparison.Ordinal))
            .Concat(partial.Length > 0 ? items.Where(i => !i.Text.StartsWith(partial, StringComparison.Ordinal) && i.Text.Contains(partial, StringComparison.Ordinal)) : [])
            .DistinctBy(i => i.Text)
            .ToList();
        return found.Count == 1 && found[0].Text == partial ? null : found;
    }
}
