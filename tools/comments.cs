#:package Microsoft.CodeAnalysis.CSharp@5.12.0
#:property ManagePackageVersionsCentrally=false
#:property PublishAot=false

using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

return CommentTool.Run(args);

sealed class CommentToolException(string message) : Exception(message);

static class CommentTool
{
    const string Usage = """
        Usage: dotnet run tools/comments.cs -- <command> [options]

          count [--root <dir>]
          extract --out <dir>
          strip --index <index.tsv> --ids <file of ids, or all> [--dry-run --out <dir>]
          check [--baseline tools/comment-baseline.tsv] [--update]
        """;

    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var options = Options.Parse(args[1..]);
            string repo = Repository.Root();
            return args[0] switch
            {
                "count" => Commands.Count(repo, options),
                "extract" => Commands.Extract(repo, options),
                "strip" => Commands.Strip(repo, options),
                "check" => Commands.Check(repo, options),
                _ => throw new CommentToolException($"Unknown command {args[0]}.\n{Usage}"),
            };
        }
        catch (CommentToolException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}

sealed class Options
{
    readonly Dictionary<string, string> values = [];
    readonly HashSet<string> flags = [];

    public static Options Parse(string[] args)
    {
        var options = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal)) throw new CommentToolException($"Unexpected argument {arg}.");
            string name = arg[2..];
            if (name is "dry-run" or "update") options.flags.Add(name);
            else if (i + 1 < args.Length) options.values[name] = args[++i];
            else throw new CommentToolException($"--{name} has no value.");
        }
        return options;
    }

    public string? Value(string name) => values.GetValueOrDefault(name);
    public string Required(string name) => Value(name) ?? throw new CommentToolException($"--{name} is required.");
    public bool Flag(string name) => flags.Contains(name);
}

static class Repository
{
    static readonly string[] Extensions = [".cs", ".razor", ".js", ".mjs", ".css", ".sh", ".ps1", ".yml", ".csproj", ".props", ".slnx", ".html"];

    public static string Root() => Git(Directory.GetCurrentDirectory(), "rev-parse", "--show-toplevel").Trim();

    public static List<string> Files(string repo) =>
        [.. Git(repo, "ls-files", "-z").Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path => Extensions.Contains(Path.GetExtension(path)))
            .Order(StringComparer.Ordinal)];

    public static bool IsGenerated(string path) => path.Split('/').Contains("Generated");

    static string Git(string directory, params string[] args)
    {
        var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, WorkingDirectory = directory, StandardOutputEncoding = Encoding.UTF8 };
        foreach (string arg in args) start.ArgumentList.Add(arg);
        using var git = Process.Start(start) ?? throw new CommentToolException("git did not start.");
        string output = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        if (git.ExitCode != 0) throw new CommentToolException($"git {string.Join(' ', args)} exited with {git.ExitCode}.");
        return output;
    }
}

readonly record struct Part(int Start, int End, string Kind, string? Exemption);

sealed record Block(int Start, int End, string Kind, int StartLine, int EndLine, bool CodeBefore, bool CodeAfter, string Text, int Parts)
{
    public string Hash => TextHash.Of(Text);
}

static class TextHash
{
    public static string Of(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
}

sealed class SourceFile
{
    static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public required string Path { get; init; }
    public required byte[] Preamble { get; init; }
    public required string Text { get; init; }
    public bool Generated => Repository.IsGenerated(Path);
    public string Extension => System.IO.Path.GetExtension(Path);

    int[]? lineStarts;
    List<Part>? parts;
    List<Block>? blocks;
    bool[]? commentMask;

    public static SourceFile Load(string root, string path)
    {
        byte[] bytes = File.ReadAllBytes(System.IO.Path.Combine(root, path));
        int bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        string text;
        try
        {
            text = StrictUtf8.GetString(bytes, bom, bytes.Length - bom);
        }
        catch (DecoderFallbackException)
        {
            throw new CommentToolException($"{path} is not UTF-8.");
        }
        if (!StrictUtf8.GetBytes(text).AsSpan().SequenceEqual(bytes.AsSpan(bom)))
            throw new CommentToolException($"{path} does not round-trip through UTF-8.");
        return new SourceFile { Path = path, Preamble = bytes[..bom], Text = text };
    }

    public byte[] Bytes(string text) => [.. Preamble, .. StrictUtf8.GetBytes(text)];

    public int[] LineStarts => lineStarts ??= ComputeLineStarts(Text);

    public static int[] ComputeLineStarts(string text)
    {
        var starts = new List<int> { 0 };
        for (int i = 0; i < text.Length; i++)
            if (text[i] == '\n') starts.Add(i + 1);
        return [.. starts];
    }

    public static int LineCount(string text) =>
        text.Length == 0 ? 0 : text.Count(c => c == '\n') + (text[^1] == '\n' ? 0 : 1);

    public int LineCountTotal => LineStarts.Length - (Text.Length > 0 && Text[^1] == '\n' ? 1 : 0);

    public int LineOf(int position)
    {
        int index = Array.BinarySearch(LineStarts, position);
        return index >= 0 ? index : ~index - 1;
    }

    public int LineStart(int line) => LineStarts[line];

    public int LineContentEnd(int line)
    {
        int end = line + 1 < LineStarts.Length ? LineStarts[line + 1] : Text.Length;
        while (end > LineStarts[line] && Text[end - 1] is '\n' or '\r') end--;
        return end;
    }

    public int LineFullEnd(int line) => line + 1 < LineStarts.Length ? LineStarts[line + 1] : Text.Length;

    public string LineText(int line) => Text[LineStart(line)..LineContentEnd(line)];

    public List<Part> Parts => parts ??= Scanners.Scan(this);

    public bool[] CommentMask
    {
        get
        {
            if (commentMask is not null) return commentMask;
            commentMask = new bool[Text.Length];
            foreach (var part in Parts)
                for (int i = part.Start; i < part.End; i++) commentMask[i] = true;
            return commentMask;
        }
    }

    public bool IsCommentOnlyLine(int line)
    {
        bool comment = false;
        for (int i = LineStart(line); i < LineContentEnd(line); i++)
        {
            if (char.IsWhiteSpace(Text[i])) continue;
            if (!CommentMask[i]) return false;
            comment = true;
        }
        return comment;
    }

    public bool IsBlankLine(int line) => string.IsNullOrWhiteSpace(LineText(line));

    public SortedDictionary<int, string> CommentLines()
    {
        var lines = new SortedDictionary<int, string>();
        foreach (var part in Parts.Where(p => p.Exemption is null))
        {
            for (int line = LineOf(part.Start); line <= LineOf(Math.Max(part.Start, part.End - 1)); line++)
            {
                int from = Math.Max(part.Start, LineStart(line));
                int to = Math.Min(part.End, LineContentEnd(line));
                if (from >= to) continue;
                string piece = Text[from..to].Trim();
                if (piece.Length == 0) continue;
                lines[line] = lines.TryGetValue(line, out string? earlier) ? earlier + " " + piece : piece;
            }
        }
        return lines;
    }

