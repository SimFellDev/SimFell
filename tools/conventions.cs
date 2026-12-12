#:package Microsoft.CodeAnalysis.CSharp@5.12.0
#:property ManagePackageVersionsCentrally=false
#:property PublishAot=false

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

return ConventionTool.Run(args);

enum Rule
{
    Tuple,
    Name,
    Number,
    StringLiteral,
    StringKey,
}

readonly record struct Site(Rule Rule, int Position);

readonly record struct Finding(string Path, Rule Rule, int Line, string Text);

readonly record struct FileRule(string Path, Rule Rule);

readonly record struct FileKind(bool TestData, bool Keyed);

readonly record struct CodeUnit(string Text, int FirstLine);

readonly record struct EdgeFile(Regex Pattern, string Reason);

sealed class ConventionToolException(string message) : Exception(message);

static class ConventionTool
{
    const string Usage = """
        Usage: dotnet run tools/conventions.cs -- <command> [options]

          count [--root <dir>] [--sites <rule, or all>]
          check [--baseline tools/convention-baseline.tsv] [--update]

        Rules: tuple, name, number, string-literal, string-key
        """;
    const string CountCommand = "count";
    const string CheckCommand = "check";
    const int UsageExitCode = 2;

    public static int Run(string[] args)
    {
        if (args is not [var command, .. var rest])
        {
            Console.Error.WriteLine(Usage);
            return UsageExitCode;
        }
        try
        {
            var options = Options.Parse(rest);
            var repo = Repository.Root();
            return command switch
            {
                CountCommand => Commands.Count(repo, options),
                CheckCommand => Commands.Check(repo, options),
                _ => throw new ConventionToolException($"Unknown command {command}.\n{Usage}"),
            };
        }
        catch (ConventionToolException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
}

static class Rules
{
    public const string All = "all";

    static readonly Dictionary<string, Rule> ByName = Enum.GetValues<Rule>().ToDictionary(NameOf, StringComparer.Ordinal);

    public static string NameOf(Rule rule) => rule switch
    {
        Rule.Tuple => "tuple",
        Rule.Name => "name",
        Rule.Number => "number",
        Rule.StringLiteral => "string-literal",
        Rule.StringKey => "string-key",
        _ => throw new UnreachableException(),
    };

    public static Rule Parse(string name) =>
        ByName.TryGetValue(name, out var rule) ? rule : throw new ConventionToolException($"No rule is named {name}.");
}

sealed class Options
{
    public const string Root = "root";
    public const string Sites = "sites";
    public const string Baseline = "baseline";
    public const string Update = "update";
    const string Prefix = "--";

    static readonly HashSet<string> ValueNames = [Root, Sites, Baseline];

    readonly Dictionary<string, string> values = [];
    readonly HashSet<string> flags = [];

    public static Options Parse(string[] args)
    {
        var options = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith(Prefix, StringComparison.Ordinal)) throw new ConventionToolException($"Unexpected argument {arg}.");
            var name = arg[Prefix.Length..];
            if (name is Update) options.flags.Add(name);
            else if (!ValueNames.Contains(name)) throw new ConventionToolException($"Unknown option {arg}.");
            else if (i + 1 < args.Length) options.values[name] = args[++i];
            else throw new ConventionToolException($"{arg} has no value.");
        }
        return options;
    }

    public string? Value(string name) => values.GetValueOrDefault(name);
    public bool Flag(string name) => flags.Contains(name);
}

static class Repository
{
    public const string CSharpExtension = ".cs";
    public const string RazorExtension = ".razor";
    const string AnyFile = "*";

    static readonly string[] Extensions = [CSharpExtension, RazorExtension];
    static readonly string[] ExcludedFolders = ["Generated", "obj", "bin", "node_modules", ".git"];

    public static string Root() => Git(Directory.GetCurrentDirectory(), "rev-parse", "--show-toplevel").Trim();

    public static List<string> Files(string repo, string root) =>
        string.Equals(Path.GetFullPath(repo), Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase)
            ? [.. Git(repo, "ls-files", "-z").Split('\0', StringSplitOptions.RemoveEmptyEntries).Where(Included).Order(StringComparer.Ordinal)]
            : [.. Directory.EnumerateFiles(root, AnyFile, SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
                .Where(Included)
                .Order(StringComparer.Ordinal)];

    static bool Included(string path) =>
        Extensions.Contains(Path.GetExtension(path)) && !path.Split('/').Any(ExcludedFolders.Contains);

    static string Git(string directory, params string[] args)
    {
        var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, WorkingDirectory = directory, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var git = Process.Start(start) ?? throw new ConventionToolException("git did not start.");
        var output = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        if (git.ExitCode != 0) throw new ConventionToolException($"git {string.Join(' ', args)} exited with {git.ExitCode}.");
        return output;
    }
}

static class EdgeFiles
{
    public const string DefaultPath = "tools/conventions-edge.tsv";

