#:sdk Microsoft.NET.Sdk.Web
#:package Microsoft.CodeAnalysis.CSharp@5.12.0
#:property ManagePackageVersionsCentrally=false
#:property PublishAot=false
#:property ImplicitUsings=disable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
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
    Var,
}

enum Form
{
    TupleType,
    TupleExpression,
    AnonymousType,
    SpelledTuple,
    TupleFactory,
    TupleItem,
    PairFactory,
    OneLetter,
    LetterAndDigits,
    TwoLetters,
    DigitEnd,
    ShortFirstSegment,
    Literal,
    Compared,
    Switched,
    Keyed,
    JsonWriter,
    JsonReader,
    FilePath,
    Route,
    EnvironmentVariable,
    CollectionKey,
    Repeated,
    KeyType,
    Comparer,
    KeyingCall,
    MembershipArray,
    StringFunction,
    ExplicitType,
    Declarators,
    LiteralType,
}

enum CodeShape
{
    Members,
    Block,
    Statement,
}

enum AttributeValue
{
    Text,
    Code,
    Type,
}

enum EdgeCheck
{
    Warn,
    Fail,
}

readonly record struct Site(Form Form, int Position);

readonly record struct Finding(string Path, Form Form, int Line, string Text)
{
    public Rule Rule => Forms.RuleOf(Form);
}

readonly record struct FileRule(string Path, Rule Rule);

readonly record struct FileKind(bool TestData, bool Keyed, bool Exempt, bool Razor);

readonly record struct CodeUnit(string Text, int FirstLine, bool Markup);

readonly record struct EdgeFile(string Path, int Line);

readonly record struct SourceFile(string Path, string Text);

readonly record struct LiteralUse(string Value, int Line);

readonly record struct TagEnd(int End, bool Opens);

readonly record struct MarkupSpan(int End, bool Template);

sealed class ConventionToolException(string message) : Exception(message);

static class ConventionTool
{
    const string UsageText = """
        Usage: dotnet run tools/conventions.cs -- <command> [options]

          count [--root <dir>] [--sites <rule, or all>]
          check [--baseline tools/convention-baseline.tsv] [--update]
          baseline [--baseline tools/convention-baseline.tsv]

        Rules:
        """;
    const string CountCommand = "count";
    const string CheckCommand = "check";
    const string BaselineCommand = "baseline";
    const string RuleSeparator = ", ";
    const int UsageExitCode = 2;

    static string Usage => UsageText + string.Join(RuleSeparator, Enum.GetValues<Rule>().Select(Rules.NameOf));

