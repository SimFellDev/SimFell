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
    const int UsageExitCode = 2;
    const string CountCommand = "count";
    const string ExtractCommand = "extract";
    const string StripCommand = "strip";
    const string CheckCommand = "check";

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
            return UsageExitCode;
        }
        try
        {
            var options = Options.Parse(args[1..]);
            var repo = Repository.Root();
            return args[0] switch
            {
                CountCommand => Commands.Count(repo, options),
                ExtractCommand => Commands.Extract(repo, options),
                StripCommand => Commands.Strip(repo, options),
                CheckCommand => Commands.Check(repo, options),
                _ => throw new CommentToolException($"Unknown command {args[0]}.\n{Usage}"),
            };
        }
        catch (CommentToolException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
}

sealed class Options
{
    public const string DryRunFlag = "dry-run";
    public const string UpdateFlag = "update";
    const string OptionPrefix = "--";

    readonly Dictionary<string, string> values = [];
    readonly HashSet<string> flags = [];

    public static Options Parse(string[] args)
    {
        var options = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith(OptionPrefix, StringComparison.Ordinal)) throw new CommentToolException($"Unexpected argument {arg}.");
            var name = arg[OptionPrefix.Length..];
            if (name is DryRunFlag or UpdateFlag) options.flags.Add(name);
            else if (i + 1 < args.Length) options.values[name] = args[++i];
            else throw new CommentToolException($"--{name} has no value.");
        }
        return options;
    }

    public string? Value(string name) => values.GetValueOrDefault(name);
    public string Required(string name) => Value(name) ?? throw new CommentToolException($"--{name} is required.");
    public bool Flag(string name) => flags.Contains(name);
}

static class FileExtension
{
    public const string CSharpSource = ".cs";
    public const string Razor = ".razor";
    public const string JavaScript = ".js";
    public const string JavaScriptModule = ".mjs";
    public const string Css = ".css";
    public const string Shell = ".sh";
    public const string PowerShellScript = ".ps1";
    public const string Yaml = ".yml";
    public const string ProjectFile = ".csproj";
    public const string BuildProps = ".props";
    public const string Solution = ".slnx";
    public const string Html = ".html";
}

static class CommentKind
{
    public const string Doc = "doc";
    public const string Line = "line";
    public const string Block = "block";
    public const string Css = "css";
    public const string Html = "html";
    public const string Hash = "hash";
    public const string Razor = "razor";
    public const string Trailing = "trailing";
}

static class Repository
{
    const string GeneratedFolder = "Generated";

    static readonly string[] Extensions =
    [
        FileExtension.CSharpSource, FileExtension.Razor, FileExtension.JavaScript, FileExtension.JavaScriptModule, FileExtension.Css, FileExtension.Shell,
        FileExtension.PowerShellScript, FileExtension.Yaml, FileExtension.ProjectFile, FileExtension.BuildProps, FileExtension.Solution, FileExtension.Html,
    ];

    public static string Root() => Git(Directory.GetCurrentDirectory(), "rev-parse", "--show-toplevel").Trim();

    public static List<string> Files(string repo) =>
        [.. Git(repo, "ls-files", "-z").Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path => Extensions.Contains(Path.GetExtension(path)))
            .Order(StringComparer.Ordinal)];

    public static bool IsGenerated(string path) => path.Split('/').Contains(GeneratedFolder);

    static string Git(string directory, params string[] args)
    {
        var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, WorkingDirectory = directory, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var git = Process.Start(start) ?? throw new CommentToolException("git did not start.");
        var output = git.StandardOutput.ReadToEnd();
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
    const int HashLength = 16;

    public static string Of(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..HashLength];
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
        var bytes = File.ReadAllBytes(System.IO.Path.Combine(root, path));
        var bom = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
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
        for (var i = 0; i < text.Length; i++)
            if (text[i] == '\n') starts.Add(i + 1);
        return [.. starts];
    }

    public static int LineCount(string text) =>
        text.Length == 0 ? 0 : text.Count(c => c == '\n') + (text[^1] == '\n' ? 0 : 1);

    public int LineCountTotal => LineStarts.Length - (Text.Length > 0 && Text[^1] == '\n' ? 1 : 0);

    public int LineOf(int position)
    {
        var index = Array.BinarySearch(LineStarts, position);
        return index >= 0 ? index : ~index - 1;
    }

    public int LineStart(int line) => LineStarts[line];

    public int LineContentEnd(int line)
    {
        var end = line + 1 < LineStarts.Length ? LineStarts[line + 1] : Text.Length;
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
                for (var i = part.Start; i < part.End; i++) commentMask[i] = true;
            return commentMask;
        }
    }

    public bool IsCommentOnlyLine(int line)
    {
        var comment = false;
        for (var i = LineStart(line); i < LineContentEnd(line); i++)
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
            for (var line = LineOf(part.Start); line <= LineOf(Math.Max(part.Start, part.End - 1)); line++)
            {
                var from = Math.Max(part.Start, LineStart(line));
                var to = Math.Min(part.End, LineContentEnd(line));
                if (from >= to) continue;
                var piece = Text[from..to].Trim();
                if (piece.Length == 0) continue;
                lines[line] = lines.TryGetValue(line, out var earlier) ? earlier + " " + piece : piece;
            }
        }
        return lines;
    }

    bool CodeBefore(int position)
    {
        for (var i = position - 1; i >= 0 && Text[i] != '\n'; i--)
            if (!char.IsWhiteSpace(Text[i])) return true;
        return false;
    }

    bool CodeAfter(int position)
    {
        for (var i = position; i < Text.Length && Text[i] != '\n'; i++)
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
                var joins = run.Count > 0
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
        var start = run[0].Start;
        var end = run[^1].End;
        var before = CodeBefore(start);
        var after = CodeAfter(end);
        return new Block(start, end, before ? CommentKind.Trailing : run[0].Kind, LineOf(start) + 1, LineOf(end - 1) + 1, before, after,
            Text[start..end], run.Count);
    }
}

static class Exemptions
{
    const string ShebangPrefix = "#!";
    const string SourceMapPrefix = "//# sourceMappingURL=";
    const string LegacySourceMapPrefix = "//@ sourceMappingURL=";
    const string PowerShellRequiresPrefix = "#Requires ";
    const string LicenceBlockPrefix = "/*!";

    static readonly Regex ToolDirective = new(
        @"^(//|/\*+|#|<!--|@\*)\s*(ReSharper (disable|restore|enable)|resharper_|eslint-|eslint\s|eslint$|global\s+\w|jshint|prettier-ignore|stylelint-|shellcheck\s|@ts-(check|nocheck|ignore|expect-error)|istanbul ignore|c8 ignore|yaml-language-server:|webpackChunkName|@vite-ignore|<reference\s)",
        RegexOptions.Compiled);