    public static List<EdgeFile> Read(string repo)
    {
        var path = Path.Combine(repo, DefaultPath);
        if (!File.Exists(path)) return [];
        return [.. File.ReadAllLines(path).Where(line => line.Length > 0).Select(line => line.Split('\t') switch
        {
            [var glob, var reason] when glob.Length > 0 && reason.Length > 0 => new EdgeFile(Glob(glob), reason),
            _ => throw new ConventionToolException($"{DefaultPath}: \"{line}\" is not a path or glob, a tab and a reason."),
        })];
    }

    static Regex Glob(string glob) =>
        new("^" + Regex.Escape(glob).Replace(@"\*\*", ".*", StringComparison.Ordinal).Replace(@"\*", "[^/]*", StringComparison.Ordinal)
            .Replace(@"\?", "[^/]", StringComparison.Ordinal) + "$");
}

static class FileKinds
{
    const string TestsFolder = "tests/";
    static readonly string[] KeyedFolders = ["src/FellowshipSim.Core/", "src/FellowshipSim.Engine/"];

    public static FileKind Of(string path, List<EdgeFile> edge) => new(
        path.StartsWith(TestsFolder, StringComparison.Ordinal),
        KeyedFolders.Any(folder => path.StartsWith(folder, StringComparison.Ordinal)) && !edge.Any(file => file.Pattern.IsMatch(path)));
}

static class CodeUnits
{
    const string ClassOpening = "partial class RazorCode {";
    const string ClassClosing = "}";
    const string TemplateValue = "null";

    static readonly Regex CodeBlock = new(@"^[ \t]*@(?:code|functions)\s*\{", RegexOptions.Multiline);
    static readonly HashSet<SyntaxKind> StatementEnds =
        [SyntaxKind.None, SyntaxKind.SemicolonToken, SyntaxKind.OpenBraceToken, SyntaxKind.CloseBraceToken, SyntaxKind.ColonToken, SyntaxKind.ElseKeyword];

    public static IEnumerable<CodeUnit> Of(string path, string text) =>
        Path.GetExtension(path) is Repository.CSharpExtension
            ? [new CodeUnit(text, 0)]
            : CodeBlock.Matches(text).Select(match => Block(path, text, match.Index + match.Length - 1));

    static CodeUnit Block(string path, string text, int open)
    {
        var code = text.ToCharArray();
        var position = open;
        var depth = 0;
        var previous = SyntaxKind.None;
        while (true)
        {
            var token = SyntaxFactory.ParseToken(text, position);
            var start = position + token.SpanStart - token.FullSpan.Start;
            var kind = token.Kind();
            if (kind is SyntaxKind.EndOfFileToken) throw new ConventionToolException($"{path}: the @code block at {open} has no closing brace.");
            foreach (var trivia in token.LeadingTrivia.Where(trivia => trivia.ToString().StartsWith(RazorText.CommentOpening, StringComparison.Ordinal)))
                Blank(code, position + trivia.SpanStart - token.FullSpan.Start, trivia.Span.Length);
            var markupEnd = MarkupEnd(text, start, kind, previous);
            if (markupEnd > start)
            {
                Blank(code, start, markupEnd - start);
                if (RazorText.At(text, start + 1) is RazorText.TagOpening && RazorText.At(text, start) is RazorText.Transition
                    && markupEnd - start >= TemplateValue.Length) TemplateValue.CopyTo(code.AsSpan(start));
                position = markupEnd;
                previous = SyntaxKind.SemicolonToken;
                continue;
            }
            if (kind is SyntaxKind.OpenBraceToken) depth++;
            else if (kind is SyntaxKind.CloseBraceToken && --depth == 0)
                return new CodeUnit(ClassOpening + new string(code, open + 1, start - open - 1) + ClassClosing, text.AsSpan(0, open).Count('\n'));
            previous = kind;
            position = start + token.Span.Length;
        }
    }

    static void Blank(char[] code, int start, int length)
    {
        foreach (ref var character in code.AsSpan(start, length))
            if (!char.IsWhiteSpace(character)) character = ' ';
    }