    bool CodeBefore(int position)
    {
        for (int i = position - 1; i >= 0 && Text[i] != '\n'; i--)
            if (!char.IsWhiteSpace(Text[i])) return true;
        return false;
    }

    bool CodeAfter(int position)
    {
        for (int i = position; i < Text.Length && Text[i] != '\n'; i++)
            if (!char.IsWhiteSpace(Text[i])) return true;
        return false;
    }

    public List<Block> Blocks
    {
        get
        {
            if (blocks is not null) return blocks;
            blocks = [];
            var run = new List<Part>();
            foreach (var part in Parts.Where(p => p.Exemption is null).OrderBy(p => p.Start))
            {
                bool joins = run.Count > 0
                    && !CodeBefore(run[0].Start)
                    && !CodeAfter(run[^1].End)
                    && !CodeBefore(part.Start)
                    && Text[run[^1].End..part.Start].All(char.IsWhiteSpace)
                    && Text[run[^1].End..part.Start].Count(c => c == '\n') <= 1;
                if (!joins && run.Count > 0)
                {
                    blocks.Add(ToBlock(run));
                    run = [];
                }
                run.Add(part);
            }
            if (run.Count > 0) blocks.Add(ToBlock(run));
            return blocks;
        }
    }

    Block ToBlock(List<Part> run)
    {
        int start = run[0].Start, end = run[^1].End;
        bool before = CodeBefore(start), after = CodeAfter(end);
        return new Block(start, end, before ? "trailing" : run[0].Kind, LineOf(start) + 1, LineOf(end - 1) + 1, before, after,
            Text[start..end], run.Count);
    }
}

static class Exemptions
{
    static readonly Regex ToolDirective = new(
        @"^(//|/\*+|#|<!--|@\*)\s*(ReSharper (disable|restore|enable)|resharper_|eslint-|eslint\s|eslint$|global\s+\w|jshint|prettier-ignore|stylelint-|shellcheck\s|@ts-(check|nocheck|ignore|expect-error)|istanbul ignore|c8 ignore|yaml-language-server:|webpackChunkName|@vite-ignore|<reference\s)",
        RegexOptions.Compiled);

    static readonly Regex LicenceNotice = new(@"SPDX-License-Identifier|@license|Licensed under the|Copyright \(c\)|Copyright ©|All rights reserved",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string? Of(string text, int start)
    {
        if (start == 0 && text.StartsWith("#!", StringComparison.Ordinal)) return "shebang";
        if (Regex.IsMatch(text, @"^//\s*<auto-generated")) return "auto-generated header";
        if (text.StartsWith("//# sourceMappingURL=", StringComparison.Ordinal) || text.StartsWith("//@ sourceMappingURL=", StringComparison.Ordinal))
            return "source map directive";
        if (text.StartsWith("#Requires ", StringComparison.Ordinal)) return "PowerShell #Requires directive";
        if (ToolDirective.IsMatch(text)) return "tool directive";
        if (text.StartsWith("/*!", StringComparison.Ordinal) || LicenceNotice.IsMatch(text)) return "licence notice";
        return null;
    }
}

static class Scanners
{
    public static List<Part> Scan(SourceFile file) => file.Extension switch
    {
        ".cs" => CSharp.Comments(file.Text),
        ".razor" => new RazorScanner(file.Text).Scan(),
        ".js" or ".mjs" => Js(file.Text, 0, file.Text.Length),
        ".css" => Css(file.Text, 0, file.Text.Length),
        ".sh" => Hash(file.Text, yaml: false),
        ".yml" => Hash(file.Text, yaml: true),
        ".ps1" => PowerShell(file.Text),
        ".html" => Html(file.Text),
        _ => Xml(file.Text),
    };

    public static Part Make(string text, int start, int end, string kind) => new(start, end, kind, Exemptions.Of(text[start..end], start));

    public static int LineEnd(string t, int i)
    {
        while (i < t.Length && t[i] is not ('\n' or '\r')) i++;
        return i;
    }

    static int Close(string t, int from, string terminator)
    {
        int at = t.IndexOf(terminator, from, StringComparison.Ordinal);
        return at < 0 ? t.Length : at + terminator.Length;
    }

    public static string SlashKind(string t, int start) =>
        (t.AsSpan(start).StartsWith("///") && !t.AsSpan(start).StartsWith("////"))
        || (t.AsSpan(start).StartsWith("/**") && !t.AsSpan(start).StartsWith("/**/")) ? "doc"
        : t[start + 1] == '/' ? "line" : "block";

    static readonly HashSet<string> RegexKeywords = ["return", "typeof", "case", "do", "else", "in", "of", "new", "delete", "void", "throw", "instanceof", "yield", "await"];

    public static List<Part> Js(string t, int from, int to)
    {
        var parts = new List<Part>();
        var substitutions = new Stack<int>();
        int braces = 0;
        char previous = '\0';
        string previousWord = "";
        int i = from;
        while (i < to)
        {
            char c = t[i];
            char next = i + 1 < to ? t[i + 1] : '\0';
            if (c == '/' && next == '/')
            {
                int end = Math.Min(LineEnd(t, i), to);
                parts.Add(Make(t, i, end, SlashKind(t, i)));
                i = end;
                continue;
            }
            if (c == '/' && next == '*')
            {
                int end = Math.Min(Close(t, i + 2, "*/"), to);
                parts.Add(Make(t, i, end, SlashKind(t, i) == "doc" ? "doc" : "block"));
                i = end;
                continue;
            }
            if (c is '\'' or '"')
            {
                i = QuotedEnd(t, i, to, c);
                previous = 'a';
                previousWord = "";
                continue;
            }
            if (c == '`')
            {
                i = TemplateText(t, i + 1, to, out bool substitution);
                if (substitution) substitutions.Push(braces++);
                previous = 'a';
                previousWord = "";
                continue;
            }
            if (c == '{')
            {
                braces++;
                previous = c;
                previousWord = "";
                i++;
                continue;
            }
            if (c == '}')
            {
                if (substitutions.Count > 0 && substitutions.Peek() == braces - 1)
                {
                    substitutions.Pop();
                    braces--;
                    i = TemplateText(t, i + 1, to, out bool substitution);
                    if (substitution) substitutions.Push(braces++);
                    previous = 'a';
                    previousWord = "";
                    continue;
                }
                braces--;
                previous = c;
                previousWord = "";
                i++;
                continue;
            }
            if (c == '/')
            {
                bool regex = previous == '\0' || "(,=:[!&|?{};+-*%<>~^".Contains(previous) || RegexKeywords.Contains(previousWord);
                if (regex)
                {
                    int k = i + 1;
                    bool inClass = false;
                    while (k < to && t[k] != '\n')
                    {
                        if (t[k] == '\\') { k += 2; continue; }
                        if (t[k] == '[') inClass = true;
                        else if (t[k] == ']') inClass = false;
                        else if (t[k] == '/' && !inClass) break;
                        k++;
                    }
                    k++;
                    while (k < to && char.IsLetter(t[k])) k++;
                    i = k;
                    previous = 'a';
                    previousWord = "";
                    continue;
                }
            }
            if (char.IsLetterOrDigit(c) || c is '_' or '$')
            {
                int k = i;
                while (k < to && (char.IsLetterOrDigit(t[k]) || t[k] is '_' or '$')) k++;
                previousWord = t[i..k];
                previous = 'a';
                i = k;
                continue;
            }
            if (!char.IsWhiteSpace(c))
            {
                previous = c;
                previousWord = "";
            }
            i++;
        }
        return parts;
    }

