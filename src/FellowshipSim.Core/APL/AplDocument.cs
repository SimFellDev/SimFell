using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using Superpower;

namespace FellowshipSim.Core.APL;

public sealed record AplDocumentAction(
    string Ability,
    string? Condition = null,
    AplTargetSelection? TargetSelection = null,
    string? TargetExpression = null,
    string? Comment = null,
    string List = AplActionLine.DefaultList,
    string? Arguments = null,
    string? ActionList = null,
    AplDocumentVariable? Variable = null,
    bool UseOffGcd = false,
    bool UseWhileCasting = false,
    string? InterruptIf = null,
    bool InterruptImmediate = false);

public sealed record AplDocumentVariable(string Name, [property: JsonPropertyName("op")] AplVariableOp Operation = AplVariableOp.Set, string? Value = null, double Default = 0);

public sealed record AplDocumentError(int Action, string Field, string Message);

public sealed record AplText(string Text);

public sealed record AplDocumentActions(IReadOnlyList<AplDocumentAction> Actions);

public sealed record AplDocumentText(string? Text, IReadOnlyList<AplDocumentError> Errors);

public static class AplDocument
{
    private const int MaxParsedLines = 20_000;

    private const string CommentPrefix = "# ";

    private const string ArgumentsField = "arguments";

    private const string TargetExpressionField = "targetExpression";

    private const string ValueField = "value";

    private static readonly ConcurrentDictionary<string, AplDocumentAction> ParsedLines = new(StringComparer.Ordinal);

    private static AplDocumentAction ActionOf(string line)
    {
        var syntax = AplParser.ParseActionSyntax(line);
        var listAction = AplListActions.Parse(syntax.Name) != null;
        var variableAction = syntax.Name == AplVariable.ActionName;
        var abilityAction = !listAction && !variableAction && syntax.Name != AplSwitchTarget.ActionName;
        var arguments = syntax.Arguments
            .Where(a => !(listAction && a.Key.Equals(AplActionLine.ListNameKey, StringComparison.OrdinalIgnoreCase)))
            .Where(a => !(variableAction && VariableKeys.Contains(a.Key)))
            .Where(a => !abilityAction || !AbilityKeys.Contains(a.Key))
            .ToList();
        return new AplDocumentAction(
            syntax.Name,
            syntax.Condition is { } condition ? AplFormatter.Format(condition, AplOperatorStyle.Words) : null,
            syntax.TargetIf?.Selection,
            syntax.TargetIf is { } targetIf ? AplFormatter.Format(targetIf.Expression, AplOperatorStyle.Words) : null,
            null,
            syntax.List,
            arguments.Count > 0 ? string.Join(",", arguments) : null,
            listAction ? syntax.ListName : null,
            variableAction ? VariableOf(syntax) : null,
            abilityAction && syntax.Flag(AplActionLine.UseOffGcdKey),
            abilityAction && syntax.Flag(AplActionLine.UseWhileCastingKey),
            abilityAction && syntax.Argument(AplActionLine.InterruptIfKey) is { } interruptIf
                ? AplFormatter.Format(interruptIf, AplOperatorStyle.Words) : null,
            abilityAction && syntax.Flag(AplActionLine.InterruptImmediateKey));
    }

    private static readonly HashSet<string> AbilityKeys = new(
        [AplActionLine.UseOffGcdKey, AplActionLine.UseWhileCastingKey, AplActionLine.InterruptIfKey, AplActionLine.InterruptImmediateKey],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> VariableKeys = new([AplVariable.NameKey, AplVariable.ValueKey, AplVariable.OpKey, AplVariable.DefaultKey],
        StringComparer.OrdinalIgnoreCase);

    private static AplDocumentVariable VariableOf(AplActionLine syntax)
    {
        Expressions.IAplExpression? Argument(string key) =>
            syntax.Arguments.FirstOrDefault(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase))?.Value;
        var name = Argument(AplVariable.NameKey) is Expressions.PropertyExpression path ? path.PropertyPath : "";
        var variableOperation = Argument(AplVariable.OpKey) is Expressions.PropertyExpression operationPath
                 && Enum.TryParse<AplVariableOp>(operationPath.PropertyPath, true, out var parsed) ? parsed : AplVariableOp.Set;
        var value = Argument(AplVariable.ValueKey);
        var @default = Argument(AplVariable.DefaultKey) is Expressions.ConstantExpression constant ? constant.Value : 0;
        return new AplDocumentVariable(name, variableOperation, value != null ? AplFormatter.Format(value, AplOperatorStyle.Words) : null, @default);
    }