    static int MarkupEnd(string text, int start, SyntaxKind kind, SyntaxKind previous) =>
        RazorText.At(text, start) is RazorText.Transition
            ? RazorText.At(text, start + 1) switch
            {
                RazorText.TagOpening => RazorText.MarkupEnd(text, start + 1),
                RazorText.TextLine => RazorText.LineEnd(text, start),
                var next when char.IsLetter(next) && StatementEnds.Contains(previous) => RazorText.AfterTransition(text, start + 1),
                _ => start,
            }
            : kind is SyntaxKind.LessThanToken && StatementEnds.Contains(previous) && char.IsLetter(RazorText.At(text, start + 1))
                ? RazorText.MarkupEnd(text, start)
                : start;
}

readonly record struct TagEnd(int End, bool Opens);

static class RazorText
{
    public const char Transition = '@';
    public const char TagOpening = '<';
    public const char TextLine = ':';
    const char TagClosing = '>';
    const char EndTag = '/';
    const char ExpressionOpening = '(';
    const char ExpressionClosing = ')';
    const char Quote = '"';
    const char Apostrophe = '\'';
    const char Escape = '\\';
    const char MemberAccess = '.';
    const string EscapedTransition = "@@";
    const string ExplicitExpression = "@(";
    const int EscapeWidth = 2;
    public const string CommentOpening = "@*";
    const string CommentClosing = "*@";
    const string HtmlCommentOpening = "<!--";
    const string HtmlCommentClosing = "-->";

    static readonly HashSet<string> VoidElements =
        ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"];

    public static char At(string text, int position) => position < text.Length ? text[position] : '\0';

    public static int LineEnd(string text, int position)
    {
        var end = text.IndexOf('\n', position);
        return end < 0 ? text.Length : end;
    }

    public static int MarkupEnd(string text, int start)
    {
        var depth = 0;
        var position = start;
        while (position < text.Length)
        {
            var current = text[position];
            if (Starts(text, position, CommentOpening)) position = After(text, position, CommentClosing);
            else if (Starts(text, position, HtmlCommentOpening)) position = After(text, position, HtmlCommentClosing);
            else if (Starts(text, position, EscapedTransition)) position += EscapedTransition.Length;
            else if (current is Transition) position = AfterTransition(text, position + 1);
            else if (current is TagOpening && At(text, position + 1) is EndTag)
            {
                position = After(text, position, TagClosing.ToString());
                if (--depth <= 0) return position;
            }
            else if (current is TagOpening && char.IsLetter(At(text, position + 1)))
            {
                var tag = Tag(text, position);
                position = tag.End;
                if (tag.Opens) depth++;
                if (depth == 0) return position;
            }
            else position++;
        }
        return position;
    }

    static TagEnd Tag(string text, int start)
    {
        var position = start + 1;
        while (position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] is '-' or ':' or MemberAccess)) position++;
        var name = text[(start + 1)..position];
        while (position < text.Length && text[position] is not TagClosing)
        {
            if (text[position] is Quote or Apostrophe) position = AfterQuoted(text, position);
            else if (Starts(text, position, ExplicitExpression)) position = AfterBalanced(text, position + 1);
            else position++;
        }
        var selfClosing = At(text, position - 1) is EndTag;
        return new TagEnd(Math.Min(position + 1, text.Length), !selfClosing && !VoidElements.Contains(name.ToLowerInvariant()));
    }

    static int AfterQuoted(string text, int start)
    {
        var quote = text[start];
        var position = start + 1;
        while (position < text.Length && text[position] != quote)
        {
            if (Starts(text, position, ExplicitExpression)) position = AfterBalanced(text, position + 1);
            else position++;
        }
        return Math.Min(position + 1, text.Length);
    }

    public static int AfterTransition(string text, int position)
    {
        if (At(text, position) is ExpressionOpening) return AfterBalanced(text, position);
        while (char.IsLetterOrDigit(At(text, position)) || At(text, position) is '_' or MemberAccess) position++;
        var next = position;
        while (next < text.Length && text[next] is ' ' or '\t') next++;
        return At(text, next) is ExpressionOpening ? AfterBalanced(text, next) : position;
    }

    static int AfterBalanced(string text, int start)
    {
        var depth = 0;
        var position = start;
        while (position < text.Length)
        {
            var current = text[position];
            if (current is Quote)
            {
                position++;
                while (position < text.Length && text[position] is not Quote) position += text[position] is Escape ? EscapeWidth : 1;
            }
            else if (current is ExpressionOpening) depth++;
            else if (current is ExpressionClosing && --depth == 0) return position + 1;
            position++;
        }
        return position;
    }

    static bool Starts(string text, int position, string value) => string.CompareOrdinal(text, position, value, 0, value.Length) == 0;

    static int After(string text, int position, string closing)
    {
        var at = text.IndexOf(closing, position + 1, StringComparison.Ordinal);
        return at < 0 ? text.Length : at + closing.Length;
    }
}