    static int QuotedEnd(string t, int i, int to, char quote)
    {
        int k = i + 1;
        while (k < to && t[k] != quote && t[k] != '\n')
            k += t[k] == '\\' ? 2 : 1;
        return Math.Min(k + 1, to);
    }

    static int TemplateText(string t, int k, int to, out bool substitution)
    {
        while (k < to)
        {
            if (t[k] == '\\') { k += 2; continue; }
            if (t[k] == '`') { substitution = false; return k + 1; }
            if (t[k] == '$' && k + 1 < to && t[k + 1] == '{') { substitution = true; return k + 2; }
            k++;
        }
        substitution = false;
        return to;
    }

    public static List<Part> Css(string t, int from, int to)
    {
        var parts = new List<Part>();
        int i = from;
        while (i < to)
        {
            char c = t[i];
            if (c is '\'' or '"') { i = QuotedEnd(t, i, to, c); continue; }
            if (c == '/' && i + 1 < to && t[i + 1] == '*')
            {
                int end = Math.Min(Close(t, i + 2, "*/"), to);
                parts.Add(Make(t, i, end, "css"));
                i = end;
                continue;
            }
            i++;
        }
        return parts;
    }

    public static List<Part> Xml(string t)
    {
        var parts = new List<Part>();
        int i = 0;
        while ((i = t.IndexOf("<!--", i, StringComparison.Ordinal)) >= 0)
        {
            int end = Close(t, i + 4, "-->");
            parts.Add(Make(t, i, end, "html"));
            i = end;
        }
        return parts;
    }

    public static List<Part> Html(string t)
    {
        var parts = new List<Part>();
        int i = 0;
        while (i < t.Length)
        {
            if (string.CompareOrdinal(t, i, "<!--", 0, 4) == 0)
            {
                int end = Close(t, i + 4, "-->");
                parts.Add(Make(t, i, end, "html"));
                i = end;
                continue;
            }
            if (t[i] == '<' && TagNamed(t, i, "style", out int styleOpen))
            {
                int close = CloseTag(t, styleOpen, "style");
                parts.AddRange(Css(t, styleOpen, close));
                i = close;
                continue;
            }
            if (t[i] == '<' && TagNamed(t, i, "script", out int scriptOpen))
            {
                int close = CloseTag(t, scriptOpen, "script");
                if (!t[i..scriptOpen].Contains("src=", StringComparison.OrdinalIgnoreCase)) parts.AddRange(Js(t, scriptOpen, close));
                i = close;
                continue;
            }
            i++;
        }
        return parts;
    }

    static bool TagNamed(string t, int i, string name, out int contentStart)
    {
        contentStart = 0;
        if (string.Compare(t, i + 1, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
        int after = i + 1 + name.Length;
        if (after >= t.Length || !(t[after] == '>' || char.IsWhiteSpace(t[after]))) return false;
        int gt = t.IndexOf('>', after);
        if (gt < 0) return false;
        contentStart = gt + 1;
        return true;
    }

    static int CloseTag(string t, int from, string name)
    {
        int at = t.IndexOf("</" + name, from, StringComparison.OrdinalIgnoreCase);
        return at < 0 ? t.Length : at;
    }

    public static List<Part> Hash(string t, bool yaml)
    {
        var parts = new List<Part>();
        int i = 0;
        while (i < t.Length)
        {
            char c = t[i];
            char next = i + 1 < t.Length ? t[i + 1] : '\0';
            if (c == '\\' && !yaml) { i += 2; continue; }
            if (c == '\'')
            {
                if (yaml && i > 0 && char.IsLetterOrDigit(t[i - 1])) { i++; continue; }
                int k = i + 1;
                while (k < t.Length && t[k] != '\'' && !(yaml && t[k] == '\n')) k++;
                i = k + 1;
                continue;
            }
            if (c == '"')
            {
                int k = i + 1;
                while (k < t.Length && t[k] != '"' && !(yaml && t[k] == '\n')) k += t[k] == '\\' ? 2 : 1;
                i = k + 1;
                continue;
            }
            if (c == '$' && next == '{')
            {
                int depth = 0, k = i + 1;
                for (; k < t.Length; k++)
                {
                    if (t[k] == '{') depth++;
                    else if (t[k] == '}' && --depth == 0) break;
                    else if (t[k] == '\n') break;
                }
                i = k + 1;
                continue;
            }
            if (c == '$') { i += next == '#' ? 2 : 1; continue; }
            if (c == '<' && next == '<' && !(i + 2 < t.Length && t[i + 2] == '<'))
            {
                var heredoc = Regex.Match(t[i..Math.Min(t.Length, i + 80)], @"^<<(-?)\s*(['""]?)([A-Za-z_][A-Za-z0-9_]*)\2");
                if (heredoc.Success)
                {
                    string word = heredoc.Groups[3].Value;
                    bool tabs = heredoc.Groups[1].Value == "-";
                    int line = LineEnd(t, i);
                    i = line;
                    while (i < t.Length)
                    {
                        int lineStart = t.IndexOf('\n', i);
                        if (lineStart < 0) { i = t.Length; break; }
                        lineStart++;
                        int lineEnd = LineEnd(t, lineStart);
                        string content = t[lineStart..lineEnd];
                        i = lineEnd;
                        if ((tabs ? content.TrimStart('\t') : content) == word) break;
                    }
                    continue;
                }
            }
            if (c == '#' && (i == 0 || char.IsWhiteSpace(t[i - 1]) || ";|&(".Contains(t[i - 1])))
            {
                int end = LineEnd(t, i);
                parts.Add(Make(t, i, end, "hash"));
                i = end;
                continue;
            }
            i++;
        }
        return parts;
    }

    public static List<Part> PowerShell(string t)
    {
        var parts = new List<Part>();
        int i = 0;
        while (i < t.Length)
        {
            char c = t[i];
            char next = i + 1 < t.Length ? t[i + 1] : '\0';
            if (c == '<' && next == '#')
            {
                int end = Close(t, i + 2, "#>");
                parts.Add(Make(t, i, end, "hash"));
                i = end;
                continue;
            }
            if (c == '@' && next is '\'' or '"' && i + 2 < t.Length && t[i + 2] is '\n' or '\r')
            {
                i = Close(t, i + 2, "\n" + next + "@");
                continue;
            }
            if (c == '\'')
            {
                int k = i + 1;
                while (k < t.Length && !(t[k] == '\'' && (k + 1 >= t.Length || t[k + 1] != '\''))) k += t[k] == '\'' ? 2 : 1;
                i = k + 1;
                continue;
            }
            if (c == '"')
            {
                int k = i + 1;
                while (k < t.Length && t[k] != '"') k += t[k] == '`' ? 2 : 1;
                i = k + 1;
                continue;
            }
            if (c == '$' && next == '{')
            {
                i = Close(t, i + 2, "}");
                continue;
            }
            if (c == '#' && (i == 0 || char.IsWhiteSpace(t[i - 1]) || ";|({".Contains(t[i - 1])))
            {
                int end = LineEnd(t, i);
                parts.Add(Make(t, i, end, "hash"));
                i = end;
                continue;
            }
            i++;
        }
        return parts;
    }
}

static class CSharp
{
    static readonly CSharpParseOptions ParseOptions = CSharpParseOptions.Default
        .WithLanguageVersion(LanguageVersion.Preview)
        .WithDocumentationMode(DocumentationMode.None)
        .WithFeatures([new("FileBasedProgram", "true")]);

    public static SyntaxTree Parse(string text) => CSharpSyntaxTree.ParseText(text, ParseOptions);

    public static List<Part> Comments(string text)
    {
        var parts = new List<Part>();
        foreach (var trivia in Parse(text).GetRoot().DescendantTrivia(descendIntoTrivia: true))
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && !trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
                && !trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) && !trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                continue;
            int start = trivia.Span.Start, end = trivia.Span.End;
            while (end > start && char.IsWhiteSpace(text[end - 1])) end--;
            parts.Add(Scanners.Make(text, start, end, Scanners.SlashKind(text, start)));
        }
        return parts;
    }