    static readonly Regex LicenceNotice = new(@"SPDX-License-Identifier|@license|Licensed under the|Copyright \(c\)|Copyright ©|All rights reserved",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string? Of(string text, int start)
    {
        if (start == 0 && text.StartsWith(ShebangPrefix, StringComparison.Ordinal)) return "shebang";
        if (Regex.IsMatch(text, @"^//\s*<auto-generated")) return "auto-generated header";
        if (text.StartsWith(SourceMapPrefix, StringComparison.Ordinal) || text.StartsWith(LegacySourceMapPrefix, StringComparison.Ordinal))
            return "source map directive";
        if (text.StartsWith(PowerShellRequiresPrefix, StringComparison.Ordinal)) return "PowerShell #Requires directive";
        if (ToolDirective.IsMatch(text)) return "tool directive";
        if (text.StartsWith(LicenceBlockPrefix, StringComparison.Ordinal) || LicenceNotice.IsMatch(text)) return "licence notice";
        return null;
    }
}

static class Scanners
{
    public const string BlockCommentOpen = "/*";
    public const string BlockCommentClose = "*/";
    public const string HtmlCommentOpen = "<!--";
    public const string HtmlCommentClose = "-->";
    public const int EscapeSequenceLength = 2;
    public const int EscapedDelimiterLength = 2;
    const string DocLinePrefix = "///";
    const string PlainLinePrefix = "////";
    const string DocBlockPrefix = "/**";
    const string EmptyBlockComment = "/**/";
    const string InterpolationOpen = "${";
    const string InterpolationClose = "}";
    const string PowerShellBlockOpen = "<#";
    const string PowerShellBlockClose = "#>";
    const string HeredocOpen = "<<";
    const string HeredocTabsMarker = "-";
    const string ShellArgumentCount = "$#";
    const string RegexPrecedingCharacters = "(,=:[!&|?{};+-*%<>~^";
    const string HashCommentPrecedingCharacters = ";|&(";
    const string PowerShellCommentPrecedingCharacters = ";|({";
    const string SrcAttribute = "src=";
    const int HereStringOpeningLength = 2;
    const int HeredocHeaderWindow = 80;
    const int HeredocTabsGroup = 1;
    const int HeredocWordGroup = 3;

    public static List<Part> Scan(SourceFile file) => file.Extension switch
    {
        FileExtension.CSharpSource => CSharp.Comments(file.Text),
        FileExtension.Razor => new RazorScanner(file.Text).Scan(),
        FileExtension.JavaScript or FileExtension.JavaScriptModule => JavaScript(file.Text, 0, file.Text.Length),
        FileExtension.Css => Css(file.Text, 0, file.Text.Length),
        FileExtension.Shell => Hash(file.Text, yaml: false),
        FileExtension.Yaml => Hash(file.Text, yaml: true),
        FileExtension.PowerShellScript => PowerShell(file.Text),
        FileExtension.Html => Html(file.Text),
        _ => Xml(file.Text),
    };

    public static Part Make(string text, int start, int end, string kind) => new(start, end, kind, Exemptions.Of(text[start..end], start));

    public static int LineEnd(string text, int position)
    {
        while (position < text.Length && text[position] is not ('\n' or '\r')) position++;
        return position;
    }

    static int Close(string text, int from, string terminator)
    {
        var at = text.IndexOf(terminator, from, StringComparison.Ordinal);
        return at < 0 ? text.Length : at + terminator.Length;
    }

    public static string SlashKind(string text, int start) =>
        (text.AsSpan(start).StartsWith(DocLinePrefix) && !text.AsSpan(start).StartsWith(PlainLinePrefix))
        || (text.AsSpan(start).StartsWith(DocBlockPrefix) && !text.AsSpan(start).StartsWith(EmptyBlockComment)) ? CommentKind.Doc
        : text[start + 1] == '/' ? CommentKind.Line : CommentKind.Block;

    static readonly HashSet<string> RegexKeywords = ["return", "typeof", "case", "do", "else", "in", "of", "new", "delete", "void", "throw", "instanceof", "yield", "await"];

    public static List<Part> JavaScript(string text, int from, int to)
    {
        var parts = new List<Part>();
        var substitutions = new Stack<int>();
        var braces = 0;
        var previous = '\0';
        var previousWord = "";
        var position = from;
        while (position < to)
        {
            var character = text[position];
            var next = position + 1 < to ? text[position + 1] : '\0';
            if (character == '/' && next == '/')
            {
                var end = Math.Min(LineEnd(text, position), to);
                parts.Add(Make(text, position, end, SlashKind(text, position)));
                position = end;
                continue;
            }
            if (character == '/' && next == '*')
            {
                var end = Math.Min(Close(text, position + BlockCommentOpen.Length, BlockCommentClose), to);
                parts.Add(Make(text, position, end, SlashKind(text, position) == CommentKind.Doc ? CommentKind.Doc : CommentKind.Block));
                position = end;
                continue;
            }
            if (character is '\'' or '"')
            {
                position = QuotedEnd(text, position, to, character);
                previous = 'a';
                previousWord = "";
                continue;
            }
            if (character == '`')
            {
                position = TemplateText(text, position + 1, to, out var substitution);
                if (substitution) substitutions.Push(braces++);
                previous = 'a';
                previousWord = "";
                continue;
            }
            if (character == '{')
            {
                braces++;
                previous = character;
                previousWord = "";
                position++;
                continue;
            }
            if (character == '}')
            {
                if (substitutions.Count > 0 && substitutions.Peek() == braces - 1)
                {
                    substitutions.Pop();
                    braces--;
                    position = TemplateText(text, position + 1, to, out var substitution);
                    if (substitution) substitutions.Push(braces++);
                    previous = 'a';
                    previousWord = "";
                    continue;
                }
                braces--;
                previous = character;
                previousWord = "";
                position++;
                continue;
            }
            if (character == '/')
            {
                var regex = previous == '\0' || RegexPrecedingCharacters.Contains(previous) || RegexKeywords.Contains(previousWord);
                if (regex)
                {
                    var probe = position + 1;
                    var inClass = false;
                    while (probe < to && text[probe] != '\n')
                    {
                        if (text[probe] == '\\') { probe += EscapeSequenceLength; continue; }
                        if (text[probe] == '[') inClass = true;
                        else if (text[probe] == ']') inClass = false;
                        else if (text[probe] == '/' && !inClass) break;
                        probe++;
                    }
                    probe++;
                    while (probe < to && char.IsLetter(text[probe])) probe++;
                    position = probe;
                    previous = 'a';
                    previousWord = "";
                    continue;
                }
            }
            if (char.IsLetterOrDigit(character) || character is '_' or '$')
            {
                var probe = position;
                while (probe < to && (char.IsLetterOrDigit(text[probe]) || text[probe] is '_' or '$')) probe++;
                previousWord = text[position..probe];
                previous = 'a';
                position = probe;
                continue;
            }
            if (!char.IsWhiteSpace(character))
            {
                previous = character;
                previousWord = "";
            }
            position++;
        }
        return parts;
    }