static class Conventions
{
    const double Doubling = 2;
    const double Halving = 0.5;
    const string StringTypeName = nameof(String);
    const string StringComparerName = nameof(StringComparer);

    static readonly HashSet<string> ComparingMethods = ["Equals", "StartsWith", "EndsWith", "Contains", "Compare", "CompareOrdinal"];
    static readonly HashSet<string> LookupMethods =
        ["ContainsKey", "TryGetValue", "GetValueOrDefault", "TryAdd", "GetOrAdd", "AddOrUpdate", "Remove", "TryRemove", "GetProperty", "TryGetProperty"];
    const string KeyMemberName = "Key";
    const string SelectMethodName = "Select";
    const string SelectManyMethodName = "SelectMany";
    const string KeyValuePairTypeName = "KeyValuePair";
    const string GroupingTypeName = "IGrouping";
    const string GroupByMethodName = "GroupBy";
    const string ToStringMethodName = nameof(ToString);
    const string NameofKeyword = "nameof";
    const string ArrayTypeName = nameof(Array);

    static readonly HashSet<string> KeyedTypes =
        ["Dictionary", "IReadOnlyDictionary", "ConcurrentDictionary", "IDictionary", "FrozenDictionary", "ImmutableDictionary", "SortedDictionary"];
    static readonly HashSet<string> ListedTypes =
        ["HashSet", "List", "IReadOnlyList", "ISet", "IReadOnlySet", "FrozenSet", "ImmutableHashSet", "IList", "ImmutableArray"];
    static readonly HashSet<string> KeyingMethods =
        ["ToDictionary", "ToHashSet", "ToLookup", "ToFrozenDictionary", "ToFrozenSet", "ToImmutableDictionary", "ToImmutableHashSet"];
    static readonly HashSet<string> StringMembers = ["Name", KeyMemberName, "Slug"];
    static readonly HashSet<string> MembershipMethods = ["Contains", "IndexOf", "Any", "Exists", "BinarySearch"];