    public static List<string> Problems(string text) =>
        [.. Parse(text).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString())];

    public static bool DisabledTextHasCommentMarker(string text) =>
        Parse(text).GetRoot().DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.IsKind(SyntaxKind.DisabledTextTrivia))
            .SelectMany(t => SyntaxFactory.ParseTokens(t.ToString(), options: ParseOptions))
            .SelectMany(token => token.LeadingTrivia.Concat(token.TrailingTrivia))
            .Any(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia));

    public static List<string> Tokens(string text)
    {
        var root = Parse(text).GetRoot();
        var tokens = root.DescendantTokens(descendIntoTrivia: true).Select(t => $"{t.Kind()} {t.Text}").ToList();
        tokens.AddRange(root.DescendantTrivia(descendIntoTrivia: true).Where(t => t.IsKind(SyntaxKind.DisabledTextTrivia)).Select(t => "DisabledText " + t.ToString().Trim()));
        return tokens;
    }
}

sealed class RazorScanner(string t)
{
    static readonly HashSet<string> Controls = ["if", "foreach", "for", "while", "switch", "lock", "do", "try"];
    static readonly HashSet<string> VoidElements = ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"];

    readonly List<Part> parts = [];
    int i;

    public List<Part> Scan()
    {
        Markup(element: false);
        return parts;
    }

    char At(int offset = 0) => i + offset < t.Length ? t[i + offset] : '\0';
    bool Starts(string s) => string.CompareOrdinal(t, i, s, 0, s.Length) == 0;
    static bool IdentifierStart(char c) => char.IsLetter(c) || c == '_';
    static bool IdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    string Identifier()
    {
        int start = i;
        while (i < t.Length && IdentifierChar(t[i])) i++;
        return t[start..i];
    }

    void SkipWhitespace()
    {
        while (i < t.Length && char.IsWhiteSpace(t[i])) i++;
    }

    void RazorComment()
    {
        int start = i;
        int at = t.IndexOf("*@", i + 2, StringComparison.Ordinal);
        i = at < 0 ? t.Length : at + 2;
        parts.Add(Scanners.Make(t, start, i, "razor"));
    }

    void HtmlComment()
    {
        int start = i;
        int at = t.IndexOf("-->", i + 4, StringComparison.Ordinal);
        i = at < 0 ? t.Length : at + 3;
        parts.Add(Scanners.Make(t, start, i, "html"));
    }

    void Markup(bool element)
    {
        int depth = 0;
        while (i < t.Length)
        {
            if (Starts("@*")) { RazorComment(); continue; }
            if (Starts("<!--")) { HtmlComment(); continue; }
            if (Starts("@@")) { i += 2; continue; }
            if (At() == '@') { Transition(); continue; }
            if (element && At() == '<')
            {
                if (At(1) == '/')
                {
                    int gt = t.IndexOf('>', i);
                    i = gt < 0 ? t.Length : gt + 1;
                    if (--depth <= 0) return;
                    continue;
                }
                if (IdentifierStart(At(1)))
                {
                    if (!Tag()) depth++;
                    if (depth == 0) return;
                    continue;
                }
            }
            i++;
        }
    }

    bool Tag()
    {
        i++;
        string name = Identifier().ToLowerInvariant();
        while (i < t.Length && t[i] != '>')
        {
            char c = t[i];
            if (c is '"' or '\'')
            {
                i++;
                while (i < t.Length && t[i] != c)
                {
                    if (Starts("@(")) { i++; Balanced(); continue; }
                    i++;
                }
                i++;
                continue;
            }
            if (Starts("@(")) { i++; Balanced(); continue; }
            i++;
        }
        bool selfClosing = i > 0 && i < t.Length && t[i - 1] == '/';
        i++;
        return selfClosing || VoidElements.Contains(name);
    }

    void Transition()
    {
        if (At(1) == '{') { i += 2; CodeBlock(); return; }
        if (At(1) == '(') { i++; Balanced(); return; }
        if (At(1) == ':') { i += 2; return; }
        if (!IdentifierStart(At(1))) { i++; return; }
        int start = i;
        i++;
        string word = Identifier();
        if (word is "code" or "functions")
        {
            int after = i;
            SkipWhitespace();
            if (At() == '{') { i++; CodeBlock(); return; }
            i = after;
            return;
        }
        if (Controls.Contains(word) || (word == "using" && NextIs('(')))
        {
            Control();
            return;
        }
        i = start + 1;
        Implicit();
    }

    bool NextIs(char c)
    {
        int k = i;
        while (k < t.Length && char.IsWhiteSpace(t[k])) k++;
        return k < t.Length && t[k] == c;
    }

    void Implicit()
    {
        Identifier();
        while (i < t.Length)
        {
            if (At() == '.' && IdentifierStart(At(1))) { i++; Identifier(); continue; }
            if (At() is '(' or '[') { Balanced(); continue; }
            break;
        }
    }

    void Control()
    {
        SkipWhitespace();
        if (At() == '(') { Balanced(); SkipWhitespace(); }
        if (At() != '{') return;
        i++;
        CodeBlock();
        while (true)
        {
            int resume = i;
            SkipWhitespace();
            if (KeywordHere("else"))
            {
                i += 4;
                SkipWhitespace();
                if (KeywordHere("if")) { i += 2; SkipWhitespace(); if (At() == '(') Balanced(); SkipWhitespace(); }
            }
            else if (KeywordHere("catch"))
            {
                i += 5;
                SkipWhitespace();
                if (At() == '(') Balanced();
                SkipWhitespace();
            }
            else if (KeywordHere("finally"))
            {
                i += 7;
                SkipWhitespace();
            }
            else if (KeywordHere("while"))
            {
                i += 5;
                SkipWhitespace();
                if (At() == '(') Balanced();
                if (NextIs(';')) { SkipWhitespace(); i++; }
                return;
            }
            else
            {
                i = resume;
                return;
            }
            if (At() != '{') return;
            i++;
            CodeBlock();
        }
    }