    public static int Run(string[] args)
    {
        if (args is not [var command, .. var rest])
        {
            Console.Error.WriteLine(Usage);
            return UsageExitCode;
        }
        try
        {
            var options = ToolOptions.Parse(rest);
            var repo = Repository.Root();
            return command switch
            {
                CountCommand => Commands.Count(repo, options),
                CheckCommand => Commands.Check(repo, options),
                BaselineCommand => Commands.FirstBaseline(repo, options),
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
        Rule.Var => "var",
        _ => throw new UnreachableException(),
    };

    public static Rule Parse(string name) =>
        ByName.TryGetValue(name, out var rule) ? rule : throw new ConventionToolException($"No rule is named {name}.");
}

static class Forms
{
    public static Rule RuleOf(Form form) => form switch
    {
        Form.TupleType or Form.TupleExpression or Form.AnonymousType or Form.SpelledTuple or Form.TupleFactory or Form.TupleItem
            or Form.PairFactory => Rule.Tuple,
        Form.OneLetter or Form.LetterAndDigits or Form.TwoLetters or Form.DigitEnd or Form.ShortFirstSegment => Rule.Name,
        Form.Literal => Rule.Number,
        Form.KeyType or Form.Comparer or Form.KeyingCall or Form.MembershipArray or Form.StringFunction => Rule.StringKey,
        Form.ExplicitType or Form.Declarators or Form.LiteralType => Rule.Var,
        _ => Rule.StringLiteral,
    };

    public static string NameOf(Form form) => form switch
    {
        Form.TupleType => "tuple type",
        Form.TupleExpression => "tuple expression",
        Form.AnonymousType => "anonymous type",
        Form.SpelledTuple => "ValueTuple or Tuple type",
        Form.TupleFactory => "Tuple.Create",
        Form.TupleItem => "ItemN member",
        Form.PairFactory => "KeyValuePair.Create",
        Form.OneLetter => "one letter",
        Form.LetterAndDigits => "one letter and digits",
        Form.TwoLetters => "two letters, no word",
        Form.DigitEnd => "ends in a digit",
        Form.ShortFirstSegment => "first segment of one or two letters, no word",
        Form.Literal => "numeric literal",
        Form.Compared => "compared",
        Form.Switched => "switched on",
        Form.Keyed => "lookup key",
        Form.JsonWriter => "JSON property written",
        Form.JsonReader => "JSON text read",
        Form.FilePath => "file or folder name",
        Form.Route => "route",
        Form.EnvironmentVariable => "environment variable",
        Form.CollectionKey => "collection key",
        Form.Repeated => "repeated",
        Form.KeyType => "string-keyed type",
        Form.Comparer => "StringComparer",
        Form.KeyingCall => "keyed by a string",
        Form.MembershipArray => "string array membership",
        Form.StringFunction => "Func of a string",
        Form.ExplicitType => "explicit type",
        Form.Declarators => "several declarators",
        Form.LiteralType => "numeric literal of another type",
        _ => throw new UnreachableException(),
    };
}

sealed class ToolOptions
{
    public const string Root = "root";
    public const string Sites = "sites";
    public const string Baseline = "baseline";
    public const string Update = "update";
    const string Prefix = "--";

    static readonly HashSet<string> ValueNames = [Root, Sites, Baseline];

    readonly Dictionary<string, string> values = [];
    readonly HashSet<string> flags = [];

    public static ToolOptions Parse(string[] args)
    {
        var options = new ToolOptions();
        for (var index = 0; index < args.Length; index++)
        {
            var arg = args[index];
            if (!arg.StartsWith(Prefix, StringComparison.Ordinal)) throw new ConventionToolException($"Unexpected argument {arg}.");
            var name = arg[Prefix.Length..];
            if (name is Update) options.flags.Add(name);
            else if (!ValueNames.Contains(name)) throw new ConventionToolException($"Unknown option {arg}.");
            else if (index + 1 < args.Length) options.values[name] = args[++index];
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
    const string GitCommand = "git";
    const string RevParse = "rev-parse";
    const string ShowTopLevel = "--show-toplevel";
    const string ListFiles = "ls-files";
    const string NullSeparated = "-z";

    static readonly string[] Extensions = [CSharpExtension, RazorExtension];
    static readonly string[] ExcludedFolders = ["Generated", "obj", "bin", "node_modules", ".git"];

    public static string Root() => Git(Directory.GetCurrentDirectory(), RevParse, ShowTopLevel).Trim();

    public static List<string> Files(string repo, string root) =>
        string.Equals(Path.GetFullPath(repo), Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase)
            ? [.. Git(repo, ListFiles, NullSeparated).Split('\0', StringSplitOptions.RemoveEmptyEntries).Where(Included).Order(StringComparer.Ordinal)]
            : [.. Directory.EnumerateFiles(root, AnyFile, SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
                .Where(Included)
                .Order(StringComparer.Ordinal)];

    static bool Included(string path) =>
        Extensions.Contains(Path.GetExtension(path)) && !path.Split('/').Any(ExcludedFolders.Contains);

    static string Git(string directory, params string[] args)
    {
        var start = new ProcessStartInfo(GitCommand) { RedirectStandardOutput = true, WorkingDirectory = directory, StandardOutputEncoding = Encoding.UTF8 };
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
        return [.. NumberedLine.Read(path).Select(line => line.Text.Split('\t') switch
        {
            [var path, var reason] when path.Length > 0 && reason.Length > 0 => new EdgeFile(path, line.Number),
            _ => throw new ConventionToolException($"{DefaultPath}({line.Number}): \"{line.Text}\" is not a path, a tab and a reason."),
        })];
    }
}

static class Words
{
    public const string DefaultPath = "tools/conventions-words.tsv";

    public static HashSet<string> Read(string repo)
    {
        return [.. NumberedLine.Read(Path.Combine(repo, DefaultPath)).Select(line => line.Text.Split('\t') switch
        {
            [var name, var reason] when name.Length == Conventions.ShortNameLength && name.All(char.IsAsciiLetterLower) && reason.Length > 0 => name,
            _ => throw new ConventionToolException(
                $"{DefaultPath}({line.Number}): \"{line.Text}\" is not a name of two lower-case letters, a tab and a reason."),
        })];
    }
}

readonly record struct NumberedLine(string Text, int Number)
{
    public static IEnumerable<NumberedLine> Read(string path) =>
        File.Exists(path)
            ? File.ReadAllLines(path).Select((line, index) => new NumberedLine(line, index + 1)).Where(line => line.Text.Length > 0)
            : [];
}

static class FileKinds
{
    const string TestsFolder = "tests/";
    static readonly string[] KeyedFolders = ["src/FellowshipSim.Core/", "src/FellowshipSim.Engine/"];

    public static bool InKeyedFolder(string path) => KeyedFolders.Any(folder => path.StartsWith(folder, StringComparison.Ordinal));

    public static FileKind Of(string path, List<EdgeFile> edge) => new(
        path.StartsWith(TestsFolder, StringComparison.Ordinal),
        InKeyedFolder(path),
        edge.Any(file => file.Path == path),
        Path.GetExtension(path) is Repository.RazorExtension);
}

static class CodeUnits
{
    public static List<CodeUnit> Of(string path, string text, ComponentParameters parameters, List<string> problems) =>
        Path.GetExtension(path) is Repository.CSharpExtension ? [new CodeUnit(text, 0, false)] : RazorReader.Units(path, text, parameters, problems);
}

static class RazorText
{
    public const char Transition = '@';
    public const char TagOpening = '<';
    public const char TagClosing = '>';
    public const char EndTag = '/';
    public const char ExpressionOpening = '(';
    public const char BlockOpening = '{';
    public const char IndexOpening = '[';
    public const char Quote = '"';
    public const char Apostrophe = '\'';
    public const char Equal = '=';
    public const char MemberAccess = '.';
    public const char Underscore = '_';
    public const char DirectiveSeparator = ':';
    public const string EscapedTransition = "@@";
    public const string ExplicitExpression = "@(";
    public const string TextLine = "@:";
    public const string Template = "@<";
    public const string CommentOpening = "@*";
    public const string CommentClosing = "*@";
    public const string HtmlCommentOpening = "<!--";
    public const string HtmlCommentClosing = "-->";
    public const string NullConditionalAccess = "?.";
    public const string SelfClosing = "/>";
    const string TagClosingText = ">";

    public static char At(string text, int position) => position < text.Length ? text[position] : '\0';

    public static bool Starts(string text, int position, string value) =>
        position + value.Length <= text.Length && string.CompareOrdinal(text, position, value, 0, value.Length) == 0;

    public static int After(string text, int position, string closing)
    {
        var at = text.IndexOf(closing, position + 1, StringComparison.Ordinal);
        return at < 0 ? text.Length : at + closing.Length;
    }

    public static int AfterTag(string text, int position) => After(text, position, TagClosingText);

    public static int LineEnd(string text, int position)
    {
        var end = text.IndexOf('\n', position);
        return end < 0 ? text.Length : end;
    }

    public static int LineOf(string text, int position) => text.AsSpan(0, position).Count('\n');

    public static int SkipWhitespace(string text, int position)
    {
        while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
        return position;
    }

    public static bool IdentifierStart(char character) => char.IsLetter(character) || character is Underscore;

    public static int IdentifierEnd(string text, int position)
    {
        while (char.IsLetterOrDigit(At(text, position)) || At(text, position) is Underscore) position++;
        return position;
    }

    public static bool InWord(string text, int position) => position > 0 && char.IsLetterOrDigit(text[position - 1]);

    public static int TagNameEnd(string text, int position)
    {
        while (char.IsLetterOrDigit(At(text, position)) || At(text, position) is '-' or DirectiveSeparator or MemberAccess or Underscore) position++;
        return position;
    }

    public static int AttributeNameEnd(string text, int position)
    {
        while (position < text.Length && !char.IsWhiteSpace(text[position]) && text[position] is not Equal and not TagClosing
            && !Starts(text, position, SelfClosing)) position++;
        return position;
    }

    public static string? ComponentName(string tag)
    {
        var name = tag[(tag.LastIndexOf(MemberAccess) + 1)..];
        return name.Length > 0 && char.IsUpper(name[0]) ? name : null;
    }

    public static int ImplicitEnd(string text, int start)
    {
        var position = IdentifierEnd(text, start);
        while (true)
        {
            var current = At(text, position);
            if (current is ExpressionOpening or IndexOpening) position = CSharpText.Balanced(text, position);
            else if (current is MemberAccess && IdentifierStart(At(text, position + 1))) position = IdentifierEnd(text, position + 1);
            else if (Starts(text, position, NullConditionalAccess) && IdentifierStart(At(text, position + NullConditionalAccess.Length)))
                position = IdentifierEnd(text, position + NullConditionalAccess.Length);
            else return position;
        }
    }

    public static int QuotedEnd(string text, int start)
    {
        var quote = text[start];
        var position = start + 1;
        while (position < text.Length && text[position] != quote)
            position = Starts(text, position, ExplicitExpression) ? CSharpText.Balanced(text, position + 1) : position + 1;
        return position;
    }

    public static int UnquotedEnd(string text, int start)
    {
        var position = start;
        while (position < text.Length && !char.IsWhiteSpace(text[position]) && text[position] is not TagClosing && !Starts(text, position, SelfClosing))
            position = Starts(text, position, ExplicitExpression) ? CSharpText.Balanced(text, position + 1) : position + 1;
        return position;
    }
}

static class CSharpText
{
    static readonly HashSet<SyntaxKind> Openings = [SyntaxKind.OpenBraceToken, SyntaxKind.OpenParenToken, SyntaxKind.OpenBracketToken];
    static readonly HashSet<SyntaxKind> Closings = [SyntaxKind.CloseBraceToken, SyntaxKind.CloseParenToken, SyntaxKind.CloseBracketToken];

    public static bool Opens(SyntaxKind kind) => Openings.Contains(kind);
    public static bool Closes(SyntaxKind kind) => Closings.Contains(kind);

    public static SyntaxToken Token(string text, int position, out int start)
    {
        var token = SyntaxFactory.ParseToken(text, position);
        start = position + token.SpanStart - token.FullSpan.Start;
        return token;
    }

    public static int Balanced(string text, int start)
    {
        var depth = 0;
        var position = start;
        while (true)
        {
            var token = Token(text, position, out var tokenStart);
            var kind = token.Kind();
            if (kind is SyntaxKind.EndOfFileToken) return text.Length;
            position = tokenStart + token.Span.Length;
            if (Opens(kind)) depth++;
            else if (Closes(kind) && --depth == 0) return position;
        }
    }
}

sealed class RazorReader
{
    const string MembersOpening = "partial class RazorCode ";
    const string BlockOpening = "partial class RazorCode { async void Markup() ";
    const string StatementOpening = "partial class RazorCode { async void Markup() { ";
    const string ExpressionOpening = "partial class RazorCode { async void Markup() => ";
    const string BlockClosing = " }";
    const string StatementClosing = " } }";
    const string ExpressionClosing = "; }";
    const string TemplateValue = "null";
    const string CodeDirective = "code";
    const string FunctionsDirective = "functions";
    const string UsingKeyword = "using";
    const string AwaitKeyword = "await";
    const string TypeParameterDirective = "typeparam";

    static readonly HashSet<string> StatementKeywords = ["if", "for", "foreach", "while", "switch", "lock", "do", "try", UsingKeyword];
    static readonly HashSet<string> Directives =
        ["page", "inject", "inherits", "implements", "layout", "namespace", TypeParameterDirective, "attribute", "rendermode", "preservewhitespace", "model", UsingKeyword];
    static readonly HashSet<string> TextDirectives = ["formname"];
    static readonly HashSet<string> TextDirectiveSuffixes = ["format", "event"];
    static readonly HashSet<string> VoidElements = ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"];
    static readonly HashSet<SyntaxKind> StatementEnds =
        [SyntaxKind.None, SyntaxKind.SemicolonToken, SyntaxKind.OpenBraceToken, SyntaxKind.CloseBraceToken, SyntaxKind.ColonToken, SyntaxKind.ElseKeyword];
    static readonly HashSet<SyntaxKind> Continuations = [SyntaxKind.ElseKeyword, SyntaxKind.CatchKeyword, SyntaxKind.FinallyKeyword];

    readonly string path;
    readonly string text;
    readonly ComponentParameters parameters;
    readonly List<CodeUnit> units = [];
    readonly List<string> problems;

    RazorReader(string path, string text, ComponentParameters parameters, List<string> problems)
    {
        this.path = path;
        this.text = text;
        this.parameters = parameters;
        this.problems = problems;
    }

    public static List<CodeUnit> Units(string path, string text, ComponentParameters parameters, List<string> problems)
    {
        var reader = new RazorReader(path, text, parameters, problems);
        reader.Markup(0, text.Length, true);
        return reader.units;
    }

    public static IEnumerable<string> TypeParameters(string text) =>
        text.Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith(RazorText.Transition + TypeParameterDirective, StringComparison.Ordinal))
            .Select(line => line[(TypeParameterDirective.Length + 1)..].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "")
            .Where(name => name.Length > 0);

    void Markup(int start, int end, bool tags)
    {
        var position = start;
        while (position < end) position = MarkupStep(position, tags);
    }

    int MarkupStep(int position, bool tags)
    {
        if (RazorText.Starts(text, position, RazorText.CommentOpening)) return RazorText.After(text, position, RazorText.CommentClosing);
        if (RazorText.Starts(text, position, RazorText.HtmlCommentOpening)) return RazorText.After(text, position, RazorText.HtmlCommentClosing);
        if (RazorText.Starts(text, position, RazorText.EscapedTransition)) return position + RazorText.EscapedTransition.Length;
        var current = text[position];
        if (current is RazorText.Transition && !RazorText.InWord(text, position)) return Transition(position);
        if (tags && current is RazorText.TagOpening && RazorText.At(text, position + 1) is RazorText.EndTag) return RazorText.AfterTag(text, position);
        if (tags && current is RazorText.TagOpening && char.IsLetter(RazorText.At(text, position + 1))) return Tag(position).End;
        return position + 1;
    }

    int Element(int start)
    {
        var depth = 0;
        var position = start;
        while (position < text.Length)
        {
            var opening = RazorText.At(text, position) is RazorText.TagOpening;
            if (opening && RazorText.At(text, position + 1) is RazorText.EndTag)
            {
                position = RazorText.AfterTag(text, position);
                if (--depth <= 0) return position;
            }
            else if (opening && char.IsLetter(RazorText.At(text, position + 1)))
            {
                var tag = Tag(position);
                position = tag.End;
                if (tag.Opens) depth++;
                if (depth == 0) return position;
            }
            else position = MarkupStep(position, true);
        }
        return position;
    }

    int Transition(int position)
    {
        var next = position + 1;
        var current = RazorText.At(text, next);
        if (current is RazorText.ExpressionOpening)
        {
            var end = CSharpText.Balanced(text, next);
            AddExpression(next, end);
            return end;
        }
        if (current is RazorText.BlockOpening) return Code(next, CodeShape.Block);
        if (!RazorText.IdentifierStart(current)) return next;
        var wordEnd = RazorText.IdentifierEnd(text, next);
        var word = text[next..wordEnd];
        var following = RazorText.SkipWhitespace(text, wordEnd);
        if (word is CodeDirective or FunctionsDirective && RazorText.At(text, following) is RazorText.BlockOpening) return Code(following, CodeShape.Members);
        if (StatementKeywords.Contains(word) && (word is not UsingKeyword || RazorText.At(text, following) is RazorText.ExpressionOpening))
            return Code(next, CodeShape.Statement);
        if (Directives.Contains(word)) return RazorText.LineEnd(text, next);
        var expressionEnd = RazorText.ImplicitEnd(text, word is AwaitKeyword ? following : next);
        AddExpression(next, expressionEnd);
        return expressionEnd;
    }

    TagEnd Tag(int start)
    {
        var nameEnd = RazorText.TagNameEnd(text, start + 1);
        var name = text[(start + 1)..nameEnd];
        var component = RazorText.ComponentName(name);
        var position = nameEnd;
        var selfClosing = false;
        while (position < text.Length && text[position] is not RazorText.TagClosing)
        {
            if (RazorText.Starts(text, position, RazorText.SelfClosing))
            {
                selfClosing = true;
                position++;
            }
            else if (char.IsWhiteSpace(text[position])) position++;
            else position = Attribute(component, position);
        }
        return new TagEnd(Math.Min(position + 1, text.Length), !selfClosing && !VoidElements.Contains(name.ToLowerInvariant()));
    }

    int Attribute(string? component, int start)
    {
        var nameEnd = RazorText.AttributeNameEnd(text, start);
        if (nameEnd == start) return start + 1;
        var attribute = text[start..nameEnd];
        var position = RazorText.SkipWhitespace(text, nameEnd);
        if (RazorText.At(text, position) is not RazorText.Equal) return nameEnd;
        position = RazorText.SkipWhitespace(text, position + 1);
        var quoted = RazorText.At(text, position) is RazorText.Quote or RazorText.Apostrophe;
        var valueStart = quoted ? position + 1 : position;
        var valueEnd = quoted ? RazorText.QuotedEnd(text, position) : RazorText.UnquotedEnd(text, position);
        Value(component, attribute, valueStart, valueEnd);
        return quoted ? Math.Min(valueEnd + 1, text.Length) : valueEnd;
    }

    void Value(string? component, string attribute, int start, int end)
    {
        switch (ValueOf(component, attribute))
        {
            case AttributeValue.Code when component is null || attribute[0] is RazorText.Transition || !NumberValue(text[start..end]):
                AddExpression(RazorText.At(text, start) is RazorText.Transition ? start + 1 : start, end);
                break;
            case AttributeValue.Text:
                Markup(start, end, false);
                break;
        }
    }

    static bool NumberValue(string value) =>
        SyntaxFactory.ParseExpression(value.Trim()) is { ContainsDiagnostics: false } expression && expression switch
        {
            LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.NumericLiteralExpression),
            PrefixUnaryExpressionSyntax { Operand: LiteralExpressionSyntax literal } => literal.IsKind(SyntaxKind.NumericLiteralExpression),
            _ => false,
        };

    AttributeValue ValueOf(string? component, string attribute)
    {
        if (attribute[0] is RazorText.Transition)
        {
            var directive = attribute[1..];
            var markup = directive.Split(RazorText.DirectiveSeparator) is [_, var suffix] ? TextDirectiveSuffixes.Contains(suffix) : TextDirectives.Contains(directive);
            return markup ? AttributeValue.Text : AttributeValue.Code;
        }
        return component is null ? AttributeValue.Text : parameters.Of(component, attribute);
    }

    MarkupSpan CodeMarkup(int position, SyntaxKind previous)
    {
        if (RazorText.Starts(text, position, RazorText.CommentOpening)) return new(RazorText.After(text, position, RazorText.CommentClosing), false);
        if (RazorText.Starts(text, position, RazorText.Template)) return new(Element(position + 1), true);
        if (!StatementEnds.Contains(previous)) return new(position, false);
        if (RazorText.Starts(text, position, RazorText.TextLine))
        {
            var end = RazorText.LineEnd(text, position);
            Markup(position + RazorText.TextLine.Length, end, true);
            return new(end, false);
        }
        if (RazorText.At(text, position) is RazorText.TagOpening && char.IsLetter(RazorText.At(text, position + 1))) return new(Element(position), false);
        if (RazorText.At(text, position) is RazorText.Transition
            && (RazorText.IdentifierStart(RazorText.At(text, position + 1)) || RazorText.At(text, position + 1) is RazorText.ExpressionOpening))
            return new(Transition(position), false);
        return new(position, false);
    }

    int Code(int start, CodeShape shape)
    {
        var code = text.ToCharArray();
        var position = start;
        var depth = 0;
        var previous = SyntaxKind.None;
        var first = SyntaxKind.None;
        while (true)
        {
            var markupStart = RazorText.SkipWhitespace(text, position);
            var markup = CodeMarkup(markupStart, previous);
            var token = CSharpText.Token(text, markupStart, out var tokenStart);
            if (markup.End == markupStart && tokenStart > markupStart)
            {
                markupStart = tokenStart;
                markup = CodeMarkup(markupStart, previous);
            }
            if (markup.End > markupStart)
            {
                Blank(code, markupStart, markup.End - markupStart, markup.Template);
                position = markup.End;
                previous = markup.Template ? SyntaxKind.NullKeyword : SyntaxKind.SemicolonToken;
                continue;
            }
            var kind = token.Kind();
            if (kind is SyntaxKind.EndOfFileToken)
            {
                problems.Add($"{path}({RazorText.LineOf(text, start) + 1}): a Razor code block has no end");
                return text.Length;
            }
            position = tokenStart + token.Span.Length;
            if (first is SyntaxKind.None) first = kind;
            if (CSharpText.Opens(kind)) depth++;
            else if (CSharpText.Closes(kind)) depth--;
            var ends = depth == 0 && (kind is SyntaxKind.CloseBraceToken || kind is SyntaxKind.SemicolonToken && shape is CodeShape.Statement);
            if (ends && (shape is not CodeShape.Statement || kind is SyntaxKind.SemicolonToken || !Continues(position, first)))
                return AddCode(code, start, position, shape);
            previous = kind;
        }
    }

    bool Continues(int position, SyntaxKind first)
    {
        var kind = CSharpText.Token(text, position, out _).Kind();
        return Continuations.Contains(kind) || first is SyntaxKind.DoKeyword && kind is SyntaxKind.WhileKeyword;
    }

    static void Blank(char[] code, int start, int length, bool template)
    {
        foreach (ref var character in code.AsSpan(start, length))
            if (!char.IsWhiteSpace(character)) character = ' ';
        if (template && length >= TemplateValue.Length) TemplateValue.CopyTo(code.AsSpan(start));
    }

    int AddCode(char[] code, int start, int end, CodeShape shape)
    {
        var body = new string(code, start, end - start);
        var unit = shape switch
        {
            CodeShape.Members => MembersOpening + body,
            CodeShape.Block => BlockOpening + body + BlockClosing,
            _ => StatementOpening + body + StatementClosing,
        };
        units.Add(new CodeUnit(unit, RazorText.LineOf(text, start), shape is not CodeShape.Members));
        return end;
    }

    void AddExpression(int start, int end)
    {
        if (end <= start || string.IsNullOrWhiteSpace(text[start..end])) return;
        units.Add(new CodeUnit(ExpressionOpening + text[start..end] + ExpressionClosing, RazorText.LineOf(text, start), true));
    }
}

sealed class ComponentParameters
{
    const string FrameworkAssemblies = "Microsoft.AspNetCore.Components*.dll";
    const char GenericArity = '`';
    const string ParameterAttributeName = nameof(Microsoft.AspNetCore.Components.ParameterAttribute);
    const string AttributeSuffix = nameof(Attribute);

    static readonly string ParameterName = ParameterAttributeName[..^AttributeSuffix.Length];

    readonly Dictionary<string, Dictionary<string, AttributeValue>> components = new(StringComparer.Ordinal);

    public static readonly ComponentParameters None = new();

    public AttributeValue Of(string component, string attribute) =>
        components.TryGetValue(component, out var table) && table.TryGetValue(attribute, out var value) ? value : AttributeValue.Text;

    void Add(string component, string parameter, AttributeValue value)
    {
        if (!components.TryGetValue(component, out var table)) components[component] = table = new(StringComparer.OrdinalIgnoreCase);
        table[parameter] = value;
    }

    public static ComponentParameters Read(List<SourceFile> sources, CSharpParseOptions options)
    {
        var table = new ComponentParameters();
        table.AddFramework();
        foreach (var source in sources)
        {
            if (Path.GetExtension(source.Path) is Repository.RazorExtension)
            {
                var component = Path.GetFileNameWithoutExtension(source.Path);
                foreach (var name in RazorReader.TypeParameters(source.Text)) table.Add(component, name, AttributeValue.Type);
                foreach (var unit in RazorReader.Units(source.Path, source.Text, None, []))
                    table.AddDeclared(CSharpSyntaxTree.ParseText(unit.Text, options).GetRoot(), component);
            }
            else if (source.Text.Contains(ParameterName, StringComparison.Ordinal))
                table.AddDeclared(CSharpSyntaxTree.ParseText(source.Text, options).GetRoot(), null);
        }
        return table;
    }

    void AddFramework()
    {
        var folder = Path.GetDirectoryName(typeof(Microsoft.AspNetCore.Components.IComponent).Assembly.Location)
            ?? throw new ConventionToolException("The ASP.NET Core framework folder is not found.");
        foreach (var file in Directory.EnumerateFiles(folder, FrameworkAssemblies))
        {
            var types = Assembly.Load(AssemblyName.GetAssemblyName(file)).GetExportedTypes()
                .Where(type => typeof(Microsoft.AspNetCore.Components.IComponent).IsAssignableFrom(type) && !type.IsAbstract);
            foreach (var type in types)
            {
                var component = type.Name.Split(GenericArity)[0];
                foreach (var argument in type.GetGenericArguments()) Add(component, argument.Name, AttributeValue.Type);
                foreach (var property in type.GetProperties().Where(property => property.IsDefined(typeof(Microsoft.AspNetCore.Components.ParameterAttribute), true)))
                    Add(component, property.Name, property.PropertyType == typeof(string) ? AttributeValue.Text : AttributeValue.Code);
            }
        }
    }

    void AddDeclared(SyntaxNode root, string? component)
    {
        foreach (var property in root.DescendantNodes().OfType<PropertyDeclarationSyntax>().Where(Parameter))
        {
            var owner = component ?? (property.Parent as BaseTypeDeclarationSyntax)?.Identifier.ValueText;
            if (owner is not null) Add(owner, property.Identifier.ValueText, Conventions.IsString(property.Type) ? AttributeValue.Text : AttributeValue.Code);
        }
    }

    static bool Parameter(PropertyDeclarationSyntax property) =>
        property.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => attribute.Name.ToString() is var name && (name == ParameterName || name == ParameterAttributeName));
}

static class Conventions
{
    public const int ShortNameLength = 2;
    public const int RepeatCount = 3;
    const double ExemptFactor = 2;
    const double ExemptFraction = 0.5;
    const int MostDeclarationSteps = 8;
    const string StringTypeName = nameof(String);
    const string StringComparerName = nameof(StringComparer);
    const string KeyMemberName = "Key";
    const string SelectMethodName = "Select";
    const string SelectManyMethodName = "SelectMany";
    const string KeyValuePairTypeName = "KeyValuePair";
    const string GroupingTypeName = "IGrouping";
    const string GroupByMethodName = "GroupBy";
    const string ToStringMethodName = nameof(ToString);
    const string NameofKeyword = "nameof";
    const string ArrayTypeName = nameof(Array);
    const string EqualsMethodName = nameof(Equals);
    const string ValueTupleTypeName = nameof(ValueTuple);
    const string TupleTypeName = nameof(Tuple);
    const string CreateMethodName = "Create";
    const string ItemMemberPrefix = "Item";
    const string FuncTypeName = "Func";
    const string AddMethodName = "Add";
    const string CountMemberName = "Count";
    const string ListTypeName = "List";
    const string RouteMethodPrefix = "Map";
    const string NavigateMethodName = "NavigateTo";
    const string EnvironmentTypeName = nameof(Environment);

    static readonly HashSet<string> ComparingMethods = [EqualsMethodName, "StartsWith", "EndsWith", "Contains", "Compare", "CompareOrdinal"];
    static readonly HashSet<string> LookupMethods =
        ["ContainsKey", "TryGetValue", "GetValueOrDefault", "TryAdd", "GetOrAdd", "AddOrUpdate", "Remove", "TryRemove", "GetProperty", "TryGetProperty"];
    static readonly HashSet<string> JsonWriterMethods =
        ["WriteString", "WriteNumber", "WriteBoolean", "WriteNull", "WriteStartObject", "WriteStartArray", "WritePropertyName", "WriteBase64String"];
    static readonly HashSet<string> JsonReaderMethods = ["ValueTextEquals", "NameEquals"];
    static readonly HashSet<string> FileTypes = [nameof(Path), nameof(File), nameof(Directory)];
    static readonly HashSet<string> FileObjects = [nameof(FileInfo), nameof(DirectoryInfo)];
    static readonly HashSet<string> EnvironmentMethods = [nameof(Environment.GetEnvironmentVariable), nameof(Environment.SetEnvironmentVariable)];
    static readonly HashSet<string> KeyedTypes =
    [
        "Dictionary", "IReadOnlyDictionary", "ConcurrentDictionary", "IDictionary", "FrozenDictionary", "ImmutableDictionary", "SortedDictionary",
        "SortedList", "OrderedDictionary", "ReadOnlyDictionary", "ILookup",
    ];
    static readonly HashSet<string> ListedTypes =
    [
        "HashSet", ListTypeName, "IReadOnlyList", "ISet", "IReadOnlySet", "FrozenSet", "ImmutableHashSet", "IList", "ImmutableArray",
        "IEnumerable", "ICollection", "IReadOnlyCollection", "SortedSet", "Queue", "Stack", "LinkedList", "ImmutableList",
    ];
    static readonly HashSet<string> KeyingMethods =
        ["ToDictionary", "ToHashSet", "ToLookup", "ToFrozenDictionary", "ToFrozenSet", "ToImmutableDictionary", "ToImmutableHashSet", GroupByMethodName, "DistinctBy", "CountBy"];
    static readonly HashSet<string> KeyMakingMethods =
        [GroupByMethodName, "ToDictionary", "ToLookup", "ToFrozenDictionary", "ToImmutableDictionary", "ToImmutableSortedDictionary", "CountBy"];
    static readonly HashSet<string> ElementKeepingMethods =
    [
        "Where", "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "Distinct", "DistinctBy", "Skip", "SkipWhile", "Take", "TakeWhile",
        "Reverse", "AsEnumerable", "ToList", "ToArray",
    ];
    static readonly HashSet<string> TextJoiningMethods = [nameof(string.Join), nameof(string.Concat)];
    static readonly HashSet<string> StringMembers = ["Name", KeyMemberName, "Slug"];
    static readonly Regex Word = new(@"^[A-Za-z_][A-Za-z0-9_]*$");
    static readonly Regex FormatString = new(@"^[A-Za-z][0-9]{0,2}$");
    static readonly HashSet<SyntaxKind> NumericKeywords =
        [SyntaxKind.IntKeyword, SyntaxKind.UIntKeyword, SyntaxKind.LongKeyword, SyntaxKind.ULongKeyword, SyntaxKind.FloatKeyword, SyntaxKind.DoubleKeyword, SyntaxKind.DecimalKeyword];
    static readonly HashSet<SyntaxKind> ArithmeticKinds =
        [SyntaxKind.AddExpression, SyntaxKind.SubtractExpression, SyntaxKind.MultiplyExpression, SyntaxKind.DivideExpression, SyntaxKind.ModuloExpression];
    static readonly HashSet<string> MembershipMethods = ["Contains", "IndexOf", "Any", "Exists", "BinarySearch"];

    public static void Collect(SyntaxNode root, FileKind kind, HashSet<string> words, HashSet<Site> sites, Dictionary<int, string> literals)
    {
        foreach (var node in root.DescendantNodes())
        {
            Add(sites, TupleSite(node));
            Add(sites, NameSite(node, words));
            Add(sites, VarSite(node, kind));
            if (!kind.TestData) Add(sites, NumberSite(node));
            if (!kind.TestData) Add(sites, StringSite(node));
            if (kind.Keyed) Add(sites, KeySite(node));
            if (!kind.TestData && node is LiteralExpressionSyntax literal && IsStringLiteral(literal) && Repeatable(literal.Token.ValueText) && !InInitializer(literal)
                && !InAttribute(literal)) literals[literal.SpanStart] = literal.Token.ValueText;
        }
    }

    static bool Repeatable(string value) => Word.IsMatch(value) && !FormatString.IsMatch(value);

    static void Add(HashSet<Site> sites, Site? site)
    {
        if (site is { } found) sites.Add(found);
    }

    static Site? TupleSite(SyntaxNode node) => node switch
    {
        TupleTypeSyntax tuple when tuple.Parent is not TupleElementSyntax => new Site(Form.TupleType, tuple.SpanStart),
        TupleExpressionSyntax tuple when !Deconstructs(tuple) && tuple.Parent?.Parent is not TupleExpressionSyntax => new Site(Form.TupleExpression, tuple.SpanStart),
        AnonymousObjectCreationExpressionSyntax anonymous => new Site(Form.AnonymousType, anonymous.SpanStart),
        GenericNameSyntax { Identifier.ValueText: ValueTupleTypeName or TupleTypeName } spelled => new Site(Form.SpelledTuple, spelled.SpanStart),
        InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: CreateMethodName } access,
        } => RightName(access.Expression) switch
        {
            ValueTupleTypeName or TupleTypeName => new Site(Form.TupleFactory, access.SpanStart),
            KeyValuePairTypeName => new Site(Form.PairFactory, access.SpanStart),
            _ => null,
        },
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: var member } access when TupleItem(member) => new Site(Form.TupleItem, access.Name.SpanStart),
        MemberBindingExpressionSyntax { Name.Identifier.ValueText: var member } binding when TupleItem(member) => new Site(Form.TupleItem, binding.Name.SpanStart),
        _ => null,
    };

    static string? RightName(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        _ => null,
    };

    static bool TupleItem(string member) =>
        member.StartsWith(ItemMemberPrefix, StringComparison.Ordinal) && member.Length > ItemMemberPrefix.Length && member[ItemMemberPrefix.Length..].All(char.IsAsciiDigit);

    static bool Deconstructs(TupleExpressionSyntax tuple) => tuple.Parent switch
    {
        AssignmentExpressionSyntax assignment => assignment.Left == tuple || assignment.Left is TupleExpressionSyntax or DeclarationExpressionSyntax,
        ForEachVariableStatementSyntax => true,
        _ => false,
    };

    static Site? NameSite(SyntaxNode node, HashSet<string> words) =>
        DeclaredIdentifier(node) is { } identifier && NameForm(identifier.ValueText, words, Local(node)) is { } form ? new Site(form, identifier.SpanStart) : null;

    static Form? NameForm(string name, HashSet<string> words, bool local)
    {
        var letters = new string([.. name.Where(char.IsLetter)]);
        if (letters.Length == 1) return name.Any(char.IsDigit) ? Form.LetterAndDigits : Form.OneLetter;
        if (letters.Length == ShortNameLength && !words.Contains(letters.ToLowerInvariant())) return Form.TwoLetters;
        if (local && name.Length > 0 && char.IsAsciiDigit(name[^1])) return Form.DigitEnd;
        var camel = name.TrimStart(RazorText.Underscore);
        if (camel.Length == 0 || !char.IsLower(camel[0]) || !camel.Any(char.IsUpper)) return null;
        var first = new string([.. camel.TakeWhile(char.IsLower)]);
        return first.Length <= ShortNameLength && !words.Contains(first) ? Form.ShortFirstSegment : null;
    }

    static bool Local(SyntaxNode node) => node switch
    {
        VariableDeclaratorSyntax { Parent.Parent: LocalDeclarationStatementSyntax or ForStatementSyntax or UsingStatementSyntax or FixedStatementSyntax } => true,
        SingleVariableDesignationSyntax or ForEachStatementSyntax or LocalFunctionStatementSyntax or CatchDeclarationSyntax or FromClauseSyntax or LetClauseSyntax
            or JoinClauseSyntax or JoinIntoClauseSyntax or QueryContinuationSyntax => true,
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
        UsingDirectiveSyntax { Alias: { } alias } => alias.Name.Identifier,
        _ => null,
    };

    static bool ForCounter(VariableDeclaratorSyntax declarator) => declarator.Parent switch
    {
        VariableDeclarationSyntax { Parent: ForStatementSyntax loop } => Steps(loop, declarator),
        VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax { Parent: BlockSyntax block } } =>
            block.Statements.OfType<ForStatementSyntax>().Any(loop => Steps(loop, declarator)),
        _ => false,
    };

    static bool Steps(ForStatementSyntax loop, VariableDeclaratorSyntax declarator) =>
        loop.Incrementors.SelectMany(step => step.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
            .Any(name => name.Identifier.ValueText == declarator.Identifier.ValueText);

    static Site? VarSite(SyntaxNode node, FileKind kind) => node switch
    {
        VariableDeclarationSyntax { Variables.Count: > 1, Parent: LocalDeclarationStatementSyntax { IsConst: false } or ForStatementSyntax } declaration =>
            new Site(Form.Declarators, declaration.SpanStart),
        LocalDeclarationStatementSyntax { IsConst: false, Declaration: var declaration } when kind.Razor && Explicit(declaration) =>
            new Site(Form.ExplicitType, declaration.Type.SpanStart),
        ForStatementSyntax { Declaration: { } declaration } when kind.Razor && Explicit(declaration) => new Site(Form.ExplicitType, declaration.Type.SpanStart),
        ForEachStatementSyntax { Type.IsVar: false } loop when kind.Razor => new Site(Form.ExplicitType, loop.Type.SpanStart),
        LocalDeclarationStatementSyntax { IsConst: false, Declaration: var declaration } when !kind.Razor && OtherTypeLiteral(declaration) is { } literal =>
            new Site(Form.LiteralType, literal.SpanStart),
        ForStatementSyntax { Declaration: { } declaration } when !kind.Razor && OtherTypeLiteral(declaration) is { } literal => new Site(Form.LiteralType, literal.SpanStart),
        _ => null,
    };

    static bool Explicit(VariableDeclarationSyntax declaration) =>
        !declaration.Type.IsVar && declaration.Variables is [{ Initializer.Value: var value }] && !TargetTyped(value);

    static LiteralExpressionSyntax? OtherTypeLiteral(VariableDeclarationSyntax declaration) =>
        declaration is { Type: PredefinedTypeSyntax type, Variables: [{ Initializer.Value: var value }] } && NumericKeywords.Contains(type.Keyword.Kind())
            ? OtherTypeLiteral(type.Keyword.Kind(), value)
            : null;

    static LiteralExpressionSyntax? OtherTypeLiteral(SyntaxKind keyword, ExpressionSyntax value) => value switch
    {
        LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NumericLiteralExpression) => KeywordOf(literal.Token.Value) == keyword ? null : literal,
        ParenthesizedExpressionSyntax parenthesized => OtherTypeLiteral(keyword, parenthesized.Expression),
        PrefixUnaryExpressionSyntax unary => OtherTypeLiteral(keyword, unary.Operand),
        ConditionalExpressionSyntax conditional => OtherTypeLiteral(keyword, conditional.WhenTrue) ?? OtherTypeLiteral(keyword, conditional.WhenFalse),
        BinaryExpressionSyntax binary when ArithmeticKinds.Contains(binary.Kind()) => OtherTypeLiteral(keyword, binary.Left) ?? OtherTypeLiteral(keyword, binary.Right),
        _ => null,
    };

    static SyntaxKind KeywordOf(object? value) => value switch
    {
        int => SyntaxKind.IntKeyword,
        uint => SyntaxKind.UIntKeyword,
        long => SyntaxKind.LongKeyword,
        ulong => SyntaxKind.ULongKeyword,
        float => SyntaxKind.FloatKeyword,
        double => SyntaxKind.DoubleKeyword,
        decimal => SyntaxKind.DecimalKeyword,
        _ => SyntaxKind.None,
    };

    static bool TargetTyped(ExpressionSyntax value) => value switch
    {
        LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.NullLiteralExpression) || literal.IsKind(SyntaxKind.DefaultLiteralExpression),
        ImplicitObjectCreationExpressionSyntax or CollectionExpressionSyntax or AnonymousFunctionExpressionSyntax or InitializerExpressionSyntax
            or StackAllocArrayCreationExpressionSyntax => true,
        ConditionalExpressionSyntax conditional => TargetTyped(conditional.WhenTrue) || TargetTyped(conditional.WhenFalse),
        SwitchExpressionSyntax choice => choice.Arms.Any(arm => TargetTyped(arm.Expression)),
        ParenthesizedExpressionSyntax parenthesized => TargetTyped(parenthesized.Expression),
        _ => false,
    };

    static Site? NumberSite(SyntaxNode node) =>
        node is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.NumericLiteralExpression) && !NumberExempt(literal)
            ? new Site(Form.Literal, literal.SpanStart)
            : null;

    static bool NumberExempt(LiteralExpressionSyntax literal)
    {
        var value = Convert.ToDouble(literal.Token.Value, CultureInfo.InvariantCulture);
        var operand = literal.Parent is PrefixUnaryExpressionSyntax sign ? sign : (ExpressionSyntax)literal;
        if (value is 0 or 1) return true;
        if (value is ExemptFraction or ExemptFactor && Halves(operand, value)) return true;
        if (operand.Parent is ArgumentSyntax { NameColon: not null, Parent: ArgumentListSyntax } or InterpolationAlignmentClauseSyntax) return true;
        return InInitializer(literal) || InAttribute(literal);
    }

    static bool Halves(ExpressionSyntax operand, double value) => operand.Parent switch
    {
        BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.DivideExpression) => value is ExemptFactor && binary.Right == operand,
        AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.DivideAssignmentExpression) => value is ExemptFactor && assignment.Right == operand,
        BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.MultiplyExpression) => true,
        AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.MultiplyAssignmentExpression) => assignment.Right == operand,
        _ => false,
    };

    static bool InAttribute(SyntaxNode node) => node.Ancestors().Any(ancestor => ancestor is AttributeSyntax);

    static bool InInitializer(SyntaxNode node) =>
        node.Ancestors().TakeWhile(ancestor => ancestor is not AnonymousFunctionExpressionSyntax and not LocalFunctionStatementSyntax).Any(Initializer);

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

    static bool IsStringLiteral(LiteralExpressionSyntax literal) =>
        literal.IsKind(SyntaxKind.StringLiteralExpression) || literal.IsKind(SyntaxKind.Utf8StringLiteralExpression);

    static Site? StringSite(SyntaxNode node) => node switch
    {
        LiteralExpressionSyntax literal when IsStringLiteral(literal) && !InInitializer(literal) && LiteralForm(literal) is { } form => new Site(form, literal.SpanStart),
        _ => null,
    };

    static ExpressionSyntax Unparenthesized(ExpressionSyntax expression)
    {
        while (expression.Parent is ParenthesizedExpressionSyntax parenthesized) expression = parenthesized;
        return expression;
    }

    static bool Equality(BinaryExpressionSyntax binary) => binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression);

    static Form? LiteralForm(LiteralExpressionSyntax literal)
    {
        var operand = Unparenthesized(literal);
        return operand.Parent switch
        {
            BinaryExpressionSyntax binary when Equality(binary) => Form.Compared,
            ConstantPatternSyntax or CaseSwitchLabelSyntax => Form.Switched,
            ArgumentSyntax { Parent: BracketedArgumentListSyntax } => Form.Keyed,
            ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } list } argument =>
                ArgumentForm(invocation, list.Arguments.IndexOf(argument)),
            ArgumentSyntax { Parent: ArgumentListSyntax { Parent: ObjectCreationExpressionSyntax creation } } when FileObjects.Contains(creation.Type.ToString()) =>
                Form.FilePath,
            MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax } access when access.Expression == operand
                && ComparingMethods.Contains(access.Name.Identifier.ValueText) => Form.Compared,
            InitializerExpressionSyntax initializer when initializer.IsKind(SyntaxKind.ComplexElementInitializerExpression) && initializer.Expressions[0] == operand =>
                Form.CollectionKey,
            _ => null,
        };
    }

    static Form? ArgumentForm(InvocationExpressionSyntax invocation, int index)
    {
        if (MethodName(invocation) is not { } method) return null;
        var receiver = invocation.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax type } ? type.Identifier.ValueText : null;
        if (ComparingMethods.Contains(method)) return Form.Compared;
        if (receiver is not null && FileTypes.Contains(receiver)) return Form.FilePath;
        if (index != 0) return null;
        if (LookupMethods.Contains(method)) return Form.Keyed;
        if (JsonReaderMethods.Contains(method)) return Form.JsonReader;
        if (JsonWriterMethods.Contains(method)) return Form.JsonWriter;
        if (method.StartsWith(RouteMethodPrefix, StringComparison.Ordinal) || method is NavigateMethodName) return Form.Route;
        if (receiver is EnvironmentTypeName && EnvironmentMethods.Contains(method)) return Form.EnvironmentVariable;
        if (method is AddMethodName && invocation.ArgumentList.Arguments.Count > 1) return Form.CollectionKey;
        return null;
    }

    static string? MethodName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax name => name.Identifier.ValueText,
        _ => null,
    };

    static Site? KeySite(SyntaxNode node) => node switch
    {
        GenericNameSyntax generic when StringKeyed(generic) && !JoinedText(generic) => new Site(Form.KeyType, generic.SpanStart),
        GenericNameSyntax { Identifier.ValueText: FuncTypeName, TypeArgumentList.Arguments: [var input, _, ..] } function when IsString(input) =>
            new Site(Form.StringFunction, function.SpanStart),
        IdentifierNameSyntax { Identifier.ValueText: StringComparerName } comparer => new Site(Form.Comparer, comparer.SpanStart),
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } invocation when KeysByString(invocation, access) =>
            new Site(Form.KeyingCall, access.Name.SpanStart),
        ArrayTypeSyntax array when MembershipList(array) => new Site(Form.MembershipArray, array.SpanStart),
        _ => null,
    };

    static bool StringKeyed(GenericNameSyntax generic) => generic.TypeArgumentList.Arguments switch
    {
        [var key, _] => KeyedTypes.Contains(generic.Identifier.ValueText) && IsString(key),
        [var item] => ListedTypes.Contains(generic.Identifier.ValueText) && IsString(item),
        _ => false,
    };

    public static bool IsString(TypeSyntax type) => type switch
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

    static bool ShowsString(ExpressionSyntax selector, ExpressionSyntax source, int steps = 0) => selector switch
    {
        LambdaExpressionSyntax { ExpressionBody: { } body } => IsStringValue(body, source, steps),
        _ => false,
    };

    static bool IsStringValue(ExpressionSyntax value, ExpressionSyntax source, int steps = 0) => value switch
    {
        ParenthesizedExpressionSyntax parenthesized => IsStringValue(parenthesized.Expression, source, steps),
        LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.StringLiteralExpression),
        InterpolatedStringExpressionSyntax => true,
        InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: NameofKeyword } } => true,
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: ToStringMethodName } } => true,
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: KeyMemberName } => !KeyedByOtherType(source, steps),
        MemberAccessExpressionSyntax member => StringMembers.Contains(member.Name.Identifier.ValueText),
        _ => false,
    };

    static bool KeyedByOtherType(ExpressionSyntax source, int steps = 0) => steps < MostDeclarationSteps && source switch
    {
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var method } keying } invocation
            when KeyMakingMethods.Contains(method) =>
            invocation.ArgumentList.Arguments.FirstOrDefault() is not { } keySelector || !ShowsString(keySelector.Expression, keying.Expression, steps + 1),
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var method } step }
            when ElementKeepingMethods.Contains(method) => KeyedByOtherType(step.Expression, steps + 1),
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: SelectMethodName or SelectManyMethodName } } projection =>
            projection.ArgumentList.DescendantNodes().OfType<ArgumentSyntax>()
                .FirstOrDefault(element => element is { NameColon.Name.Identifier.ValueText: KeyMemberName, Parent: TupleExpressionSyntax }) is { } keyElement
            && !IsStringValue(keyElement.Expression, projection, steps + 1),
        InvocationExpressionSyntax { Expression: IdentifierNameSyntax method } => TypeKeyedByOtherType(ReturnType(source, method.Identifier.ValueText)),
        IdentifierNameSyntax name => DeclaredValue(source, name.Identifier.ValueText) is { } value
            ? KeyedByOtherType(value, steps + 1)
            : TypeKeyedByOtherType(DeclaredType(source, name.Identifier.ValueText)),
        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => KeyedByOtherType(member.Name, steps + 1),
        _ => false,
    };

    static bool TypeKeyedByOtherType(TypeSyntax? type) => type switch
    {
        GenericNameSyntax { TypeArgumentList.Arguments: [var key, _] } => !IsString(key),
        GenericNameSyntax { TypeArgumentList.Arguments: [var element] } => ElementKeyedByOtherType(element),
        ArrayTypeSyntax array => ElementKeyedByOtherType(array.ElementType),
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

    static ExpressionSyntax? DeclaredValue(SyntaxNode site, string name) =>
        site.SyntaxTree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>().FirstOrDefault(declarator => declarator.Identifier.ValueText == name)
            is { Parent: VariableDeclarationSyntax { Type.IsVar: true }, Initializer.Value: { } value } && value is not ObjectCreationExpressionSyntax
            ? value
            : null;

    static TypeSyntax? ReturnType(SyntaxNode site, string name) => site.SyntaxTree.GetRoot().DescendantNodes().Select(node => node switch
    {
        MethodDeclarationSyntax method when method.Identifier.ValueText == name => method.ReturnType,
        LocalFunctionStatementSyntax function when function.Identifier.ValueText == name => function.ReturnType,
        _ => null,
    }).FirstOrDefault(type => type is not null);

    static bool JoinedText(GenericNameSyntax generic)
    {
        if (generic.Identifier.ValueText != ListTypeName) return false;
        var declarator = generic.Parent switch
        {
            ObjectCreationExpressionSyntax { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax created } } => created,
            VariableDeclarationSyntax { Variables: [var declared] } => declared,
            _ => null,
        };
        if (declarator is not { Parent.Parent: LocalDeclarationStatementSyntax { Parent: { } scope } }) return false;
        var name = declarator.Identifier.ValueText;
        return scope.DescendantNodes().OfType<IdentifierNameSyntax>().Where(use => use.Identifier.ValueText == name).All(TextUse);
    }

    static bool TextUse(IdentifierNameSyntax use) => use.Parent switch
    {
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: AddMethodName, Parent: InvocationExpressionSyntax } access => access.Expression == use,
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: CountMemberName, Parent: not InvocationExpressionSyntax } access => access.Expression == use,
        ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: PredefinedTypeSyntax text } joining } } =>
            text.Keyword.IsKind(SyntaxKind.StringKeyword) && TextJoiningMethods.Contains(joining.Name.Identifier.ValueText),
        _ => false,
    };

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
            invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression is IdentifierNameSyntax or MemberAccessExpressionSyntax ? RightName(invocation.ArgumentList.Arguments[0].Expression) : null,
        MemberAccessExpressionSyntax { Expression: var list } access when MembershipMethods.Contains(access.Name.Identifier.ValueText) && list is IdentifierNameSyntax or MemberAccessExpressionSyntax =>
            RightName(list),
        _ => null,
    };
}