    public static Site? Of(SyntaxNode node, FileKind kind) => node switch
    {
        TupleTypeSyntax tuple when tuple.Parent is not TupleElementSyntax => new Site(Rule.Tuple, tuple.SpanStart),
        TupleExpressionSyntax tuple when !Deconstructs(tuple) && tuple.Parent?.Parent is not TupleExpressionSyntax => new Site(Rule.Tuple, tuple.SpanStart),
        AnonymousObjectCreationExpressionSyntax anonymous => new Site(Rule.Tuple, anonymous.SpanStart),
        LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NumericLiteralExpression) =>
            kind.TestData || NumberExempt(literal) ? null : new Site(Rule.Number, literal.SpanStart),
        LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) || literal.IsKind(SyntaxKind.Utf8StringLiteralExpression) =>
            kind.TestData || !StringCounted(literal) || InInitializer(literal) ? null : new Site(Rule.StringLiteral, literal.SpanStart),
        GenericNameSyntax generic when kind.Keyed && StringKeyed(generic) => new Site(Rule.StringKey, generic.SpanStart),
        IdentifierNameSyntax { Identifier.ValueText: StringComparerName } comparer when kind.Keyed => new Site(Rule.StringKey, comparer.SpanStart),
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } invocation when kind.Keyed && KeysByString(invocation, access) =>
            new Site(Rule.StringKey, access.Name.SpanStart),
        ArrayTypeSyntax array when kind.Keyed && MembershipList(array) => new Site(Rule.StringKey, array.SpanStart),
        _ => DeclaredIdentifier(node) is { } identifier && OneLetter(identifier) ? new Site(Rule.Name, identifier.SpanStart) : null,
    };

    static bool Deconstructs(TupleExpressionSyntax tuple) => tuple.Parent switch
    {
        AssignmentExpressionSyntax assignment => assignment.Left == tuple || assignment.Left is TupleExpressionSyntax or DeclarationExpressionSyntax,
        ForEachVariableStatementSyntax => true,
        _ => false,
    };

    static SyntaxToken? DeclaredIdentifier(SyntaxNode node) => node switch
    {
        VariableDeclaratorSyntax declarator => ForCounter(declarator) ? null : declarator.Identifier,
        ParameterSyntax { Parent: SimpleLambdaExpressionSyntax } => null,
        ParameterSyntax { Parent.Parent: ParenthesizedLambdaExpressionSyntax or AnonymousMethodExpressionSyntax } => null,
        ParameterSyntax parameter => parameter.Identifier,
        SingleVariableDesignationSyntax designation => designation.Identifier,
        ForEachStatementSyntax loop => loop.Identifier,
        CatchDeclarationSyntax caught => caught.Identifier,
        FromClauseSyntax from => from.Identifier,
        LetClauseSyntax let => let.Identifier,
        JoinClauseSyntax join => join.Identifier,
        JoinIntoClauseSyntax into => into.Identifier,
        QueryContinuationSyntax continuation => continuation.Identifier,
        BaseTypeDeclarationSyntax type => type.Identifier,
        DelegateDeclarationSyntax type => type.Identifier,
        MethodDeclarationSyntax method => method.Identifier,
        LocalFunctionStatementSyntax function => function.Identifier,
        PropertyDeclarationSyntax property => property.Identifier,
        EventDeclarationSyntax member => member.Identifier,
        EnumMemberDeclarationSyntax member => member.Identifier,
        _ => null,
    };

    static bool ForCounter(VariableDeclaratorSyntax declarator) => declarator.Parent switch
    {
        VariableDeclarationSyntax { Parent: ForStatementSyntax } => true,
        VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax { Parent: BlockSyntax block } } =>
            block.Statements.OfType<ForStatementSyntax>().Any(loop => loop.Incrementors
                .SelectMany(step => step.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
                .Any(name => name.Identifier.ValueText == declarator.Identifier.ValueText)),
        _ => false,
    };

    static bool OneLetter(SyntaxToken identifier) => identifier.ValueText is [var letter] && char.IsLetter(letter);

    static bool NumberExempt(LiteralExpressionSyntax literal)
    {
        var value = Convert.ToDouble(literal.Token.Value, CultureInfo.InvariantCulture);
        var operand = literal.Parent is PrefixUnaryExpressionSyntax sign ? sign : (ExpressionSyntax)literal;
        if (value is 0 or 1) return true;
        if (value is Halving or Doubling && Halves(operand, value)) return true;
        if (operand.Parent is ArgumentSyntax { NameColon: not null } or InterpolationAlignmentClauseSyntax) return true;
        return InInitializer(literal) || literal.Ancestors().Any(ancestor => ancestor is AttributeSyntax);
    }

    static bool Halves(ExpressionSyntax operand, double value) => operand.Parent switch
    {
        BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.MultiplyExpression) => true,
        BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.DivideExpression) => value is Doubling && binary.Right == operand,
        AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.MultiplyAssignmentExpression) => assignment.Right == operand,
        AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.DivideAssignmentExpression) =>
            value is Doubling && assignment.Right == operand,
        _ => false,
    };

    static bool InInitializer(LiteralExpressionSyntax literal) =>
        literal.Ancestors().TakeWhile(ancestor => ancestor is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax).Any(Initializer);

    static bool Initializer(SyntaxNode node) => node switch
    {
        FieldDeclarationSyntax field => field.Modifiers.Any(SyntaxKind.ConstKeyword)
            || field.Modifiers.Any(SyntaxKind.StaticKeyword) && field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword),
        PropertyDeclarationSyntax property => property.Initializer is not null && property.Modifiers.Any(SyntaxKind.StaticKeyword)
            && property.AccessorList is { } accessors && accessors.Accessors.All(accessor => accessor.IsKind(SyntaxKind.GetAccessorDeclaration)),
        LocalDeclarationStatementSyntax local => local.IsConst,
        EnumMemberDeclarationSyntax => true,
        _ => false,
    };

    static bool StringCounted(LiteralExpressionSyntax literal) => literal.Parent switch
    {
        BinaryExpressionSyntax binary => binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression),
        ConstantPatternSyntax or CaseSwitchLabelSyntax => true,
        ArgumentSyntax { Parent: BracketedArgumentListSyntax } => true,
        ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } list } argument =>
            MethodName(invocation) is { } method
            && (ComparingMethods.Contains(method) || LookupMethods.Contains(method) && list.Arguments.IndexOf(argument) == 0),
        _ => false,
    };

    static string? MethodName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax name => name.Identifier.ValueText,
        _ => null,
    };

    static bool StringKeyed(GenericNameSyntax generic) => generic.TypeArgumentList.Arguments switch
    {
        [var key, _] => KeyedTypes.Contains(generic.Identifier.ValueText) && IsString(key),
        [var item] => ListedTypes.Contains(generic.Identifier.ValueText) && IsString(item),
        _ => false,
    };

    static bool IsString(TypeSyntax type) => type switch
    {
        PredefinedTypeSyntax predefined => predefined.Keyword.IsKind(SyntaxKind.StringKeyword),
        NullableTypeSyntax nullable => IsString(nullable.ElementType),
        IdentifierNameSyntax { Identifier.ValueText: StringTypeName } => true,
        QualifiedNameSyntax qualified => IsString(qualified.Right),
        _ => false,
    };

    static bool KeysByString(InvocationExpressionSyntax invocation, MemberAccessExpressionSyntax access)
    {
        if (!KeyingMethods.Contains(access.Name.Identifier.ValueText)) return false;
        var arguments = invocation.ArgumentList.Arguments;
        if (arguments.Any(argument => argument.Expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .Any(name => name.Identifier.ValueText == StringComparerName))) return false;
        if (arguments.FirstOrDefault() is { } keySelector) return ShowsString(keySelector.Expression, access.Expression);
        return access.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: SelectMethodName } select } selection
            && selection.ArgumentList.Arguments.FirstOrDefault() is { } elementSelector
            && ShowsString(elementSelector.Expression, select.Expression);
    }

    static bool ShowsString(ExpressionSyntax selector, ExpressionSyntax source) => selector switch
    {
        LambdaExpressionSyntax { ExpressionBody: { } body } => IsStringValue(body, source),
        _ => false,
    };

    static bool IsStringValue(ExpressionSyntax value, ExpressionSyntax source) => value switch
    {
        ParenthesizedExpressionSyntax parenthesized => IsStringValue(parenthesized.Expression, source),
        LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.StringLiteralExpression),
        InterpolatedStringExpressionSyntax => true,
        InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: NameofKeyword } } => true,
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: ToStringMethodName } } => true,
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: KeyMemberName } => !KeyedByOtherType(source),
        MemberAccessExpressionSyntax member => StringMembers.Contains(member.Name.Identifier.ValueText),
        _ => false,
    };

    static bool KeyedByOtherType(ExpressionSyntax source) => source switch
    {
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: GroupByMethodName } group } grouping =>
            grouping.ArgumentList.Arguments.FirstOrDefault() is not { } keySelector || !ShowsString(keySelector.Expression, group.Expression),
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: SelectMethodName or SelectManyMethodName } } projection =>
            projection.ArgumentList.DescendantNodes().OfType<ArgumentSyntax>()
                .FirstOrDefault(element => element is { NameColon.Name.Identifier.ValueText: KeyMemberName, Parent: TupleExpressionSyntax }) is { } keyElement
            && !IsStringValue(keyElement.Expression, projection),
        IdentifierNameSyntax name => DeclaredType(source, name.Identifier.ValueText) switch
        {
            GenericNameSyntax { TypeArgumentList.Arguments: [var key, _] } => !IsString(key),
            GenericNameSyntax { TypeArgumentList.Arguments: [var element] } => ElementKeyedByOtherType(element),
            ArrayTypeSyntax array => ElementKeyedByOtherType(array.ElementType),
            _ => false,
        },
        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => KeyedByOtherType(member.Name),
        _ => false,
    };

    static bool ElementKeyedByOtherType(TypeSyntax element) => element switch
    {
        GenericNameSyntax { Identifier.ValueText: KeyValuePairTypeName or GroupingTypeName, TypeArgumentList.Arguments: [var key, ..] } => !IsString(key),
        TupleTypeSyntax tuple => tuple.Elements.FirstOrDefault(item => item.Identifier.ValueText == KeyMemberName) is not { } keyItem || !IsString(keyItem.Type),
        _ => true,
    };

    static TypeSyntax? DeclaredType(SyntaxNode site, string name) => site.SyntaxTree.GetRoot().DescendantNodes().Select(node => node switch
    {
        VariableDeclaratorSyntax declarator when declarator.Identifier.ValueText == name && declarator.Parent is VariableDeclarationSyntax declaration =>
            declaration.Type.IsVar && declarator.Initializer?.Value is ObjectCreationExpressionSyntax creation ? creation.Type : declaration.Type,
        PropertyDeclarationSyntax property when property.Identifier.ValueText == name => property.Type,
        ParameterSyntax parameter when parameter.Identifier.ValueText == name => parameter.Type,
        _ => null,
    }).FirstOrDefault(type => type is not null);

    static bool MembershipList(ArrayTypeSyntax array)
    {
        if (!IsString(array.ElementType)) return false;
        string[] names = array.Parent switch
        {
            VariableDeclarationSyntax { Parent: FieldDeclarationSyntax } declaration => [.. declaration.Variables.Select(variable => variable.Identifier.ValueText)],
            PropertyDeclarationSyntax property => [property.Identifier.ValueText],
            ParameterSyntax { Parent.Parent: RecordDeclarationSyntax } parameter => [parameter.Identifier.ValueText],
            _ => [],
        };
        return names.Length > 0 && array.SyntaxTree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Any(invocation => MembershipTest(invocation) is { } list && names.Contains(list));
    }

    static string? MembershipTest(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: ArrayTypeName } } access
            when MembershipMethods.Contains(access.Name.Identifier.ValueText) =>
            invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression is IdentifierNameSyntax list ? list.Identifier.ValueText : null,
        MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax list } access when MembershipMethods.Contains(access.Name.Identifier.ValueText) =>
            list.Identifier.ValueText,
        _ => null,
    };
}

