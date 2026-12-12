using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using FellowshipSim.Core.APL.Expressions;
using Superpower;
using Superpower.Model;

namespace FellowshipSim.Core.APL;

public static class AplListCheck
{
    private const int MaxLines = 20_000;

    private const int ListPrefixTokens = 2;

    private const int ArgumentEqualOffset = 2;

    private const int ArgumentValueOffset = 3;

    private const int TargetSelectionTokens = 2;

    private readonly record struct ListNameUse(int Index, string Name, int Line);

    private static readonly ConditionalWeakTable<AplVocabulary, ConcurrentDictionary<string, AplLineCheck>> Lines = new();

    public static AplExpressionCheck Check(AplVocabulary vocabulary, string text)
    {
        var checkedLines = Lines.GetValue(vocabulary, _ => new ConcurrentDictionary<string, AplLineCheck>(StringComparer.Ordinal));
        if (checkedLines.Count > MaxLines) checkedLines.Clear();

        var tokens = new List<AplTokenSpan>();
        string? error = null;
        int? errorStart = null;
        var lists = new HashSet<string>();
        var listNames = new List<ListNameUse>();

        var lineStart = 0;
        var lines = text.Split('\n');
        for (var n = 0; n < lines.Length; lineStart += lines[n].Length + 1, n++)
        {
            var line = lines[n].TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line)) continue;
            var lineNumber = n + 1;
            var lineCheck = checkedLines.GetOrAdd(line, l => CheckLine(vocabulary, l));