sealed record FileScan(List<Finding> Findings, List<Finding> EdgeFindings, List<string> Unparsed);

sealed record ScanResult(List<Finding> Findings, List<string> Unparsed, List<string> EdgeProblems);

static class Scanner
{
    const string ConditionGroup = "condition";
    const string FileBasedProgram = "FileBasedProgram";
    const string Enabled = "true";

    static readonly CSharpParseOptions ParseOptions = CSharpParseOptions.Default
        .WithLanguageVersion(LanguageVersion.Preview)
        .WithDocumentationMode(DocumentationMode.None)
        .WithFeatures([new(FileBasedProgram, Enabled)]);
    static readonly Regex Condition = new(@"^[ \t]*#[ \t]*(?:if|elif)\b(?<condition>.*)$", RegexOptions.Multiline);
    static readonly Regex Symbol = new(@"\b(?!true\b|false\b)[A-Za-z_][A-Za-z0-9_]*\b");

    public static ScanResult Scan(string repo, string root)
    {
        var edge = EdgeFiles.Read(repo);
        var words = Words.Read(repo);
        var sources = Repository.Files(repo, root).Select(path => new SourceFile(path, File.ReadAllText(Path.Combine(root, path)))).ToList();
        var parameters = ComponentParameters.Read(sources, ParseOptions);
        var files = sources.AsParallel().AsOrdered().Select(source => Scan(source, FileKinds.Of(source.Path, edge), words, parameters)).ToList();
        return new ScanResult(
            [.. files.SelectMany(file => file.Findings)],
            [.. files.SelectMany(file => file.Unparsed)],
            EdgeProblems(edge, sources.Select(source => source.Path).Where(FileKinds.InKeyedFolder).ToList(), files.SelectMany(file => file.EdgeFindings).ToList()));
    }