static class Scanner
{
    static readonly CSharpParseOptions ParseOptions = CSharpParseOptions.Default
        .WithLanguageVersion(LanguageVersion.Preview)
        .WithDocumentationMode(DocumentationMode.None)
        .WithFeatures([new("FileBasedProgram", "true")]);

    public static FileScan Scan(string repo, string root)
    {
        var edge = EdgeFiles.Read(repo);
        var files = Repository.Files(repo, root).AsParallel().AsOrdered().Select(path => Scan(root, path, FileKinds.Of(path, edge))).ToList();
        return new FileScan([.. files.SelectMany(file => file.Findings)], [.. files.SelectMany(file => file.Unparsed)]);
    }

    static FileScan Scan(string root, string path, FileKind kind)
    {
        var text = File.ReadAllText(Path.Combine(root, path));
        var lines = text.Split('\n');
        var findings = new List<Finding>();
        var unparsed = new List<string>();
        foreach (var unit in CodeUnits.Of(path, text))
        {
            var tree = CSharpSyntaxTree.ParseText(unit.Text, ParseOptions);
            if (tree.GetDiagnostics().FirstOrDefault(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error) is { } error)
                unparsed.Add($"{path}({error.Location.GetLineSpan().StartLinePosition.Line + unit.FirstLine + 1}): {error.GetMessage(CultureInfo.InvariantCulture)}");
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (Conventions.Of(node, kind) is not { } site) continue;
                var line = tree.GetLineSpan(new(site.Position, 0)).StartLinePosition.Line + unit.FirstLine;
                findings.Add(new Finding(path, site.Rule, line, lines[line].Trim()));
            }
        }
        return new FileScan(findings, unparsed);
    }
}