    static int QuotedEnd(string text, int position, int to, char quote)
    {
        var probe = position + 1;
        while (probe < to && text[probe] != quote && text[probe] != '\n')
            probe += text[probe] == '\\' ? EscapeSequenceLength : 1;
        return Math.Min(probe + 1, to);
    }

    static int TemplateText(string text, int position, int to, out bool substitution)
    {
        while (position < to)
        {
            if (text[position] == '\\') { position += EscapeSequenceLength; continue; }
            if (text[position] == '`') { substitution = false; return position + 1; }
            if (text[position] == '$' && position + 1 < to && text[position + 1] == '{') { substitution = true; return position + InterpolationOpen.Length; }
            position++;
        }
        substitution = false;
        return to;
    }

    public static List<Part> Css(string text, int from, int to)
    {
        var parts = new List<Part>();
        var position = from;
        while (position < to)
        {
            var character = text[position];
            if (character is '\'' or '"') { position = QuotedEnd(text, position, to, character); continue; }
            if (character == '/' && position + 1 < to && text[position + 1] == '*')
            {
                var end = Math.Min(Close(text, position + BlockCommentOpen.Length, BlockCommentClose), to);
                parts.Add(Make(text, position, end, CommentKind.Css));
                position = end;
                continue;
            }
            position++;
        }
        return parts;
    }

    public static List<Part> Xml(string text)
    {
        var parts = new List<Part>();
        var position = 0;
        while ((position = text.IndexOf(HtmlCommentOpen, position, StringComparison.Ordinal)) >= 0)
        {
            var end = Close(text, position + HtmlCommentOpen.Length, HtmlCommentClose);
            parts.Add(Make(text, position, end, CommentKind.Html));
            position = end;
        }
        return parts;
    }

    public static List<Part> Html(string text)
    {
        var parts = new List<Part>();
        var position = 0;
        while (position < text.Length)
        {
            if (string.CompareOrdinal(text, position, HtmlCommentOpen, 0, HtmlCommentOpen.Length) == 0)
            {
                var end = Close(text, position + HtmlCommentOpen.Length, HtmlCommentClose);
                parts.Add(Make(text, position, end, CommentKind.Html));
                position = end;
                continue;
            }
            if (text[position] == '<' && TagNamed(text, position, "style", out var styleOpen))
            {
                var close = CloseTag(text, styleOpen, "style");
                parts.AddRange(Css(text, styleOpen, close));
                position = close;
                continue;
            }
            if (text[position] == '<' && TagNamed(text, position, "script", out var scriptOpen))
            {
                var close = CloseTag(text, scriptOpen, "script");
                if (!text[position..scriptOpen].Contains(SrcAttribute, StringComparison.OrdinalIgnoreCase)) parts.AddRange(JavaScript(text, scriptOpen, close));
                position = close;
                continue;
            }
            position++;
        }
        return parts;
    }

