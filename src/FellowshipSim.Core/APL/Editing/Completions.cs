using System.Runtime.CompilerServices;
using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL.Editing;

public static class Completions
{
    private static readonly ConditionalWeakTable<AplVocabulary, CompletionNode> Trees = new();

    private static readonly string[] Operators = ["and", "or", "not"];

    public static CompletionNode TreeOf(AplVocabulary vocabulary) => Trees.GetValue(vocabulary, Build);

    private static CompletionNode Build(AplVocabulary vocabulary)
    {
        var root = new CompletionNode(null);
        void Add(IEnumerable<string> parts, AplTokenKind kind, string detail = "")
        {
            var node = root;
            var list = parts.ToList();
            for (var i = 0; i < list.Count; i++)
            {
                if (!node.Children.TryGetValue(list[i], out var child)) node.Children.Add(list[i], child = new CompletionNode(kind));
                node = child;
                if (i == list.Count - 1)
                {
                    node.Leaf = true;
                    node.Detail = detail;
                }
            }
        }

        var scopeNames = vocabulary.ScopeNames;
        foreach (var (scope, properties) in vocabulary.Scopes)
        {
            var kind = scope switch
            {
                PropertyExpression.BuffScope => AplTokenKind.Buff,
                PropertyExpression.DebuffScope or PropertyExpression.DotScope => AplTokenKind.Debuff,
                PropertyExpression.CooldownScope or PropertyExpression.ActionScope or PropertyExpression.ChannelScope => AplTokenKind.Cooldown,
                _ => AplTokenKind.Named,
            };
            foreach (var name in scopeNames[scope])
            {
                foreach (var property in properties) Add([scope, name.Slug, .. property.Split('.')], kind);
                if (root.Children.TryGetValue(scope, out var scopeNode) && scopeNode.Children.TryGetValue(name.Slug, out var nameNode))
                {
                    nameNode.Detail = name.Name == name.Slug ? "" : name.Name;
                }
            }
        }
        var prefix = vocabulary.ResourcePrefix.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var deficit = vocabulary.DeficitSuffix.TrimStart('.');
        foreach (var resource in vocabulary.Resources)
        {
            Add([resource.Slug], AplTokenKind.Resource, resource.Name);
            Add([resource.Slug, deficit], AplTokenKind.Resource);
            Add([.. prefix, resource.Slug], AplTokenKind.Resource, resource.Name);
            Add([.. prefix, resource.Slug, deficit], AplTokenKind.Resource);
        }
        foreach (var named in vocabulary.Named) Add(named.Split('.'), AplTokenKind.Named);
        foreach (var numbered in vocabulary.NumberedExamples) Add(numbered.Split('.'), AplTokenKind.Named);
        foreach (var value in vocabulary.MemberValues) Add([PropertyExpression.MemberScope, .. value.Split('.')], AplTokenKind.Named);
        foreach (var aura in vocabulary.Auras)
        {
            foreach (var property in vocabulary.MemberAuraProperties)
            {
                Add([.. PropertyExpression.MemberBuffScope.Split('.'), aura.Slug, property], AplTokenKind.Buff);
            }
            if (root.Children[PropertyExpression.MemberScope].Children[PropertyExpression.BuffScope].Children.TryGetValue(aura.Slug, out var auraNode))
            {
                auraNode.Detail = Detail(aura);
            }
        }
        foreach (var value in vocabulary.ActionValues) Add([value], AplTokenKind.Named);
        foreach (var (scope, names) in vocabulary.BuildNames)
        {
            foreach (var name in names) Add([scope, name.Slug], AplTokenKind.Named, Detail(name));
        }
        foreach (var aura in vocabulary.Auras) Add([PropertyExpression.ActiveDotScope, aura.Slug], AplTokenKind.Debuff, Detail(aura));
        foreach (var ability in vocabulary.Abilities)
        {
            Add([PropertyExpression.PrevScope, ability.Slug], AplTokenKind.Cooldown, ability.Name);
            Add([PropertyExpression.PrevGcdScope, ability.Slug], AplTokenKind.Cooldown, ability.Name);
        }
        foreach (var function in Enum.GetValues<AplFunction>()) Add([function.Name()], AplTokenKind.Function, function.Doc().Label);
        foreach (var word in Operators) Add([word], AplTokenKind.Operator);
        return root;
    }

    public static IReadOnlyList<Completion> For(AplVocabulary vocabulary, string word, IReadOnlyList<string>? variables = null)
    {
        var parts = word.ToLowerInvariant().Split('.');
        var partial = parts[^1];
        var node = WithVariables(TreeOf(vocabulary), variables ?? []);
        foreach (var part in parts[..^1])
        {
            if (!node.Children.TryGetValue(part, out var child)) return [];
            node = child;
        }
        var entries = node.Children.Select(c => new Completion(c.Key, c.Value)).ToList();
        var found = entries.Where(e => e.Text.StartsWith(partial, StringComparison.Ordinal))
            .Concat(partial.Length > 0
                ? entries.Where(e => !e.Text.StartsWith(partial, StringComparison.Ordinal) && e.Text.Contains(partial, StringComparison.Ordinal))
                : [])
            .ToList();
        if (found.Count == 1 && found[0].Text == partial && found[0].Node.Children.Count == 0) return [];
        return found;
    }

    private static string Detail(AplName name) => name.Name == name.Slug ? "" : name.Name;

    private static CompletionNode WithVariables(CompletionNode tree, IReadOnlyList<string> variables)
    {
        if (variables.Count == 0) return tree;
        var variable = new CompletionNode(AplTokenKind.Named);
        foreach (var name in variables) variable.Children.Add(name, new CompletionNode(AplTokenKind.Named) { Leaf = true });
        var root = new CompletionNode(null);
        foreach (var (text, child) in tree.Children)
        {
            if (text == PropertyExpression.PrevScope) root.Children.Add(PropertyExpression.VariableScope, variable);
            root.Children.Add(text, child);
        }
        return root;
    }
}