sealed record FileScan(List<Finding> Findings, List<string> Unparsed);

static class Commands
{
    const string DefaultBaseline = "tools/convention-baseline.tsv";
    const string RuleSummary = """
        Each rule of a file has at most its count in the baseline:
          tuple           a tuple type, a tuple outside a deconstruction, or an anonymous type, in place of a named record
          name            a one-letter name other than a for counter, a lambda parameter or a type parameter
          number          a numeric literal in place of a named constant
          string-literal  a string literal compared, switched on or used as a key, in place of a named constant
          string-key      a string-keyed dictionary, set or list, a string array a membership test reads, a
                          ToDictionary, ToHashSet or ToLookup by a string, or a StringComparer, in FellowshipSim.Core
                          or FellowshipSim.Engine outside the files of tools/conventions-edge.tsv
        """;
    const string ProjectHeading = "Project";
    const string TotalHeading = "Total";
    const string RootProject = ".";
    const int CellPadding = 2;
    static readonly string[] ProjectFolders = ["src", "tests", "benchmarks"];

    public static int Count(string repo, Options options)
    {
        var root = Path.GetFullPath(options.Value(Options.Root) ?? repo);
        var sites = options.Value(Options.Sites);
        Rule? shownRule = sites is null or Rules.All ? null : Rules.Parse(sites);
        var scan = Scanner.Scan(repo, root);
        var findings = scan.Findings;
        var rules = Enum.GetValues<Rule>();
        var projects = findings.GroupBy(finding => Project(finding.Path)).OrderBy(group => group.Key, StringComparer.Ordinal);
        var rows = projects.Select(group => Row(group.Key, rules, group)).ToList();
        rows.Add(Row(TotalHeading, rules, findings));
        PrintTable([ProjectHeading, .. rules.Select(Rules.NameOf), TotalHeading], rows);

        if (sites is not null)
        {
            var shown = findings.Where(finding => shownRule is null || finding.Rule == shownRule);
            Console.WriteLine();
            foreach (var finding in shown) Console.WriteLine($"{finding.Path}({finding.Line + 1}): {Rules.NameOf(finding.Rule)}: {finding.Text}");
        }
        foreach (var error in scan.Unparsed) Console.WriteLine($"warning: {error}. The file's sites may be misread.");
        return 0;
    }