    public static List<AplDocumentAction> Parse(string script)
    {
        var actions = new List<AplDocumentAction>();
        var comment = new List<string>();
        var lines = script.Split('\n').Select(l => l.Trim()).ToArray();
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Length == 0) continue;
            if (line.StartsWith('#'))
            {
                comment.Add(line.StartsWith(CommentPrefix, StringComparison.Ordinal) ? line[CommentPrefix.Length..] : line[1..]);
                continue;
            }

            AplDocumentAction action;
            try
            {
                if (ParsedLines.Count > MaxParsedLines) ParsedLines.Clear();
                action = ParsedLines.GetOrAdd(line, ActionOf);
            }
            catch (ParseException exception)
            {
                throw new ParseException($"APL line {i + 1}: {exception.Message}", exception.ErrorPosition, exception);
            }
            actions.Add(comment.Count > 0 ? action with { Comment = string.Join("\n", comment) } : action);
            comment.Clear();
        }

        if (comment.Count > 0 && actions.Count > 0)
        {
            var last = actions[^1];
            actions[^1] = last with { Comment = string.Join("\n", (last.Comment is { } above ? [above] : Array.Empty<string>()).Concat(comment)) };
        }
        return actions;
    }

    public static AplDocumentText Write(IReadOnlyList<AplDocumentAction> actions)
    {
        var errors = new List<AplDocumentError>();
        var lists = actions.Select(ListOf).Prepend(AplActionLine.DefaultList).Distinct().ToList();
        var blocks = lists.ToDictionary(l => l, _ => new List<string>());
        for (var i = 0; i < actions.Count; i++)
        {
            var action = actions[i];
            var ability = action.Ability.Trim();
            if (!IsName(ability)) errors.Add(new AplDocumentError(i, "ability", "Pick an ability."));
            var condition = ParseField(i, "condition", action.Condition, errors);
            var targetExpression = ParseField(i, TargetExpressionField, action.TargetExpression, errors);
            if ((action.TargetSelection != null || ability == AplSwitchTarget.ActionName) && targetExpression == null
                && string.IsNullOrWhiteSpace(action.TargetExpression))
            {
                errors.Add(new AplDocumentError(i, TargetExpressionField, "Enter an expression for target selection."));
            }
            var list = ListOf(action);
            if (!IsName(list)) errors.Add(new AplDocumentError(i, "list", $"`{list}` is not a list name."));

            var arguments = ParseArguments(i, action.Arguments, errors).ToList();
            if (ability == AplVariable.ActionName)
            {
                arguments.InsertRange(0, VariableArguments(i, action.Variable, errors));
            }
            else if (AplListActions.Parse(ability) != null)
            {
                var actionList = action.ActionList?.Trim() ?? "";
                if (IsName(actionList) && lists.Contains(actionList))
                {
                    arguments.Insert(0, new AplArgument(AplActionLine.ListNameKey, new Expressions.PropertyExpression(actionList)));
                }
                else
                {
                    errors.Add(new AplDocumentError(i, "actionList", "Pick an action list with at least one action."));
                }
            }
            else if (ability != AplSwitchTarget.ActionName)
            {
                if (action.UseOffGcd) arguments.Add(new AplArgument(AplActionLine.UseOffGcdKey, new Expressions.ConstantExpression(1)));
                if (action.UseWhileCasting) arguments.Add(new AplArgument(AplActionLine.UseWhileCastingKey, new Expressions.ConstantExpression(1)));
                if (ParseField(i, "interruptIf", action.InterruptIf, errors) is { } interruptIf)
                {
                    arguments.Add(new AplArgument(AplActionLine.InterruptIfKey, interruptIf));
                    if (action.InterruptImmediate) arguments.Add(new AplArgument(AplActionLine.InterruptImmediateKey, new Expressions.ConstantExpression(1)));
                }
            }

            var lines = blocks[list];
            var commentLines = (action.Comment ?? "").Split('\n').Select(c => c.TrimEnd()).SkipWhile(c => c.Length == 0).Reverse()
                .SkipWhile(c => c.Length == 0).Reverse();
            foreach (var comment in commentLines)
            {
                lines.Add(comment.Length > 0 ? $"{CommentPrefix}{comment}" : "#");
            }
            var targetIf = targetExpression != null ? new AplTargetIf(action.TargetSelection ?? AplTargetSelection.First, targetExpression) : null;
            lines.Add(new AplActionLine(list, ability, condition, targetIf, arguments).ToString());
        }
        if (errors.Count > 0) return new AplDocumentText(null, errors);

        var blockTexts = lists.Where(l => blocks[l].Count > 0).Select(l => string.Join("\n", blocks[l]) + "\n");
        return new AplDocumentText(string.Join("\n", blockTexts), errors);
    }

    private static IEnumerable<AplArgument> VariableArguments(int action, AplDocumentVariable? variable, List<AplDocumentError> errors)
    {
        if (variable == null || !IsName(variable.Name))
        {
            errors.Add(new AplDocumentError(action, "variable", "Name the variable with letters, digits and '_', starting with a letter."));
        }
        else
        {
            yield return new AplArgument(AplVariable.NameKey, new Expressions.PropertyExpression(variable.Name));
        }
        if (variable == null) yield break;
        if (variable.Operation != AplVariableOp.Reset)
        {
            if (string.IsNullOrWhiteSpace(variable.Value)) errors.Add(new AplDocumentError(action, ValueField, "Enter the variable's value."));
            else if (ParseField(action, ValueField, variable.Value, errors) is { } value) yield return new AplArgument(AplVariable.ValueKey, value);
        }
        if (variable.Operation != AplVariableOp.Set)
        {
            yield return new AplArgument(AplVariable.OpKey, new Expressions.PropertyExpression(variable.Operation.ToString().ToLowerInvariant()));
        }
        if (variable.Default != 0) yield return new AplArgument(AplVariable.DefaultKey, new Expressions.ConstantExpression(variable.Default));
    }

    private static string ListOf(AplDocumentAction action) =>
        string.IsNullOrWhiteSpace(action.List) ? AplActionLine.DefaultList : action.List.Trim();

    private static IReadOnlyList<AplArgument> ParseArguments(int action, string? text, List<AplDocumentError> errors)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        try
        {
            var syntax = AplParser.ParseActionSyntax($"arguments,{text.Trim().TrimStart(',')}");
            if (syntax.Condition == null && syntax.TargetIf == null) return syntax.Arguments;
            errors.Add(new AplDocumentError(action, ArgumentsField, $"Write `{AplActionLine.ConditionKey}` in Condition and `{AplActionLine.TargetIfKey}` in Target."));
        }
        catch (ParseException exception)
        {
            errors.Add(new AplDocumentError(action, ArgumentsField, exception.Message));
        }
        return [];
    }

    private static Expressions.IAplExpression? ParseField(int action, string field, string? text, List<AplDocumentError> errors)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            return AplParser.ParseExpression(text);
        }
        catch (ParseException exception)
        {
            errors.Add(new AplDocumentError(action, field, exception.Message));
            return null;
        }
    }

    public static bool IsName(string text)
    {
        var tokens = AplParser.Tokenize(text);
        return tokens.HasValue && tokens.Value.Count() == 1 && tokens.Value.First().Kind == AplToken.Identifier;
    }
}