    bool KeywordHere(string keyword) => Starts(keyword) && !IdentifierChar(At(keyword.Length));

    void Balanced()
    {
        char open = At();
        char close = open == '(' ? ')' : open == '[' ? ']' : '}';
        int depth = 0;
        while (i < t.Length)
        {
            char c = t[i];
            if (c is '"' or '$' && IsStringStart()) { CsString(); continue; }
            if (c == '@' && At(1) is '"' or '$') { CsString(); continue; }
            if (c == '\'') { CharLiteral(); continue; }
            if (c == open) depth++;
            else if (c == close && --depth == 0) { i++; return; }
            i++;
        }
    }

    bool IsStringStart()
    {
        if (At() == '"') return true;
        int k = i;
        while (k < t.Length && t[k] == '$') k++;
        if (k < t.Length && t[k] == '@') k++;
        return k < t.Length && t[k] == '"';
    }

    void CsString()
    {
        int dollars = 0;
        bool verbatim = false;
        while (At() is '$' or '@')
        {
            if (At() == '$') dollars++;
            else verbatim = true;
            i++;
        }
        int quotes = 0;
        while (At(quotes) == '"') quotes++;
        if (quotes >= 3)
        {
            i += quotes;
            string closing = new('"', quotes);
            int at = t.IndexOf(closing, i, StringComparison.Ordinal);
            i = at < 0 ? t.Length : at + quotes;
            while (At() == '"') i++;
            return;
        }
        i++;
        if (quotes == 2) { i++; return; }
        while (i < t.Length)
        {
            char c = t[i];
            if (verbatim && c == '"')
            {
                if (At(1) == '"') { i += 2; continue; }
                i++;
                return;
            }
            if (!verbatim && c == '\\') { i += 2; continue; }
            if (!verbatim && c == '"') { i++; return; }
            if (!verbatim && c == '\n') return;
            if (dollars > 0 && c == '{')
            {
                if (At(1) == '{') { i += 2; continue; }
                i++;
                Interpolation();
                continue;
            }
            i++;
        }
    }

    void Interpolation()
    {
        int depth = 0;
        while (i < t.Length)
        {
            char c = t[i];
            if (IsStringStart() || (c == '@' && At(1) is '"' or '$')) { CsString(); continue; }
            if (c == '\'') { CharLiteral(); continue; }
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']') depth--;
            else if (c == '}')
            {
                if (depth == 0) { i++; return; }
                depth--;
            }
            i++;
        }
    }

    void CharLiteral()
    {
        int k = i + 1;
        if (k < t.Length && t[k] == '\\') k += 2;
        else k++;
        int limit = Math.Min(t.Length, i + 12);
        while (k < limit && t[k] != '\'') k++;
        i = k < limit ? k + 1 : i + 1;
    }

    void CodeBlock()
    {
        int depth = 1;
        bool statementStart = true;
        while (i < t.Length)
        {
            char c = t[i];
            if (c == '/' && At(1) == '/')
            {
                int start = i;
                i = Scanners.LineEnd(t, i);
                parts.Add(Scanners.Make(t, start, i, Scanners.SlashKind(t, start)));
                continue;
            }
            if (c == '/' && At(1) == '*')
            {
                int start = i;
                int at = t.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = at < 0 ? t.Length : at + 2;
                parts.Add(Scanners.Make(t, start, i, Scanners.SlashKind(t, start)));
                continue;
            }
            if (Starts("@*")) { RazorComment(); continue; }
            if (Starts("@<")) { i++; Markup(element: true); statementStart = true; continue; }
            if (Starts("@:")) { i = Scanners.LineEnd(t, i); statementStart = true; continue; }
            if (IsStringStart() || (c == '@' && At(1) is '"' or '$')) { CsString(); statementStart = false; continue; }
            if (c == '\'') { CharLiteral(); statementStart = false; continue; }
            if (c == '{') { depth++; statementStart = true; i++; continue; }
            if (c == '}')
            {
                i++;
                if (--depth == 0) return;
                statementStart = true;
                continue;
            }
            if (c == ';') { statementStart = true; i++; continue; }
            if (c == '<' && statementStart && IdentifierStart(At(1))) { Markup(element: true); statementStart = true; continue; }
            if (!char.IsWhiteSpace(c)) statementStart = c == ':' && At(1) != ':' && (i == 0 || t[i - 1] != ':');
            i++;
        }
    }
}

sealed record StripResult(string Text, int CommentLinesDeleted, int BlankLinesDeleted, List<(int Start, int End, string Replacement)> Edits)
{
    public int Moved(int position) =>
        position - Edits.Where(e => e.End <= position).Sum(e => e.End - e.Start - e.Replacement.Length);
}

static class Stripper
{
    static bool IsHorizontalSpace(char c) => c is ' ' or '\t';

    public static StripResult Strip(SourceFile file, IReadOnlyCollection<Block> blocks)
    {
        string t = file.Text;
        var edits = new List<(int Start, int End, string Replacement)>();
        int lineCount = file.LineStarts.Length;
        var deleted = new bool[lineCount];
        foreach (var block in blocks)
        {
            int startLine = block.StartLine - 1, endLine = block.EndLine - 1;
            if (!block.CodeBefore && !block.CodeAfter)
            {
                for (int line = startLine; line <= endLine; line++) deleted[line] = true;
            }
            else if (block.CodeBefore && !block.CodeAfter)
            {
                int start = block.Start;
                while (start > file.LineStart(startLine) && IsHorizontalSpace(t[start - 1])) start--;
                edits.Add((start, file.LineContentEnd(endLine), ""));
            }
            else if (!block.CodeBefore && block.CodeAfter)
            {
                int end = block.End;
                while (end < t.Length && IsHorizontalSpace(t[end])) end++;
                edits.Add((block.Start, end, ""));
            }
            else
            {
                int end = block.End;
                bool spaceBefore = IsHorizontalSpace(t[block.Start - 1]), spaceAfter = IsHorizontalSpace(t[end]);
                if (spaceBefore && spaceAfter)
                {
                    while (end < t.Length && IsHorizontalSpace(t[end])) end++;
                    edits.Add((block.Start, end, ""));
                }
                else if (!spaceBefore && !spaceAfter && NeedsSpace(t[block.Start - 1], t[end])) edits.Add((block.Start, end, " "));
                else edits.Add((block.Start, end, ""));
            }
        }
        int commentLines = deleted.Count(d => d);
        int blankLines = 0;
        int lastLine = lineCount - (file.LineStart(lineCount - 1) == t.Length && lineCount > 1 ? 1 : 0);
        var runs = new List<(int First, int Last)>();
        for (int line = 0; line < lineCount; line++)
        {
            if (!deleted[line]) continue;
            int last = line;
            while (last + 1 < lineCount && deleted[last + 1]) last++;
            runs.Add((line, last));
            line = last;
        }
        foreach (var (first, last) in runs)
        {
            int previous = first - 1;
            while (previous >= 0 && deleted[previous]) previous--;
            int next = last + 1;
            while (next < lastLine && deleted[next]) next++;
            bool previousBlank = previous >= 0 && file.IsBlankLine(previous);
            bool nextBlank = next < lastLine && file.IsBlankLine(next);
            string previousCode = previous >= 0 ? CodeOf(file, previous) : "";
            string nextCode = next < lastLine ? CodeOf(file, next) : "";
            if (nextBlank && (previous < 0 || previousBlank || previousCode.EndsWith('{')))
            {
                deleted[next] = true;
                blankLines++;
            }
            else if (previousBlank && (next >= lastLine || nextCode.StartsWith('}')))
            {
                deleted[previous] = true;
                blankLines++;
            }
        }
        for (int line = 0; line < lineCount; line++)
            if (deleted[line]) edits.Add((file.LineStart(line), file.LineFullEnd(line), ""));
        edits.Sort((a, b) => a.Start.CompareTo(b.Start));
        var output = new StringBuilder(t.Length);
        int at = 0;
        foreach (var edit in edits)
        {
            if (edit.Start < at) throw new CommentToolException($"{file.Path}: overlapping deletions at character {edit.Start}.");
            output.Append(t, at, edit.Start - at).Append(edit.Replacement);
            at = edit.End;
        }
        output.Append(t, at, t.Length - at);
        return new StripResult(output.ToString(), commentLines, blankLines, edits);
    }