    public static int Check(string repo, Options options)
    {
        var baselinePath = Path.Combine(repo, options.Value(Options.Baseline) ?? DefaultBaseline);
        var baselineName = Path.GetRelativePath(repo, baselinePath).Replace('\\', '/');
        var exists = File.Exists(baselinePath);
        var baseline = exists ? ReadBaseline(baselinePath) : [];
        var findings = Scanner.Scan(repo, repo).Findings;
        var counts = findings.CountBy(finding => new FileRule(finding.Path, finding.Rule)).ToDictionary();

        if (options.Flag(Options.Update))
        {
            var updated = new Dictionary<FileRule, int>();
            foreach (var (key, count) in counts)
            {
                var limit = exists ? Math.Min(count, baseline.GetValueOrDefault(key)) : count;
                if (limit > 0) updated[key] = limit;
            }
            WriteBaseline(baselinePath, updated);
            Console.WriteLine($"{baselineName}: {updated.Count} rows, {updated.Values.Sum()} sites.");
            baseline = updated;
        }

        var over = Ordered(counts.Where(entry => entry.Value > baseline.GetValueOrDefault(entry.Key)));
        var under = Ordered(baseline.Where(entry => counts.GetValueOrDefault(entry.Key) < entry.Value));
        if (over.Count > 0)
        {
            Console.WriteLine(RuleSummary);
            Console.WriteLine($"These files have more sites than {baselineName} allows:");
            foreach (var (key, count) in over)
            {
                Console.WriteLine($"{key.Path}: {Rules.NameOf(key.Rule)} {count}, baseline {baseline.GetValueOrDefault(key)}");
                foreach (var finding in findings.Where(finding => finding.Path == key.Path && finding.Rule == key.Rule))
                    Console.WriteLine($"{finding.Path}({finding.Line + 1}): {finding.Text}");
            }
        }
        if (under.Count > 0)
        {
            if (over.Count > 0) Console.WriteLine();
            Console.WriteLine($"These files have fewer sites than {baselineName} has for them. Run `dotnet run tools/conventions.cs -- check --update` to lower the baseline:");
            foreach (var (key, limit) in under)
                Console.WriteLine($"{key.Path}: {Rules.NameOf(key.Rule)} {counts.GetValueOrDefault(key)}, baseline {limit}");
        }
        if (over.Count == 0 && under.Count == 0) Console.WriteLine($"No file has more or fewer sites than {baselineName}.");
        return over.Count > 0 || under.Count > 0 ? 1 : 0;
    }

    static List<KeyValuePair<FileRule, int>> Ordered(IEnumerable<KeyValuePair<FileRule, int>> entries) =>
        [.. entries.OrderBy(entry => entry.Key.Path, StringComparer.Ordinal).ThenBy(entry => entry.Key.Rule)];

    static Dictionary<FileRule, int> ReadBaseline(string path) =>
        File.ReadAllLines(path).Where(line => line.Length > 0).Select(line => line.Split('\t') switch
        {
            [var file, var rule, var count] => KeyValuePair.Create(new FileRule(file, Rules.Parse(rule)), int.Parse(count, CultureInfo.InvariantCulture)),
            _ => throw new ConventionToolException($"{path}: \"{line}\" is not a path, a rule and a count."),
        }).ToDictionary();

    static void WriteBaseline(string path, Dictionary<FileRule, int> rows) =>
        File.WriteAllText(path, string.Concat(Ordered(rows).Select(row => $"{row.Key.Path}\t{Rules.NameOf(row.Key.Rule)}\t{row.Value}\n")),
            new UTF8Encoding(false));

    static string Project(string path) => path.Split('/') switch
    {
        [var folder, var project, _, ..] when ProjectFolders.Contains(folder) => $"{folder}/{project}",
        [var folder, _, ..] => folder,
        _ => RootProject,
    };

    static string[] Row(string heading, Rule[] rules, IEnumerable<Finding> findings)
    {
        var counts = findings.CountBy(finding => finding.Rule).ToDictionary();
        return [heading, .. rules.Select(rule => Number(counts.GetValueOrDefault(rule))), Number(counts.Values.Sum())];
    }

    static string Number(int count) => count.ToString("N0", CultureInfo.InvariantCulture);

    static void PrintTable(string[] header, List<string[]> rows)
    {
        var widths = header.Select((heading, column) => Math.Max(heading.Length, rows.Max(row => row[column].Length))).ToArray();
        string Line(string[] cells) =>
            "| " + string.Join(" | ", cells.Select((cell, column) => column == 0 ? cell.PadRight(widths[column]) : cell.PadLeft(widths[column]))) + " |";
        Console.WriteLine(Line(header));
        Console.WriteLine("|" + string.Join("|", widths.Select((width, column) =>
            column == 0 ? new string('-', width + CellPadding) : new string('-', width + 1) + ":")) + "|");
        foreach (var row in rows) Console.WriteLine(Line(row));
    }
}