    static List<string> EdgeProblems(List<EdgeFile> edge, List<string> keyedFiles, List<Finding> edgeFindings)
    {
        var withSites = edgeFindings.Select(finding => finding.Path).ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var row in edge)
        {
            var matched = keyedFiles.Where(path => path == row.Path).ToList();
            if (matched.Count == 0) problems.Add($"{EdgeFiles.DefaultPath}({row.Line}): {row.Path} matches no file of FellowshipSim.Core or FellowshipSim.Engine");
            foreach (var path in matched.Where(path => !withSites.Contains(path)))
                problems.Add($"{EdgeFiles.DefaultPath}({row.Line}): {row.Path} exempts {path}, which has no string-key site");
        }
        return problems;
    }

    static IEnumerable<string[]> SymbolSets(string text)
    {
        string[] symbols = [.. Condition.Matches(text).SelectMany(match => Symbol.Matches(match.Groups[ConditionGroup].Value)).Select(match => match.Value).Distinct()];
        yield return [];
        foreach (var symbol in symbols) yield return [symbol];
        if (symbols.Length > 1) yield return symbols;
    }

    static FileScan Scan(SourceFile source, FileKind kind, HashSet<string> words, ComponentParameters parameters)
    {
        var lines = source.Text.Split('\n');
        var findings = new List<Finding>();
        var edgeFindings = new List<Finding>();
        var unparsed = new List<string>();
        var literals = new List<LiteralUse>();
        var sited = new HashSet<int>();
        foreach (var unit in CodeUnits.Of(source.Path, source.Text, parameters, unparsed))
        {
            var sites = new HashSet<Site>();
            var unitLiterals = new Dictionary<int, string>();
            foreach (var symbols in SymbolSets(unit.Text))
            {
                var tree = CSharpSyntaxTree.ParseText(unit.Text, ParseOptions.WithPreprocessorSymbols(symbols));
                foreach (var error in tree.GetDiagnostics().Where(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error).Take(1))
                    unparsed.Add($"{source.Path}({error.Location.GetLineSpan().StartLinePosition.Line + unit.FirstLine + 1}): {error.GetMessage(CultureInfo.InvariantCulture)}");
                Conventions.Collect(tree.GetRoot(), kind, words, sites, unitLiterals);
            }
            int LineOf(int position) => unit.Text.AsSpan(0, position).Count('\n') + unit.FirstLine;
            foreach (var site in sites.OrderBy(site => site.Position))
            {
                var line = LineOf(site.Position);
                var finding = new Finding(source.Path, site.Form, line, lines[line].Trim());
                if (finding.Rule is Rule.StringKey && kind.Exempt) edgeFindings.Add(finding);
                else findings.Add(finding);
            }
            var literalSites = sites.Where(site => Forms.RuleOf(site.Form) is Rule.StringLiteral).Select(site => site.Position).ToHashSet();
            if (!unit.Markup) literals.AddRange(unitLiterals.Where(entry => !literalSites.Contains(entry.Key)).Select(entry => new LiteralUse(entry.Value, LineOf(entry.Key))));
        }
        foreach (var repeated in literals.GroupBy(literal => literal.Value, StringComparer.Ordinal).Where(group => group.Count() >= Conventions.RepeatCount))
            findings.AddRange(repeated.Select(literal => new Finding(source.Path, Form.Repeated, literal.Line, lines[literal.Line].Trim())));
        findings.Sort((first, second) => first.Line.CompareTo(second.Line));
        return new FileScan(findings, edgeFindings, [.. unparsed.Distinct()]);
    }
}

