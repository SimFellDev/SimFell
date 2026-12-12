using System.Text.RegularExpressions;

namespace FellowshipSim.Core.APL.Editing;

public static partial class CodeEdits
{
    public const int MaxItems = 50;

    [GeneratedRegex(@"[A-Za-z0-9_.]*\z")]
    internal static partial Regex PathBefore();

    [GeneratedRegex(@"[A-Za-z0-9_]*\z")]
    internal static partial Regex PartBefore();

    [GeneratedRegex("^[A-Za-z0-9_]*")]
    private static partial Regex PartAfter();
    public static CompletionList? Open(AplVocabulary vocabulary, string text, int at, bool always, IReadOnlyList<string>? variables = null)
    {
        at = Math.Min(at, text.Length);
        var word = PathBefore().Match(text[..at]).Value;
        if ((word.Length > 0 && char.IsAsciiDigit(word[0])) || (word.Length == 0 && !always)) return null;
        var items = Completions.For(vocabulary, word, variables).Take(MaxItems).ToList();
        if (items.Count == 0) return null;
        var (from, to) = PartAt(text, at);
        return new CompletionList(items, from, to);
    }

    public static CodePart PartAt(string text, int at)
    {
        at = Math.Min(at, text.Length);
        var partial = PartBefore().Match(text[..at]).Value;
        var rest = PartAfter().Match(text[at..]).Value;
        return new CodePart(at - partial.Length, at + rest.Length);
    }
}