    static bool TagNamed(string text, int position, string name, out int contentStart)
    {
        contentStart = 0;
        if (string.Compare(text, position + 1, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
        var after = position + 1 + name.Length;
        if (after >= text.Length || !(text[after] == '>' || char.IsWhiteSpace(text[after]))) return false;
        var tagEnd = text.IndexOf('>', after);
        if (tagEnd < 0) return false;
        contentStart = tagEnd + 1;
        return true;
    }

    static int CloseTag(string text, int from, string name)
    {
        var at = text.IndexOf("</" + name, from, StringComparison.OrdinalIgnoreCase);
        return at < 0 ? text.Length : at;
    }

    public static List<Part> Hash(string text, bool yaml)
    {
        var parts = new List<Part>();
        var position = 0;
        while (position < text.Length)
        {
            var character = text[position];
            var next = position + 1 < text.Length ? text[position + 1] : '\0';
            if (character == '\\' && !yaml) { position += EscapeSequenceLength; continue; }
            if (character == '\'')
            {
                if (yaml && position > 0 && char.IsLetterOrDigit(text[position - 1])) { position++; continue; }
                var probe = position + 1;
                while (probe < text.Length && text[probe] != '\'' && !(yaml && text[probe] == '\n')) probe++;
                position = probe + 1;
                continue;
            }
            if (character == '"')
            {
                var probe = position + 1;
                while (probe < text.Length && text[probe] != '"' && !(yaml && text[probe] == '\n')) probe += text[probe] == '\\' ? EscapeSequenceLength : 1;
                position = probe + 1;
                continue;
            }
            if (character == '$' && next == '{')
            {
                var depth = 0;
                var probe = position + 1;
                for (; probe < text.Length; probe++)
                {
                    if (text[probe] == '{') depth++;
                    else if (text[probe] == '}' && --depth == 0) break;
                    else if (text[probe] == '\n') break;
                }
                position = probe + 1;
                continue;
            }
            if (character == '$') { position += next == '#' ? ShellArgumentCount.Length : 1; continue; }
            if (character == '<' && next == '<' && !(position + HeredocOpen.Length < text.Length && text[position + HeredocOpen.Length] == '<'))
            {
                var heredoc = Regex.Match(text[position..Math.Min(text.Length, position + HeredocHeaderWindow)], @"^<<(-?)\s*(['""]?)([A-Za-z_][A-Za-z0-9_]*)\2");
                if (heredoc.Success)
                {
                    var word = heredoc.Groups[HeredocWordGroup].Value;
                    var tabs = heredoc.Groups[HeredocTabsGroup].Value == HeredocTabsMarker;
                    var line = LineEnd(text, position);
                    position = line;
                    while (position < text.Length)
                    {
                        var lineStart = text.IndexOf('\n', position);
                        if (lineStart < 0) { position = text.Length; break; }
                        lineStart++;
                        var lineEnd = LineEnd(text, lineStart);
                        var content = text[lineStart..lineEnd];
                        position = lineEnd;
                        if ((tabs ? content.TrimStart('\t') : content) == word) break;
                    }
                    continue;
                }
            }
            if (character == '#' && (position == 0 || char.IsWhiteSpace(text[position - 1]) || HashCommentPrecedingCharacters.Contains(text[position - 1])))
            {
                var end = LineEnd(text, position);
                parts.Add(Make(text, position, end, CommentKind.Hash));
                position = end;
                continue;
            }
            position++;
        }
        return parts;
    }

    public static List<Part> PowerShell(string text)
    {
        var parts = new List<Part>();
        var position = 0;
        while (position < text.Length)
        {
            var character = text[position];
            var next = position + 1 < text.Length ? text[position + 1] : '\0';
            if (character == '<' && next == '#')
            {
                var end = Close(text, position + PowerShellBlockOpen.Length, PowerShellBlockClose);
                parts.Add(Make(text, position, end, CommentKind.Hash));
                position = end;
                continue;
            }
            if (character == '@' && next is '\'' or '"' && position + HereStringOpeningLength < text.Length && text[position + HereStringOpeningLength] is '\n' or '\r')
            {
                position = Close(text, position + HereStringOpeningLength, "\n" + next + "@");
                continue;
            }
            if (character == '\'')
            {
                var probe = position + 1;
                while (probe < text.Length && !(text[probe] == '\'' && (probe + 1 >= text.Length || text[probe + 1] != '\''))) probe += text[probe] == '\'' ? EscapedDelimiterLength : 1;
                position = probe + 1;
                continue;
            }
            if (character == '"')
            {
                var probe = position + 1;
                while (probe < text.Length && text[probe] != '"') probe += text[probe] == '`' ? EscapeSequenceLength : 1;
                position = probe + 1;
                continue;
            }
            if (character == '$' && next == '{')
            {
                position = Close(text, position + InterpolationOpen.Length, InterpolationClose);
                continue;
            }
            if (character == '#' && (position == 0 || char.IsWhiteSpace(text[position - 1]) || PowerShellCommentPrecedingCharacters.Contains(text[position - 1])))
            {
                var end = LineEnd(text, position);
                parts.Add(Make(text, position, end, CommentKind.Hash));
                position = end;
                continue;
            }
            position++;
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
            var start = trivia.Span.Start;
            var end = trivia.Span.End;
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

sealed class RazorScanner(string text)
{
    const string RazorCommentOpen = "@*";
    const string RazorCommentClose = "*@";
    const string EscapedTransition = "@@";
    const string CodeDirective = "code";
    const string FunctionsDirective = "functions";
    const string UsingKeyword = "using";
    const string IfKeyword = "if";
    const string ElseKeyword = "else";
    const string CatchKeyword = "catch";
    const string FinallyKeyword = "finally";
    const string WhileKeyword = "while";
    const int TransitionMarkerLength = 2;
    const int RawStringQuoteCount = 3;
    const int EmptyStringQuoteCount = 2;
    const int CharLiteralScanLimit = 12;

    static readonly HashSet<string> Controls = ["if", "foreach", "for", "while", "switch", "lock", "do", "try"];
    static readonly HashSet<string> VoidElements = ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"];

    readonly List<Part> parts = [];
    int position;

    public List<Part> Scan()
    {
        Markup(element: false);
        return parts;
    }

    char At(int offset = 0) => position + offset < text.Length ? text[position + offset] : '\0';
    bool Starts(string prefix) => string.CompareOrdinal(text, position, prefix, 0, prefix.Length) == 0;
    static bool IdentifierStart(char character) => char.IsLetter(character) || character == '_';
    static bool IdentifierChar(char character) => char.IsLetterOrDigit(character) || character == '_';

    string Identifier()
    {
        var start = position;
        while (position < text.Length && IdentifierChar(text[position])) position++;
        return text[start..position];
    }

    void SkipWhitespace()
    {
        while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
    }

    void RazorComment()
    {
        var start = position;
        var at = text.IndexOf(RazorCommentClose, position + RazorCommentOpen.Length, StringComparison.Ordinal);
        position = at < 0 ? text.Length : at + RazorCommentClose.Length;
        parts.Add(Scanners.Make(text, start, position, CommentKind.Razor));
    }

    void HtmlComment()
    {
        var start = position;
        var at = text.IndexOf(Scanners.HtmlCommentClose, position + Scanners.HtmlCommentOpen.Length, StringComparison.Ordinal);
        position = at < 0 ? text.Length : at + Scanners.HtmlCommentClose.Length;
        parts.Add(Scanners.Make(text, start, position, "html"));
    }

    void Markup(bool element)
    {
        var depth = 0;
        while (position < text.Length)
        {
            if (Starts(RazorCommentOpen)) { RazorComment(); continue; }
            if (Starts(Scanners.HtmlCommentOpen)) { HtmlComment(); continue; }
            if (Starts(EscapedTransition)) { position += EscapedTransition.Length; continue; }
            if (At() == '@') { Transition(); continue; }
            if (element && At() == '<')
            {
                if (At(1) == '/')
                {
                    var tagEnd = text.IndexOf('>', position);
                    position = tagEnd < 0 ? text.Length : tagEnd + 1;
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
            position++;
        }
    }

    bool Tag()
    {
        position++;
        var name = Identifier().ToLowerInvariant();
        while (position < text.Length && text[position] != '>')
        {
            var character = text[position];
            if (character is '"' or '\'')
            {
                position++;
                while (position < text.Length && text[position] != character)
                {
                    if (Starts("@(")) { position++; Balanced(); continue; }
                    position++;
                }
                position++;
                continue;
            }
            if (Starts("@(")) { position++; Balanced(); continue; }
            position++;
        }
        var selfClosing = position > 0 && position < text.Length && text[position - 1] == '/';
        position++;
        return selfClosing || VoidElements.Contains(name);
    }

    void Transition()
    {
        if (At(1) == '{') { position += TransitionMarkerLength; CodeBlock(); return; }
        if (At(1) == '(') { position++; Balanced(); return; }
        if (At(1) == ':') { position += TransitionMarkerLength; return; }
        if (!IdentifierStart(At(1))) { position++; return; }
        var start = position;
        position++;
        var word = Identifier();
        if (word is CodeDirective or FunctionsDirective)
        {
            var after = position;
            SkipWhitespace();
            if (At() == '{') { position++; CodeBlock(); return; }
            position = after;
            return;
        }
        if (Controls.Contains(word) || (word == UsingKeyword && NextIs('(')))
        {
            Control();
            return;
        }
        position = start + 1;
        Implicit();
    }

    bool NextIs(char character)
    {
        var probe = position;
        while (probe < text.Length && char.IsWhiteSpace(text[probe])) probe++;
        return probe < text.Length && text[probe] == character;
    }

    void Implicit()
    {
        Identifier();
        while (position < text.Length)
        {
            if (At() == '.' && IdentifierStart(At(1))) { position++; Identifier(); continue; }
            if (At() is '(' or '[') { Balanced(); continue; }
            break;
        }
    }

    void Control()
    {
        SkipWhitespace();
        if (At() == '(') { Balanced(); SkipWhitespace(); }
        if (At() != '{') return;
        position++;
        CodeBlock();
        while (true)
        {
            var resume = position;
            SkipWhitespace();
            if (KeywordHere(ElseKeyword))
            {
                position += ElseKeyword.Length;
                SkipWhitespace();
                if (KeywordHere(IfKeyword)) { position += IfKeyword.Length; SkipWhitespace(); if (At() == '(') Balanced(); SkipWhitespace(); }
            }
            else if (KeywordHere(CatchKeyword))
            {
                position += CatchKeyword.Length;
                SkipWhitespace();
                if (At() == '(') Balanced();
                SkipWhitespace();
            }
            else if (KeywordHere(FinallyKeyword))
            {
                position += FinallyKeyword.Length;
                SkipWhitespace();
            }
            else if (KeywordHere(WhileKeyword))
            {
                position += WhileKeyword.Length;
                SkipWhitespace();
                if (At() == '(') Balanced();
                if (NextIs(';')) { SkipWhitespace(); position++; }
                return;
            }
            else
            {
                position = resume;
                return;
            }
            if (At() != '{') return;
            position++;
            CodeBlock();
        }
    }

    bool KeywordHere(string keyword) => Starts(keyword) && !IdentifierChar(At(keyword.Length));

    void Balanced()
    {
        var open = At();
        var close = open == '(' ? ')' : open == '[' ? ']' : '}';
        var depth = 0;
        while (position < text.Length)
        {
            var character = text[position];
            if (character is '"' or '$' && IsStringStart()) { CsString(); continue; }
            if (character == '@' && At(1) is '"' or '$') { CsString(); continue; }
            if (character == '\'') { CharLiteral(); continue; }
            if (character == open) depth++;
            else if (character == close && --depth == 0) { position++; return; }
            position++;
        }
    }

    bool IsStringStart()
    {
        if (At() == '"') return true;
        var probe = position;
        while (probe < text.Length && text[probe] == '$') probe++;
        if (probe < text.Length && text[probe] == '@') probe++;
        return probe < text.Length && text[probe] == '"';
    }

    void CsString()
    {
        var dollars = 0;
        var verbatim = false;
        while (At() is '$' or '@')
        {
            if (At() == '$') dollars++;
            else verbatim = true;
            position++;
        }
        var quotes = 0;
        while (At(quotes) == '"') quotes++;
        if (quotes >= RawStringQuoteCount)
        {
            position += quotes;
            string closing = new('"', quotes);
            var at = text.IndexOf(closing, position, StringComparison.Ordinal);
            position = at < 0 ? text.Length : at + quotes;
            while (At() == '"') position++;
            return;
        }
        position++;
        if (quotes == EmptyStringQuoteCount) { position++; return; }
        while (position < text.Length)
        {
            var character = text[position];
            if (verbatim && character == '"')
            {
                if (At(1) == '"') { position += Scanners.EscapedDelimiterLength; continue; }
                position++;
                return;
            }
            if (!verbatim && character == '\\') { position += Scanners.EscapeSequenceLength; continue; }
            if (!verbatim && character == '"') { position++; return; }
            if (!verbatim && character == '\n') return;
            if (dollars > 0 && character == '{')
            {
                if (At(1) == '{') { position += Scanners.EscapedDelimiterLength; continue; }
                position++;
                Interpolation();
                continue;
            }
            position++;
        }
    }

    void Interpolation()
    {
        var depth = 0;
        while (position < text.Length)
        {
            var character = text[position];
            if (IsStringStart() || (character == '@' && At(1) is '"' or '$')) { CsString(); continue; }
            if (character == '\'') { CharLiteral(); continue; }
            if (character is '(' or '[' or '{') depth++;
            else if (character is ')' or ']') depth--;
            else if (character == '}')
            {
                if (depth == 0) { position++; return; }
                depth--;
            }
            position++;
        }
    }

    void CharLiteral()
    {
        var probe = position + 1;
        if (probe < text.Length && text[probe] == '\\') probe += Scanners.EscapeSequenceLength;
        else probe++;
        var limit = Math.Min(text.Length, position + CharLiteralScanLimit);
        while (probe < limit && text[probe] != '\'') probe++;
        position = probe < limit ? probe + 1 : position + 1;
    }

    void CodeBlock()
    {
        var depth = 1;
        var statementStart = true;
        while (position < text.Length)
        {
            var character = text[position];
            if (character == '/' && At(1) == '/')
            {
                var start = position;
                position = Scanners.LineEnd(text, position);
                parts.Add(Scanners.Make(text, start, position, Scanners.SlashKind(text, start)));
                continue;
            }
            if (character == '/' && At(1) == '*')
            {
                var start = position;
                var at = text.IndexOf(Scanners.BlockCommentClose, position + Scanners.BlockCommentOpen.Length, StringComparison.Ordinal);
                position = at < 0 ? text.Length : at + Scanners.BlockCommentClose.Length;
                parts.Add(Scanners.Make(text, start, position, Scanners.SlashKind(text, start)));
                continue;
            }
            if (Starts(RazorCommentOpen)) { RazorComment(); continue; }
            if (Starts("@<")) { position++; Markup(element: true); statementStart = true; continue; }
            if (Starts("@:")) { position = Scanners.LineEnd(text, position); statementStart = true; continue; }
            if (IsStringStart() || (character == '@' && At(1) is '"' or '$')) { CsString(); statementStart = false; continue; }
            if (character == '\'') { CharLiteral(); statementStart = false; continue; }
            if (character == '{') { depth++; statementStart = true; position++; continue; }
            if (character == '}')
            {
                position++;
                if (--depth == 0) return;
                statementStart = true;
                continue;
            }
            if (character == ';') { statementStart = true; position++; continue; }
            if (character == '<' && statementStart && IdentifierStart(At(1))) { Markup(element: true); statementStart = true; continue; }
            if (!char.IsWhiteSpace(character)) statementStart = character == ':' && At(1) != ':' && (position == 0 || text[position - 1] != ':');
            position++;
        }
    }
}

readonly record struct StripEdit(int Start, int End, string Replacement);

sealed record StripResult(string Text, int CommentLinesDeleted, int BlankLinesDeleted, List<StripEdit> Edits)
{
    public int Moved(int position) =>
        position - Edits.Where(e => e.End <= position).Sum(e => e.End - e.Start - e.Replacement.Length);
}

static class Stripper
{
    const string NoSpaceCharacters = "()[]{},;.";
    readonly record struct LineRun(int First, int Last);

    static bool IsHorizontalSpace(char character) => character is ' ' or '\t';

    public static StripResult Strip(SourceFile file, IReadOnlyCollection<Block> blocks)
    {
        var text = file.Text;
        var edits = new List<StripEdit>();
        var lineCount = file.LineStarts.Length;
        var deleted = new bool[lineCount];
        foreach (var block in blocks)
        {
            var startLine = block.StartLine - 1;
            var endLine = block.EndLine - 1;
            if (!block.CodeBefore && !block.CodeAfter)
            {
                for (var line = startLine; line <= endLine; line++) deleted[line] = true;
            }
            else if (block.CodeBefore && !block.CodeAfter)
            {
                var start = block.Start;
                while (start > file.LineStart(startLine) && IsHorizontalSpace(text[start - 1])) start--;
                edits.Add(new StripEdit(start, file.LineContentEnd(endLine), ""));
            }
            else if (!block.CodeBefore && block.CodeAfter)
            {
                var end = block.End;
                while (end < text.Length && IsHorizontalSpace(text[end])) end++;
                edits.Add(new StripEdit(block.Start, end, ""));
            }
            else
            {
                var end = block.End;
                var spaceBefore = IsHorizontalSpace(text[block.Start - 1]);
                var spaceAfter = IsHorizontalSpace(text[end]);
                if (spaceBefore && spaceAfter)
                {
                    while (end < text.Length && IsHorizontalSpace(text[end])) end++;
                    edits.Add(new StripEdit(block.Start, end, ""));
                }
                else if (!spaceBefore && !spaceAfter && NeedsSpace(text[block.Start - 1], text[end])) edits.Add(new StripEdit(block.Start, end, " "));
                else edits.Add(new StripEdit(block.Start, end, ""));
            }
        }
        var commentLines = deleted.Count(d => d);
        var blankLines = 0;
        var lastLine = lineCount - (file.LineStart(lineCount - 1) == text.Length && lineCount > 1 ? 1 : 0);
        var runs = new List<LineRun>();
        for (var line = 0; line < lineCount; line++)
        {
            if (!deleted[line]) continue;
            var last = line;
            while (last + 1 < lineCount && deleted[last + 1]) last++;
            runs.Add(new LineRun(line, last));
            line = last;
        }
        foreach (var (first, last) in runs)
        {
            var previous = first - 1;
            while (previous >= 0 && deleted[previous]) previous--;
            var next = last + 1;
            while (next < lastLine && deleted[next]) next++;
            var previousBlank = previous >= 0 && file.IsBlankLine(previous);
            var nextBlank = next < lastLine && file.IsBlankLine(next);
            var previousCode = previous >= 0 ? CodeOf(file, previous) : "";
            var nextCode = next < lastLine ? CodeOf(file, next) : "";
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
        for (var line = 0; line < lineCount; line++)
            if (deleted[line]) edits.Add(new StripEdit(file.LineStart(line), file.LineFullEnd(line), ""));
        edits.Sort((a, b) => a.Start.CompareTo(b.Start));
        var output = new StringBuilder(text.Length);
        var at = 0;
        foreach (var edit in edits)
        {
            if (edit.Start < at) throw new CommentToolException($"{file.Path}: overlapping deletions at character {edit.Start}.");
            output.Append(text, at, edit.Start - at).Append(edit.Replacement);
            at = edit.End;
        }
        output.Append(text, at, text.Length - at);
        return new StripResult(output.ToString(), commentLines, blankLines, edits);
    }

    static string CodeOf(SourceFile file, int line)
    {
        var code = new StringBuilder();
        for (var i = file.LineStart(line); i < file.LineContentEnd(line); i++)
            if (!file.CommentMask[i]) code.Append(file.Text[i]);
        return code.ToString().Trim();
    }

    static bool NeedsSpace(char before, char after) =>
        !NoSpaceCharacters.Contains(before) && !NoSpaceCharacters.Contains(after);

    public static void Verify(SourceFile file, IReadOnlyCollection<Block> blocks, string stripped)
    {
        var after = new SourceFile { Path = file.Path, Preamble = file.Preamble, Text = stripped };
        var expected = file.Parts.Count(p => p.Exemption is null) - blocks.Sum(b => b.Parts);
        var remaining = after.Parts.Count(p => p.Exemption is null);
        if (remaining != expected)
            throw new CommentToolException($"{file.Path}: the strip leaves {remaining} comments where {expected} were to remain.");
        if (after.Parts.Count(p => p.Exemption is not null) != file.Parts.Count(p => p.Exemption is not null))
            throw new CommentToolException($"{file.Path}: the strip changes the exempt comments.");
        if (file.Extension != FileExtension.CSharpSource) return;
        var before = CSharp.Tokens(file.Text);
        var now = CSharp.Tokens(stripped);
        var index = 0;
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
    const string AllIds = "all";
    const string SourceAreaPrefix = "src/";
    const string SourceFolder = "src";
    const string TestsFolder = "tests";
    const string TextShardPattern = "*.txt";
    const string IndexFile = "index.tsv";
    const string ShardsFile = "shards.tsv";
    const int ShardBlocks = 200;
    const int ShardBytes = 60_000;
    const int CountColumns = 5;
    const int FileCountColumn = 0;
    const int FilesWithCommentsColumn = 1;
    const int BlockCountColumn = 2;
    const int CommentLineColumn = 3;
    const int StripDeletionColumn = 4;
    const int CellPadding = 2;
    const int AreaDepth = 4;
    const int ProjectRootPrefixDepth = 2;
    const int ContextStartOffset = 3;
    const int TrailingCodeLines = 10;
    const int IdColumn = 0;
    const int FileColumn = 1;
    const int StartLineColumn = 2;
    const int EndLineColumn = 3;
    const int KindColumn = 4;
    const int CharStartColumn = 5;
    const int CharEndColumn = 6;
    const int HashColumn = 7;

    readonly record struct ExemptPart(SourceFile File, Part Part);
    readonly record struct ShardEntry(SourceFile File, string Text);
    readonly record struct AreaChunk(string Area, bool Whole, List<ShardEntry> Entries);
    readonly record struct Shard(List<string> Areas, List<ShardEntry> Entries);
    readonly record struct FileStrip(SourceFile File, StripResult Result, int Blocks);

    static List<SourceFile> LoadAll(string repo, string root)
    {
        var files = new List<SourceFile>();
        foreach (var path in Repository.Files(repo))
            if (File.Exists(Path.Combine(root, path))) files.Add(SourceFile.Load(root, path));
        return files;
    }

    public static int Count(string repo, Options options)
    {
        var root = Path.GetFullPath(options.Value("root") ?? repo);
        var files = LoadAll(repo, root);
        var rows = new List<string[]>();
        var header = new[] { "Extension", "Files", "Files with comments", "Comment blocks", "Comment lines", "Lines strip deletes" };
        var totals = new int[CountColumns];
        foreach (var generated in new[] { false, true })
        {
            var group = files.Where(f => f.Generated == generated).ToList();
            if (group.Count == 0) continue;
            var groupTotals = new int[CountColumns];
            foreach (var byExtension in group.GroupBy(f => f.Extension).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var counts = new int[CountColumns];
                foreach (var file in byExtension)
                {
                    counts[FileCountColumn]++;
                    if (file.Blocks.Count > 0) counts[FilesWithCommentsColumn]++;
                    counts[BlockCountColumn] += file.Blocks.Count;
                    counts[CommentLineColumn] += file.CommentLines().Count;
                    if (!generated && file.Blocks.Count > 0)
                        counts[StripDeletionColumn] += file.LineCountTotal - SourceFile.LineCount(Stripper.Strip(file, file.Blocks).Text);
                }
                rows.Add([(generated ? "Generated/ " : "") + byExtension.Key, .. counts.Select(Number)]);
                for (var k = 0; k < CountColumns; k++) groupTotals[k] += counts[k];
            }
            rows.Add([generated ? "Generated/ total" : "Hand-written total", .. groupTotals.Select(Number)]);
            for (var k = 0; k < CountColumns; k++) totals[k] += groupTotals[k];
        }
        rows.Add(["Total", .. totals.Select(Number)]);
        PrintTable(header, rows);

        var exempt = files.SelectMany(f => f.Parts.Where(p => p.Exemption is not null).Select(p => new ExemptPart(f, p))).GroupBy(x => x.Part.Exemption!).ToList();
        if (exempt.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Exempt comments:");
            foreach (var kind in exempt.OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var first = kind.First();
                var example = first.File.Text[first.Part.Start..first.Part.End].Split('\n')[0].Trim();
                Console.WriteLine($"  {kind.Key}: {kind.Count()} in {kind.Select(x => x.File.Path).Distinct().Count()} files, e.g. {first.File.Path}: {example}");
            }
        }
        var csharp = files.Where(f => f.Extension == FileExtension.CSharpSource).ToList();
        var unparsed = csharp.Where(f => CSharp.Problems(f.Text).Count > 0).Select(f => f.Path).ToList();
        var disabled = csharp.Where(f => CSharp.DisabledTextHasCommentMarker(f.Text)).Select(f => f.Path).ToList();
        foreach (var path in unparsed) Console.WriteLine($"warning: {path} has C# syntax errors; its comments may be misread.");
        foreach (var path in disabled) Console.WriteLine($"warning: {path} has // or /* in an inactive #if region, which this tool does not read.");
        return 0;
    }

    static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    static void PrintTable(string[] header, List<string[]> rows)
    {
        var widths = header.Select((h, k) => Math.Max(h.Length, rows.Max(r => r[k].Length))).ToArray();
        string Line(string[] cells) => "| " + string.Join(" | ", cells.Select((c, k) => k == 0 ? c.PadRight(widths[k]) : c.PadLeft(widths[k]))) + " |";
        Console.WriteLine(Line(header));
        Console.WriteLine("|" + string.Join("|", widths.Select((w, k) => k == 0 ? new string('-', w + CellPadding) : new string('-', w + 1) + ":")) + "|");
        foreach (var row in rows) Console.WriteLine(Line(row));
    }

    static string Area(string path)
    {
        var segments = path.Split('/')[..^1];
        return segments.Length == 0 ? "." : string.Join('/', segments.Take(AreaDepth));
    }

    static string Slug(string area)
    {
        var slug = area.StartsWith(SourceAreaPrefix, StringComparison.Ordinal) ? area[SourceAreaPrefix.Length..] : area;
        slug = slug.Replace("FellowshipSim.", "", StringComparison.Ordinal).ToLowerInvariant();
        slug = Regex.Replace(slug, "[^a-z0-9]+", "-").Trim('-');
        return slug.Length == 0 ? "root" : slug;
    }

    static string CommonArea(IEnumerable<string> areas)
    {
        var split = areas.Select(a => a.Split('/')).ToList();
        var common = 0;
        while (split.All(s => s.Length > common && s[common] == split[0][common])) common++;
        return common == 0 ? "." : string.Join('/', split[0].Take(common));
    }

    static string Entry(SourceFile file, Block block, string id)
    {
        var text = new StringBuilder();
        text.Append("### ").Append(id).Append(' ').Append(file.Path).Append(':').Append(block.StartLine).Append(' ').Append(block.Kind).Append('\n');
        text.Append(block.Text.Replace("\r\n", "\n")).Append('\n');
        text.Append("--- code\n");
        var lineCount = file.LineCountTotal;
        if (block.CodeBefore || block.CodeAfter)
        {
            for (var line = Math.Max(0, block.StartLine - ContextStartOffset); line <= Math.Min(lineCount - 1, block.EndLine + 1); line++)
                text.Append(file.LineText(line)).Append('\n');
        }
        else
        {
            var taken = 0;
            for (var line = block.EndLine; line < lineCount && taken < TrailingCodeLines; line++)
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
        var output = Path.GetFullPath(options.Required("out"));
        Directory.CreateDirectory(output);
        foreach (var old in Directory.EnumerateFiles(output, TextShardPattern)) File.Delete(old);
        var files = LoadAll(repo, repo).Where(f => !f.Generated && f.Blocks.Count > 0)
            .OrderBy(f => Area(f.Path), StringComparer.Ordinal).ThenBy(f => f.Path, StringComparer.Ordinal).ToList();

        var index = new List<IndexEntry>();
        var entries = new List<ShardEntry>();
        var next = 0;
        foreach (var file in files)
        {
            foreach (var block in file.Blocks)
            {
                var id = (++next).ToString("D6", CultureInfo.InvariantCulture);
                index.Add(new IndexEntry(id, file.Path, block.StartLine, block.EndLine, block.Kind, block.Start, block.End, block.Hash));
                entries.Add(new ShardEntry(file, Entry(file, block, id)));
            }
        }

        var chunks = new List<AreaChunk>();
        foreach (var area in entries.GroupBy(e => Area(e.File.Path)))
        {
            var areaChunks = new List<List<ShardEntry>> { new() };
            foreach (var fileEntries in area.GroupBy(e => e.File.Path))
            {
                var current = areaChunks[^1];
                var bytes = current.Sum(e => Encoding.UTF8.GetByteCount(e.Text));
                var fileBytes = fileEntries.Sum(e => Encoding.UTF8.GetByteCount(e.Text));
                if (current.Count > 0 && (current.Count + fileEntries.Count() > ShardBlocks || bytes + fileBytes > ShardBytes))
                {
                    current = [];
                    areaChunks.Add(current);
                }
                foreach (var entry in fileEntries)
                {
                    bytes = current.Sum(e => Encoding.UTF8.GetByteCount(e.Text));
                    var full = current.Count >= ShardBlocks || bytes + Encoding.UTF8.GetByteCount(entry.Text) > ShardBytes;
                    if (full && current.Count > 0 && current.All(e => e.File.Path == entry.File.Path))
                    {
                        current = [];
                        areaChunks.Add(current);
                    }
                    current.Add(entry);
                }
            }
            foreach (var chunk in areaChunks.Where(c => c.Count > 0)) chunks.Add(new AreaChunk(area.Key, areaChunks.Count == 1, chunk));
        }

        var shards = new List<Shard>();
        foreach (var chunk in chunks)
        {
            if (shards.Count > 0 && chunk.Whole)
            {
                var last = shards[^1];
                var samePrefix = Prefix(last.Areas[0]) == Prefix(chunk.Area);
                var fits = last.Entries.Count + chunk.Entries.Count <= ShardBlocks
                    && last.Entries.Concat(chunk.Entries).Sum(e => Encoding.UTF8.GetByteCount(e.Text)) <= ShardBytes;
                var lastWhole = chunks.Count(c => c.Area == last.Areas[^1]) == 1;
                if (samePrefix && fits && lastWhole)
                {
                    last.Areas.Add(chunk.Area);
                    last.Entries.AddRange(chunk.Entries);
                    continue;
                }
            }
            shards.Add(new Shard([chunk.Area], [.. chunk.Entries]));
        }

        var shardTable = new StringBuilder("shard\tarea\tfiles\tblocks\n");
        for (var k = 0; k < shards.Count; k++)
        {
            var area = CommonArea(shards[k].Areas);
            var name = $"{k + 1:D3}-{Slug(area)}.txt";
            File.WriteAllText(Path.Combine(output, name), string.Concat(shards[k].Entries.Select(e => e.Text)), new UTF8Encoding(false));
            shardTable.Append(CultureInfo.InvariantCulture, $"{name}\t{area}\t{shards[k].Entries.Select(e => e.File.Path).Distinct().Count()}\t{shards[k].Entries.Count}\n");
        }
        WriteIndex(Path.Combine(output, IndexFile), index);
        File.WriteAllText(Path.Combine(output, ShardsFile), shardTable.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"{next} blocks in {files.Count} files, {shards.Count} shards, in {output}");
        return 0;
    }

    static string Prefix(string area)
    {
        var segments = area.Split('/');
        return string.Join('/', segments.Take(segments[0] is SourceFolder or TestsFolder ? ProjectRootPrefixDepth : 1));
    }

    static List<IndexEntry> ReadIndex(string path) =>
        [.. File.ReadAllLines(path).Skip(1).Where(l => l.Length > 0).Select(l => l.Split('\t')).Select(c =>
            new IndexEntry(c[IdColumn], c[FileColumn], int.Parse(c[StartLineColumn], CultureInfo.InvariantCulture), int.Parse(c[EndLineColumn], CultureInfo.InvariantCulture), c[KindColumn],
                int.Parse(c[CharStartColumn], CultureInfo.InvariantCulture), int.Parse(c[CharEndColumn], CultureInfo.InvariantCulture), c[HashColumn]))];

    public static int Strip(string repo, Options options)
    {
        var index = ReadIndex(Path.GetFullPath(options.Required("index")));
        var idsArgument = options.Required("ids");
        var chosen = idsArgument == AllIds
            ? index
            : File.ReadAllLines(Path.GetFullPath(idsArgument)).Select(l => l.Trim()).Where(l => l.Length > 0).Select(id =>
                index.FirstOrDefault(e => e.Id == id) ?? throw new CommentToolException($"Id {id} is not in the index.")).ToList();
        var dryRun = options.Flag(Options.DryRunFlag);
        var mirror = dryRun ? Path.GetFullPath(options.Required("out")) : null;

        var byFile = chosen.GroupBy(e => e.File).ToDictionary(g => g.Key, g => g.ToList());
        var results = new Dictionary<string, FileStrip>(StringComparer.Ordinal);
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
            results[path] = new FileStrip(file, result, selected.Count);
        }

        if (mirror is not null)
        {
            foreach (var path in Repository.Files(repo).Where(p => !Repository.IsGenerated(p)))
            {
                var target = Path.Combine(mirror, path);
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
                var start = done.Result.Moved(entry.CharStart);
                var end = start + (entry.CharEnd - entry.CharStart);
                var lineStarts = SourceFile.ComputeLineStarts(done.Result.Text);
                int LineOf(int position)
                {
                    var found = Array.BinarySearch(lineStarts, position);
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

    static string IndexLine(IndexEntry entry) =>
        string.Create(CultureInfo.InvariantCulture, $"{entry.Id}\t{entry.File}\t{entry.StartLine}\t{entry.EndLine}\t{entry.Kind}\t{entry.CharStart}\t{entry.CharEnd}\t{entry.Hash}\n");

    static void WriteIndex(string path, IEnumerable<IndexEntry> entries) =>
        File.WriteAllText(path, IndexHeader + string.Concat(entries.Select(IndexLine)), new UTF8Encoding(false));

    public static int Check(string repo, Options options)
    {
        var baselinePath = Path.Combine(repo, options.Value("baseline") ?? DefaultBaseline);
        var exists = File.Exists(baselinePath);
        var baseline = exists
            ? File.ReadAllLines(baselinePath).Where(l => l.Length > 0).Select(l => l.Split('\t'))
                .ToDictionary(c => c[0], c => int.Parse(c[1], CultureInfo.InvariantCulture), StringComparer.Ordinal)
            : new Dictionary<string, int>(StringComparer.Ordinal);
        var files = LoadAll(repo, repo).ToDictionary(f => f.Path, StringComparer.Ordinal);
        var lines = files.Values.ToDictionary(f => f.Path, f => f.CommentLines(), StringComparer.Ordinal);

        if (options.Flag(Options.UpdateFlag))
        {
            var updated = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var (path, commentLines) in lines)
            {
                var count = commentLines.Count;
                var limit = exists ? Math.Min(count, baseline.GetValueOrDefault(path)) : count;
                if (limit > 0) updated[path] = limit;
            }
            File.WriteAllText(baselinePath, string.Concat(updated.Select(kv => $"{kv.Key}\t{kv.Value}\n")), new UTF8Encoding(false));
            Console.WriteLine($"{Path.GetRelativePath(repo, baselinePath).Replace('\\', '/')}: {updated.Count} files, {updated.Values.Sum()} comment lines.");
            baseline = new Dictionary<string, int>(updated, StringComparer.Ordinal);
        }

        var over = lines.Where(kv => kv.Value.Count > baseline.GetValueOrDefault(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        var under = baseline.Where(kv => lines.GetValueOrDefault(kv.Key)?.Count is not { } commentLineCount || commentLineCount < kv.Value)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        var baselineName = Path.GetRelativePath(repo, baselinePath).Replace('\\', '/');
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