static class Commands
{
    const string DefaultBaseline = "tools/convention-baseline.tsv";
    const string RuleSummary = """
        Each rule of a file has at most its count in the baseline:
          tuple           a tuple type or expression outside a deconstruction, an anonymous type, ValueTuple<...>,
                          Tuple<...>, Tuple.Create, ValueTuple.Create, KeyValuePair.Create or an ItemN member
          name            a name of one letter, of one letter and digits, or of two letters no row of
                          tools/conventions-words.tsv has, other than a for counter, a lambda parameter or a type parameter
          number          a numeric literal in place of a named constant
          string-literal  a string literal compared, switched on, used as a key, a JSON property name, a file or folder
                          name, a route or an environment variable name, and a word literal three or more times in its
                          file, in place of a named constant
          string-key      a string-keyed type, a StringComparer, a call keyed by a string or a Func of a string, in
                          FellowshipSim.Core or FellowshipSim.Engine outside the files of tools/conventions-edge.tsv
          var             a local with several declarators, and an explicit local type in a .razor file
        """;
    const string ProjectHeading = "Project";
    const string TotalHeading = "Total";
    const string RootProject = ".";
    const string ColumnSeparator = " | ";
    const string RowEdge = "|";
    const string RowStart = "| ";
    const string RowEnd = " |";
    const string NumberFormat = "N0";
    const char Dash = '-';
    const char RightAlignment = ':';
    const int CellPadding = 2;