    static string CodeOf(SourceFile file, int line)
    {
        var code = new StringBuilder();
        for (int i = file.LineStart(line); i < file.LineContentEnd(line); i++)
            if (!file.CommentMask[i]) code.Append(file.Text[i]);
        return code.ToString().Trim();
    }

    static bool NeedsSpace(char before, char after) =>
        !"()[]{},;.".Contains(before) && !"()[]{},;.".Contains(after);

    public static void Verify(SourceFile file, IReadOnlyCollection<Block> blocks, string stripped)
    {
        var after = new SourceFile { Path = file.Path, Preamble = file.Preamble, Text = stripped };
        int expected = file.Parts.Count(p => p.Exemption is null) - blocks.Sum(b => b.Parts);
        int remaining = after.Parts.Count(p => p.Exemption is null);
        if (remaining != expected)
            throw new CommentToolException($"{file.Path}: the strip leaves {remaining} comments where {expected} were to remain.");
        if (after.Parts.Count(p => p.Exemption is not null) != file.Parts.Count(p => p.Exemption is not null))
            throw new CommentToolException($"{file.Path}: the strip changes the exempt comments.");
        if (file.Extension != ".cs") return;
        var before = CSharp.Tokens(file.Text);
        var now = CSharp.Tokens(stripped);
        int index = 0;
        while (index < before.Count && index < now.Count && before[index] == now[index]) index++;
        if (index != before.Count || index != now.Count)
            throw new CommentToolException(
                $"{file.Path}: the token stream changes at token {index}: \"{(index < before.Count ? before[index] : "end")}\" became \"{(index < now.Count ? now[index] : "end")}\".");
    }
}

sealed record IndexEntry(string Id, string File, int StartLine, int EndLine, string Kind, int CharStart, int CharEnd, string Hash);

static class Commands
{
    const string DefaultBaseline = "tools/comment-baseline.tsv";
    const int ShardBlocks = 200;
    const int ShardBytes = 60_000;

    static List<SourceFile> LoadAll(string repo, string root)
    {
        var files = new List<SourceFile>();
        foreach (string path in Repository.Files(repo))
            if (File.Exists(Path.Combine(root, path))) files.Add(SourceFile.Load(root, path));
        return files;
    }

    public static int Count(string repo, Options options)
    {
        string root = Path.GetFullPath(options.Value("root") ?? repo);
        var files = LoadAll(repo, root);
        var rows = new List<string[]>();
        var header = new[] { "Extension", "Files", "Files with comments", "Comment blocks", "Comment lines", "Lines strip deletes" };
        var totals = new int[5];
        foreach (bool generated in new[] { false, true })
        {
            var group = files.Where(f => f.Generated == generated).ToList();
            if (group.Count == 0) continue;
            var groupTotals = new int[5];
            foreach (var byExtension in group.GroupBy(f => f.Extension).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var counts = new int[5];
                foreach (var file in byExtension)
                {
                    counts[0]++;
                    if (file.Blocks.Count > 0) counts[1]++;
                    counts[2] += file.Blocks.Count;
                    counts[3] += file.CommentLines().Count;
                    if (!generated && file.Blocks.Count > 0)
                        counts[4] += file.LineCountTotal - SourceFile.LineCount(Stripper.Strip(file, file.Blocks).Text);
                }
                rows.Add([(generated ? "Generated/ " : "") + byExtension.Key, .. counts.Select(Number)]);
                for (int k = 0; k < 5; k++) groupTotals[k] += counts[k];
            }
            rows.Add([generated ? "Generated/ total" : "Hand-written total", .. groupTotals.Select(Number)]);
            for (int k = 0; k < 5; k++) totals[k] += groupTotals[k];
        }
        rows.Add(["Total", .. totals.Select(Number)]);
        PrintTable(header, rows);

        var exempt = files.SelectMany(f => f.Parts.Where(p => p.Exemption is not null).Select(p => (f, p))).GroupBy(x => x.p.Exemption!).ToList();
        if (exempt.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Exempt comments:");
            foreach (var kind in exempt.OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var first = kind.First();
                string example = first.f.Text[first.p.Start..first.p.End].Split('\n')[0].Trim();
                Console.WriteLine($"  {kind.Key}: {kind.Count()} in {kind.Select(x => x.f.Path).Distinct().Count()} files, e.g. {first.f.Path}: {example}");
            }
        }
        var csharp = files.Where(f => f.Extension == ".cs").ToList();
        var unparsed = csharp.Where(f => CSharp.Problems(f.Text).Count > 0).Select(f => f.Path).ToList();
        var disabled = csharp.Where(f => CSharp.DisabledTextHasCommentMarker(f.Text)).Select(f => f.Path).ToList();
        foreach (string path in unparsed) Console.WriteLine($"warning: {path} has C# syntax errors; its comments may be misread.");
        foreach (string path in disabled) Console.WriteLine($"warning: {path} has // or /* in an inactive #if region, which this tool does not read.");
        return 0;
    }