            if (lineCheck.List != null) lists.Add(lineCheck.List);
            foreach (var (token, name) in lineCheck.ListNames) listNames.Add(new ListNameUse(tokens.Count + token, name, lineNumber));
            foreach (var token in lineCheck.Tokens)
            {
                tokens.Add(token with { Start = lineStart + token.Start, Problem = token.Problem is { } problem ? $"Line {lineNumber}: {problem}" : null });
            }
            if (error == null && lineCheck.Error != null)
            {
                error = $"Line {lineNumber}: {lineCheck.Error}";
                errorStart = lineStart + lineCheck.ErrorAt;
            }
        }

        foreach (var (index, name, line) in listNames)
        {
            if (!lists.Contains(name)) tokens[index] = tokens[index] with { Kind = AplTokenKind.Unknown, Problem = $"Line {line}: No action list named `{name}`." };
        }
        return new AplExpressionCheck(tokens, error, errorStart);
    }

    private static AplLineCheck CheckLine(AplVocabulary vocabulary, string line)
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith('#')) return new AplLineCheck([new AplTokenSpan(line.IndexOf('#'), trimmed.Length, AplTokenKind.Comment)], null, 0, null, []);

        var tokenized = AplParser.Tokenize(line);
        if (!tokenized.HasValue) return new AplLineCheck([], tokenized.FormatErrorMessageFragment(), tokenized.ErrorPosition.Absolute, null, []);

        var tokens = new List<AplTokenSpan>();
        var listNames = new List<AplListNameToken>();
        var lineTokens = tokenized.Value.ToArray();
        static AplTokenSpan Span(Token<AplToken> token, AplTokenKind kind, string? problem = null) =>
            new(token.Position.Absolute, token.Span.Length, kind, problem);

        var index = 0;
        string? list = null;
        if (lineTokens.Length > 1 && lineTokens[0].Kind == AplToken.Identifier
            && AplActionLine.ListOf(lineTokens[0].ToStringValue()) is { } prefixList
            && lineTokens[1].Kind is AplToken.Equal or AplToken.PlusEqual)
        {
            list = prefixList;
            tokens.Add(Span(lineTokens[0], AplTokenKind.List));
            index = ListPrefixTokens;
            if (index < lineTokens.Length && lineTokens[index].Kind == AplToken.Slash) index++;
        }

        string? action = null;
        if (index < lineTokens.Length && lineTokens[index].Kind == AplToken.Identifier)
        {
            action = lineTokens[index].ToStringValue();
            tokens.Add(IsControl(vocabulary, action) ? Span(lineTokens[index], AplTokenKind.Keyword)
                : vocabulary.Abilities.Any(a => a.Slug == action) ? Span(lineTokens[index], AplTokenKind.Cooldown)
                : Span(lineTokens[index], AplTokenKind.Unknown, $"{vocabulary.Hero} has no ability named `{action}`."));
            index++;
        }

        while (index < lineTokens.Length)
        {
            if (lineTokens[index].Kind != AplToken.Comma || index + ArgumentEqualOffset >= lineTokens.Length
                || lineTokens[index + 1].Kind != AplToken.Identifier || lineTokens[index + ArgumentEqualOffset].Kind != AplToken.Equal)
            {
                index++;
                continue;
            }
            var key = lineTokens[index + 1].ToStringValue().ToLowerInvariant();
            var ability = action != null && !IsControl(vocabulary, action) && vocabulary.Abilities.Any(a => a.Slug == action);
            tokens.Add(key is AplActionLine.InterruptIfKey or AplActionLine.InterruptImmediateKey && ability && vocabulary.Channels.All(c => c.Slug != action)
                ? Span(lineTokens[index + 1], AplTokenKind.Unknown, $"`{action}` is not a channel; `{key}` has no effect.")
                : key == AplActionLine.TargetAllyKey && ability && !vocabulary.AllyTargets.Contains(action!)
                    ? Span(lineTokens[index + 1], AplTokenKind.Unknown, $"`{action}` heals no ally; `{key}` has no effect.")
                    : Span(lineTokens[index + 1], AplTokenKind.Keyword));
            var start = index + ArgumentValueOffset;
            var end = start;
            for (var depth = 0; end < lineTokens.Length && (depth > 0 || lineTokens[end].Kind != AplToken.Comma); end++)
            {
                if (lineTokens[end].Kind == AplToken.LParen) depth++;
                else if (lineTokens[end].Kind == AplToken.RParen) depth--;
            }
            index = end;
            if (start >= end) continue;

            var value = lineTokens[start..end];
            if (key == AplActionLine.ListNameKey && action != null && AplListActions.Parse(action) != null)
            {
                listNames.Add(new AplListNameToken(tokens.Count, value[0].ToStringValue()));
                tokens.Add(Span(value[0], AplTokenKind.List));
            }
            else if (key == AplVariable.NameKey && action == AplVariable.ActionName)
            {
                tokens.Add(Span(value[0], AplTokenKind.Named));
            }
            else if (key == AplVariable.OpKey && action == AplVariable.ActionName)
            {
                tokens.Add(Span(value[0], AplTokenKind.Keyword));
            }
            else
            {
                if (key == AplActionLine.TargetIfKey && value.Length > 1 && value[1].Kind == AplToken.Colon)
                {
                    tokens.Add(Span(value[0], AplTokenKind.Keyword));
                    value = value[TargetSelectionTokens..];
                }
                var classified = vocabulary.Classified(value);
                for (var t = 0; ability && t < value.Length; t++)
                {
                    if (value[t].Kind == AplToken.Identifier && ChannelValues.Contains(value[t].ToStringValue().ToLowerInvariant()))
                    {
                        var (kind, problem) = vocabulary.ClassifyChannel(action!, value[t].ToStringValue().ToLowerInvariant());
                        classified[t] = classified[t] with { Kind = kind == AplTokenKind.Unknown ? kind : AplTokenKind.Named, Problem = problem };
                    }
                }
                tokens.AddRange(classified);
            }
        }

        try
        {
            AplParser.ParseActionLine(line);
            return new AplLineCheck(tokens, null, 0, list, listNames);
        }
        catch (ParseException exception)
        {
            var at = exception.ErrorPosition.HasValue ? exception.ErrorPosition.Absolute : line.Length - line.TrimStart().Length;
            return new AplLineCheck(tokens, exception.Message, at, list, listNames);
        }
    }

    private static readonly HashSet<string> ChannelValues =
        [PropertyExpression.ChannelTicksProperty, PropertyExpression.ChannelSecondsProperty, PropertyExpression.ChannelPercentProperty];

    private static bool IsControl(AplVocabulary vocabulary, string action) =>
        vocabulary.ListActions.Contains(action) || action is AplVariable.ActionName or AplSwitchTarget.ActionName || AplParser.SkippedActions.Contains(action);
}