    static readonly string[] ProjectFolders = ["src", "tests", "benchmarks"];
    static readonly EdgeCheck EdgeRows = EdgeCheck.Fail;

    public static int Count(string repo, ToolOptions options)
    {
        var root = Path.GetFullPath(options.Value(ToolOptions.Root) ?? repo);
        var sites = options.Value(ToolOptions.Sites);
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
            Console.WriteLine();
            foreach (var finding in findings.Where(finding => shownRule is null || finding.Rule == shownRule))
                Console.WriteLine($"{finding.Path}({finding.Line + 1}): {Rules.NameOf(finding.Rule)}, {Forms.NameOf(finding.Form)}: {finding.Text}");
        }
        foreach (var error in scan.Unparsed) Console.WriteLine($"warning: {error}. The file's sites may be misread.");
        foreach (var problem in scan.EdgeProblems) Console.WriteLine($"warning: {problem}.");
        return 0;
    }

    public static int FirstBaseline(string repo, ToolOptions options)
    {
        var baselinePath = Path.Combine(repo, options.Value(ToolOptions.Baseline) ?? DefaultBaseline);
        var baselineName = Name(repo, baselinePath);
        if (File.Exists(baselinePath))
            throw new ConventionToolException($"{baselineName} exists. `check --update` lowers it; delete it first to write a new one.");
        var scan = Scanner.Scan(repo, repo);
        if (scan.Unparsed.Count > 0)
        {
            foreach (var error in scan.Unparsed) Console.WriteLine($"error: {error}. The file's sites may be misread.");
            Console.WriteLine($"{baselineName} is not written.");
            return 1;
        }
        var counts = scan.Findings.CountBy(finding => new FileRule(finding.Path, finding.Rule)).ToDictionary();
        WriteBaseline(baselinePath, counts);
        Console.WriteLine($"{baselineName}: {counts.Count} rows, {counts.Values.Sum()} sites.");
        return 0;
    }

    public static int Check(string repo, ToolOptions options)
    {
        var baselinePath = Path.Combine(repo, options.Value(ToolOptions.Baseline) ?? DefaultBaseline);
        var baselineName = Name(repo, baselinePath);
        if (!File.Exists(baselinePath))
            throw new ConventionToolException($"{baselineName} does not exist. `dotnet run tools/conventions.cs -- baseline` writes a first one.");
        var baseline = ReadBaseline(baselinePath);
        var scan = Scanner.Scan(repo, repo);
        var findings = scan.Findings;
        var counts = findings.CountBy(finding => new FileRule(finding.Path, finding.Rule)).ToDictionary();

        if (options.Flag(ToolOptions.Update))
        {
            var updated = new Dictionary<FileRule, int>();
            foreach (var (key, count) in counts)
            {
                var limit = Math.Min(count, baseline.GetValueOrDefault(key));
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
                    Console.WriteLine($"{finding.Path}({finding.Line + 1}): {Forms.NameOf(finding.Form)}: {finding.Text}");
            }
        }
        if (under.Count > 0)
        {
            if (over.Count > 0) Console.WriteLine();
            Console.WriteLine($"These files have fewer sites than {baselineName} has for them. Run `dotnet run tools/conventions.cs -- check --update` to lower the baseline:");
            foreach (var (key, limit) in under)
                Console.WriteLine($"{key.Path}: {Rules.NameOf(key.Rule)} {counts.GetValueOrDefault(key)}, baseline {limit}");
        }
        foreach (var error in scan.Unparsed) Console.WriteLine($"error: {error}. The file's sites may be misread.");
        var edgeFails = EdgeRows is EdgeCheck.Fail && scan.EdgeProblems.Count > 0;
        foreach (var problem in scan.EdgeProblems) Console.WriteLine($"{(EdgeRows is EdgeCheck.Fail ? "error" : "warning")}: {problem}.");
        var fails = over.Count > 0 || under.Count > 0 || scan.Unparsed.Count > 0 || edgeFails;
        if (!fails) Console.WriteLine($"No file has more or fewer sites than {baselineName}.");
        return fails ? 1 : 0;
    }

    static string Name(string repo, string path) => Path.GetRelativePath(repo, path).Replace('\\', '/');

    static List<KeyValuePair<FileRule, int>> Ordered(IEnumerable<KeyValuePair<FileRule, int>> entries) =>
        [.. entries.OrderBy(entry => entry.Key.Path, StringComparer.Ordinal).ThenBy(entry => entry.Key.Rule)];

    static Dictionary<FileRule, int> ReadBaseline(string path) =>
        File.ReadAllLines(path).Where(line => line.Length > 0).Select(line => line.Split('\t') switch
        {
            [var file, var rule, var count] => new BaselineRow(new FileRule(file, Rules.Parse(rule)), int.Parse(count, CultureInfo.InvariantCulture)),
            _ => throw new ConventionToolException($"{path}: \"{line}\" is not a path, a rule and a count."),
        }).ToDictionary(row => row.Key, row => row.Count);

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

    static string Number(int count) => count.ToString(NumberFormat, CultureInfo.InvariantCulture);

    static void PrintTable(string[] header, List<string[]> rows)
    {
        var widths = header.Select((heading, column) => Math.Max(heading.Length, rows.Max(row => row[column].Length))).ToArray();
        string Line(string[] cells) =>
            RowStart + string.Join(ColumnSeparator, cells.Select((cell, column) => column == 0 ? cell.PadRight(widths[column]) : cell.PadLeft(widths[column]))) + RowEnd;
        Console.WriteLine(Line(header));
        Console.WriteLine(RowEdge + string.Join(RowEdge, widths.Select((width, column) =>
            column == 0 ? new string(Dash, width + CellPadding) : new string(Dash, width + 1) + RightAlignment)) + RowEdge);
        foreach (var row in rows) Console.WriteLine(Line(row));
    }
}

readonly record struct BaselineRow(FileRule Key, int Count);