    static string Number(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    static void PrintTable(string[] header, List<string[]> rows)
    {
        var widths = header.Select((h, k) => Math.Max(h.Length, rows.Max(r => r[k].Length))).ToArray();
        string Line(string[] cells) => "| " + string.Join(" | ", cells.Select((c, k) => k == 0 ? c.PadRight(widths[k]) : c.PadLeft(widths[k]))) + " |";
        Console.WriteLine(Line(header));
        Console.WriteLine("|" + string.Join("|", widths.Select((w, k) => k == 0 ? new string('-', w + 2) : new string('-', w + 1) + ":")) + "|");
        foreach (var row in rows) Console.WriteLine(Line(row));
    }

    static string Area(string path)
    {
        var segments = path.Split('/')[..^1];
        return segments.Length == 0 ? "." : string.Join('/', segments.Take(4));
    }

    static string Slug(string area)
    {
        string slug = area.StartsWith("src/", StringComparison.Ordinal) ? area[4..] : area;
        slug = slug.Replace("FellowshipSim.", "", StringComparison.Ordinal).ToLowerInvariant();
        slug = Regex.Replace(slug, "[^a-z0-9]+", "-").Trim('-');
        return slug.Length == 0 ? "root" : slug;
    }

    static string CommonArea(IEnumerable<string> areas)
    {
        var split = areas.Select(a => a.Split('/')).ToList();
        int n = 0;
        while (split.All(s => s.Length > n && s[n] == split[0][n])) n++;
        return n == 0 ? "." : string.Join('/', split[0].Take(n));
    }

    static string Entry(SourceFile file, Block block, string id)
    {
        var text = new StringBuilder();
        text.Append("### ").Append(id).Append(' ').Append(file.Path).Append(':').Append(block.StartLine).Append(' ').Append(block.Kind).Append('\n');
        text.Append(block.Text.Replace("\r\n", "\n")).Append('\n');
        text.Append("--- code\n");
        int lineCount = file.LineCountTotal;
        if (block.CodeBefore || block.CodeAfter)
        {
            for (int line = Math.Max(0, block.StartLine - 3); line <= Math.Min(lineCount - 1, block.EndLine + 1); line++)
                text.Append(file.LineText(line)).Append('\n');
        }
        else
        {
            int taken = 0;
            for (int line = block.EndLine; line < lineCount && taken < 10; line++)
            {
                if (file.IsBlankLine(line) || file.IsCommentOnlyLine(line)) continue;
                text.Append(file.LineText(line)).Append('\n');
                taken++;
            }
        }
        text.Append('\n');
        return text.ToString();
    }

    public static int Extract(string repo, Options options)
    {
        string output = Path.GetFullPath(options.Required("out"));
        Directory.CreateDirectory(output);
        foreach (string old in Directory.EnumerateFiles(output, "*.txt")) File.Delete(old);
        var files = LoadAll(repo, repo).Where(f => !f.Generated && f.Blocks.Count > 0)
            .OrderBy(f => Area(f.Path), StringComparer.Ordinal).ThenBy(f => f.Path, StringComparer.Ordinal).ToList();

        var index = new List<IndexEntry>();
        var entries = new List<(SourceFile File, string Text)>();
        int next = 0;
        foreach (var file in files)
        {
            foreach (var block in file.Blocks)
            {
                string id = (++next).ToString("D6", CultureInfo.InvariantCulture);
                index.Add(new IndexEntry(id, file.Path, block.StartLine, block.EndLine, block.Kind, block.Start, block.End, block.Hash));
                entries.Add((file, Entry(file, block, id)));
            }
        }

        var chunks = new List<(string Area, bool Whole, List<(SourceFile File, string Text)> Entries)>();
        foreach (var area in entries.GroupBy(e => Area(e.File.Path)))
        {
            var areaChunks = new List<List<(SourceFile, string)>> { new() };
            foreach (var fileEntries in area.GroupBy(e => e.File.Path))
            {
                var current = areaChunks[^1];
                int bytes = current.Sum(e => Encoding.UTF8.GetByteCount(e.Item2));
                int fileBytes = fileEntries.Sum(e => Encoding.UTF8.GetByteCount(e.Text));
                if (current.Count > 0 && (current.Count + fileEntries.Count() > ShardBlocks || bytes + fileBytes > ShardBytes))
                {
                    current = [];
                    areaChunks.Add(current);
                }
                foreach (var entry in fileEntries)
                {
                    bytes = current.Sum(e => Encoding.UTF8.GetByteCount(e.Item2));
                    bool full = current.Count >= ShardBlocks || bytes + Encoding.UTF8.GetByteCount(entry.Text) > ShardBytes;
                    if (full && current.Count > 0 && current.All(e => e.Item1.Path == entry.File.Path))
                    {
                        current = [];
                        areaChunks.Add(current);
                    }
                    current.Add(entry);
                }
            }
            foreach (var chunk in areaChunks.Where(c => c.Count > 0)) chunks.Add((area.Key, areaChunks.Count == 1, chunk));
        }

        var shards = new List<(List<string> Areas, List<(SourceFile File, string Text)> Entries)>();
        foreach (var chunk in chunks)
        {
            if (shards.Count > 0 && chunk.Whole)
            {
                var last = shards[^1];
                bool samePrefix = Prefix(last.Areas[0]) == Prefix(chunk.Area);
                bool fits = last.Entries.Count + chunk.Entries.Count <= ShardBlocks
                    && last.Entries.Concat(chunk.Entries).Sum(e => Encoding.UTF8.GetByteCount(e.Text)) <= ShardBytes;
                bool lastWhole = chunks.Count(c => c.Area == last.Areas[^1]) == 1;
                if (samePrefix && fits && lastWhole)
                {
                    last.Areas.Add(chunk.Area);
                    last.Entries.AddRange(chunk.Entries);
                    continue;
                }
            }
            shards.Add(([chunk.Area], [.. chunk.Entries]));
        }

        var shardTable = new StringBuilder("shard\tarea\tfiles\tblocks\n");
        for (int k = 0; k < shards.Count; k++)
        {
            string area = CommonArea(shards[k].Areas);
            string name = $"{k + 1:D3}-{Slug(area)}.txt";
            File.WriteAllText(Path.Combine(output, name), string.Concat(shards[k].Entries.Select(e => e.Text)), new UTF8Encoding(false));
            shardTable.Append(CultureInfo.InvariantCulture, $"{name}\t{area}\t{shards[k].Entries.Select(e => e.File.Path).Distinct().Count()}\t{shards[k].Entries.Count}\n");
        }
        WriteIndex(Path.Combine(output, "index.tsv"), index);
        File.WriteAllText(Path.Combine(output, "shards.tsv"), shardTable.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"{next} blocks in {files.Count} files, {shards.Count} shards, in {output}");
        return 0;
    }

    static string Prefix(string area)
    {
        var segments = area.Split('/');
        return string.Join('/', segments.Take(segments[0] is "src" or "tests" ? 2 : 1));
    }

    static List<IndexEntry> ReadIndex(string path) =>
        [.. File.ReadAllLines(path).Skip(1).Where(l => l.Length > 0).Select(l => l.Split('\t')).Select(c =>
            new IndexEntry(c[0], c[1], int.Parse(c[2], CultureInfo.InvariantCulture), int.Parse(c[3], CultureInfo.InvariantCulture), c[4],
                int.Parse(c[5], CultureInfo.InvariantCulture), int.Parse(c[6], CultureInfo.InvariantCulture), c[7]))];

    public static int Strip(string repo, Options options)
    {
        var index = ReadIndex(Path.GetFullPath(options.Required("index")));
        string idsArgument = options.Required("ids");
        var chosen = idsArgument == "all"
            ? index
            : File.ReadAllLines(Path.GetFullPath(idsArgument)).Select(l => l.Trim()).Where(l => l.Length > 0).Select(id =>
                index.FirstOrDefault(e => e.Id == id) ?? throw new CommentToolException($"Id {id} is not in the index.")).ToList();
        bool dryRun = options.Flag("dry-run");
        string? mirror = dryRun ? Path.GetFullPath(options.Required("out")) : null;

        var byFile = chosen.GroupBy(e => e.File).ToDictionary(g => g.Key, g => g.ToList());
        var results = new Dictionary<string, (SourceFile File, StripResult Result, int Blocks)>(StringComparer.Ordinal);
        foreach (var (path, entries) in byFile)
        {
            var file = SourceFile.Load(repo, path);
            var selected = new List<Block>();
            foreach (var entry in entries)
            {
                if (entry.CharEnd > file.Text.Length || TextHash.Of(file.Text[entry.CharStart..entry.CharEnd]) != entry.Hash)
                    throw new CommentToolException($"{path}:{entry.StartLine}: comment {entry.Id} does not match the index. Nothing was written; extract again.");
                selected.Add(file.Blocks.FirstOrDefault(b => b.Start == entry.CharStart && b.End == entry.CharEnd)
                    ?? throw new CommentToolException($"{path}:{entry.StartLine}: comment {entry.Id} is not a comment block of the file now. Nothing was written; extract again."));
            }
            var result = Stripper.Strip(file, selected);
            Stripper.Verify(file, selected, result.Text);
            results[path] = (file, result, selected.Count);
        }

        if (mirror is not null)
        {
            foreach (string path in Repository.Files(repo).Where(p => !Repository.IsGenerated(p)))
            {
                string target = Path.Combine(mirror, path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (results.TryGetValue(path, out var done)) File.WriteAllBytes(target, done.File.Bytes(done.Result.Text));
                else File.Copy(Path.Combine(repo, path), target, overwrite: true);
            }
        }
        else
        {
            foreach (var (path, done) in results) File.WriteAllBytes(Path.Combine(repo, path), done.File.Bytes(done.Result.Text));
            var stripped = chosen.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            var remaining = new List<IndexEntry>();
            foreach (var entry in index.Where(e => !stripped.Contains(e.Id)))
            {
                if (!results.TryGetValue(entry.File, out var done))
                {
                    remaining.Add(entry);
                    continue;
                }
                int start = done.Result.Moved(entry.CharStart), end = start + (entry.CharEnd - entry.CharStart);
                int[] lineStarts = SourceFile.ComputeLineStarts(done.Result.Text);
                int LineOf(int position)
                {
                    int found = Array.BinarySearch(lineStarts, position);
                    return found >= 0 ? found : ~found - 1;
                }
                remaining.Add(entry with { CharStart = start, CharEnd = end, StartLine = LineOf(start) + 1, EndLine = LineOf(end - 1) + 1 });
            }
            WriteIndex(Path.GetFullPath(options.Required("index")), remaining);
        }
        Console.WriteLine($"{results.Values.Sum(r => r.Blocks)} blocks deleted from {results.Count} files: {results.Values.Sum(r => r.Result.CommentLinesDeleted)} comment lines and {results.Values.Sum(r => r.Result.BlankLinesDeleted)} blank lines{(dryRun ? $", in {mirror}" : "; the index has the remaining comments' new places")}.");
        return 0;
    }

    const string IndexHeader = "id\tfile\tstart_line\tend_line\tkind\tchar_start\tchar_end\thash\n";

    static string IndexLine(IndexEntry e) =>
        string.Create(CultureInfo.InvariantCulture, $"{e.Id}\t{e.File}\t{e.StartLine}\t{e.EndLine}\t{e.Kind}\t{e.CharStart}\t{e.CharEnd}\t{e.Hash}\n");

    static void WriteIndex(string path, IEnumerable<IndexEntry> entries) =>
        File.WriteAllText(path, IndexHeader + string.Concat(entries.Select(IndexLine)), new UTF8Encoding(false));

    public static int Check(string repo, Options options)
    {
        string baselinePath = Path.Combine(repo, options.Value("baseline") ?? DefaultBaseline);
        bool exists = File.Exists(baselinePath);
        var baseline = exists
            ? File.ReadAllLines(baselinePath).Where(l => l.Length > 0).Select(l => l.Split('\t'))
                .ToDictionary(c => c[0], c => int.Parse(c[1], CultureInfo.InvariantCulture), StringComparer.Ordinal)
            : new Dictionary<string, int>(StringComparer.Ordinal);
        var files = LoadAll(repo, repo).ToDictionary(f => f.Path, StringComparer.Ordinal);
        var lines = files.Values.ToDictionary(f => f.Path, f => f.CommentLines(), StringComparer.Ordinal);

        if (options.Flag("update"))
        {
            var updated = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var (path, commentLines) in lines)
            {
                int count = commentLines.Count;
                int limit = exists ? Math.Min(count, baseline.GetValueOrDefault(path)) : count;
                if (limit > 0) updated[path] = limit;
            }
            File.WriteAllText(baselinePath, string.Concat(updated.Select(kv => $"{kv.Key}\t{kv.Value}\n")), new UTF8Encoding(false));
            Console.WriteLine($"{Path.GetRelativePath(repo, baselinePath).Replace('\\', '/')}: {updated.Count} files, {updated.Values.Sum()} comment lines.");
            baseline = new Dictionary<string, int>(updated, StringComparer.Ordinal);
        }

        var over = lines.Where(kv => kv.Value.Count > baseline.GetValueOrDefault(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        var under = baseline.Where(kv => lines.GetValueOrDefault(kv.Key)?.Count is not { } n || n < kv.Value)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        string baselineName = Path.GetRelativePath(repo, baselinePath).Replace('\\', '/');
        if (over.Count > 0)
        {
            Console.WriteLine("Comments are banned in this repository. A reason for the code belongs in an ADR under docs/adr/, not in a comment.");
            Console.WriteLine($"These files have more comment lines than {baselineName} allows:");
            foreach (var (path, commentLines) in over)
            {
                Console.WriteLine($"{path}: {commentLines.Count} comment lines, baseline {baseline.GetValueOrDefault(path)}");
                foreach (var (line, text) in commentLines) Console.WriteLine($"{path}({line + 1}): {text}");
            }
        }
        if (under.Count > 0)
        {
            if (over.Count > 0) Console.WriteLine();
            Console.WriteLine($"These files have fewer comment lines than {baselineName} has for them. Run `dotnet run tools/comments.cs -- check --update` to lower the baseline:");
            foreach (var (path, limit) in under) Console.WriteLine($"{path}: {lines.GetValueOrDefault(path)?.Count ?? 0} comment lines, baseline {limit}");
        }
        if (over.Count == 0 && under.Count == 0) Console.WriteLine($"No file has more or fewer comment lines than {baselineName}.");
        return over.Count > 0 || under.Count > 0 ? 1 : 0;
    }
}
