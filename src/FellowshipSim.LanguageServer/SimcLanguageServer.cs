using FellowshipSim.Engine.Simc;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Editing;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Engine;

namespace FellowshipSim.LanguageServer;

public sealed partial class SimcLanguageServer(LspConnection connection)
{
    private const int FullSync = 1;
    private const int ErrorSeverity = 1, WarningSeverity = 2;
    private const int InvokedTrigger = 1, CharacterTrigger = 2;
    private const int MethodNotFound = -32601;
    private const int InternalError = -32603;
    private const string JsonRpcVersion = "2.0";
    private const string ServerName = "SimFell";
    private const string CompleteTitle = "Complete";
    private const string TriggerSuggestCommand = "editor.action.triggerSuggest";
    private const int MethodCompletion = 2;
    private const int FunctionCompletion = 3;
    private const int VariableCompletion = 6;
    private const int ModuleCompletion = 9;
    private const int ValueCompletion = 12;
    private const int KeywordCompletion = 14;
    private const int OperatorCompletion = 24;

    private static readonly string[] TriggerCharacters = [".", "=", "/", ",", ":"];

    private readonly SimcLanguage _language = new();
    private readonly Dictionary<string, string> _documents = [];
    private bool _shutDown;

    public async Task<int> RunAsync()
    {
        while (await connection.ReadAsync() is { } message)
        {
            var method = (string?)message[LspProperty.Method];
            var id = message[LspProperty.Id]?.DeepClone();
            var parameters = message[LspProperty.Params];
            if (method == LspMethod.Exit) return _shutDown ? 0 : 1;
            try
            {
                var result = Handle(method, parameters, out var known);
                if (id == null) continue;
                connection.Write(known
                    ? new JsonObject { [LspProperty.JsonRpc] = JsonRpcVersion, [LspProperty.Id] = id, [LspProperty.Result] = result }
                    : Error(id, MethodNotFound, $"No method {method}."));
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"{method}: {exception}");
                if (id != null) connection.Write(Error(id, InternalError, exception.Message));
            }
        }
        return _shutDown ? 0 : 1;
    }

    private JsonNode? Handle(string? method, JsonNode? parameters, out bool known)
    {
        known = true;
        switch (method)
        {
            case LspMethod.Initialize:
                return Capabilities();
            case LspMethod.Shutdown:
                _shutDown = true;
                return null;
            case LspMethod.DidOpen:
                Update((string)parameters![LspProperty.TextDocument]![LspProperty.Uri]!, (string)parameters[LspProperty.TextDocument]![LspProperty.Text]!);
                return null;
            case LspMethod.DidChange:
                Update((string)parameters![LspProperty.TextDocument]![LspProperty.Uri]!, (string)parameters[LspProperty.ContentChanges]!.AsArray()[^1]![LspProperty.Text]!);
                return null;
            case LspMethod.DidClose:
                var closed = (string)parameters![LspProperty.TextDocument]![LspProperty.Uri]!;
                _documents.Remove(closed);
                Publish(closed, []);
                return null;
            case LspMethod.SemanticTokensFull:
                return SemanticTokens((string)parameters![LspProperty.TextDocument]![LspProperty.Uri]!);
            case LspMethod.Completion:
                return Completion(parameters!);
            default:
                known = false;
                return null;
        }
    }

    private static JsonObject Capabilities() => new()
    {
        [LspProperty.Capabilities] = new JsonObject
        {
            [LspProperty.TextDocumentSync] = FullSync,
            [LspProperty.CompletionProvider] = new JsonObject { [LspProperty.TriggerCharacters] = new JsonArray([.. TriggerCharacters.Select(c => JsonValue.Create(c))]) },
            [LspProperty.SemanticTokensProvider] = new JsonObject
            {
                [LspProperty.Legend] = new JsonObject
                {
                    [LspProperty.TokenTypes] = new JsonArray([.. SemanticTokenTypes.All.Select(t => JsonValue.Create(t))]),
                    [LspProperty.TokenModifiers] = new JsonArray(),
                },
                [LspProperty.Full] = true,
            },
        },
        [LspProperty.ServerInfo] = new JsonObject { [LspProperty.Name] = ServerName },
    };

    private void Update(string uri, string text)
    {
        _documents[uri] = text;
        Publish(uri, Diagnostics(text, _language.Check(PathOf(uri), text)));
    }

    private void Publish(string uri, JsonArray diagnostics) => connection.Write(new JsonObject
    {
        [LspProperty.JsonRpc] = JsonRpcVersion,
        [LspProperty.Method] = LspMethod.PublishDiagnostics,
        [LspProperty.Params] = new JsonObject { [LspProperty.Uri] = uri, [LspProperty.Diagnostics] = diagnostics },
    });

    public static JsonArray Diagnostics(string text, SimcCheck? check)
    {
        var diagnostics = new JsonArray();
        if (check == null) return diagnostics;
        var lines = new LineMap(text);
        foreach (var list in check.ActionLists)
        {
            if (list.Error == null) continue;
            var at = list.ErrorStart ?? text.Length;
            diagnostics.Add(Diagnostic(lines, at, Math.Min(at + 1, text.Length), ErrorSeverity, list.Error));
        }
        foreach (var token in check.Tokens)
        {
            if (token.Problem != null) diagnostics.Add(Diagnostic(lines, token.Start, token.Start + token.Length, WarningSeverity, token.Problem));
        }
        foreach (var problem in check.Problems) diagnostics.Add(ProfileDiagnostic(text, lines, problem));
        return diagnostics;
    }

    private static JsonObject ProfileDiagnostic(string text, LineMap lines, SimProfileProblem problem)
    {
        var all = text.Split('\n');
        var index = problem.Line is { } number ? number - 1 : DungeonLine(all, problem.Problem);
        var line = all[index].TrimEnd('\r');
        var start = lines.OffsetOf(index, 0);
        var valueAt = line.IndexOf('=') + 1;
        var (from, to) = (valueAt, line.TrimEnd().Length);
        if (Quoted().Match(problem.Problem) is { Success: true } quoted && line.IndexOf(quoted.Groups[1].Value, valueAt, StringComparison.Ordinal) is >= 0 and var name)
        {
            (from, to) = (name, name + quoted.Groups[1].Length);
        }
        if (problem.At is { } place) (from, to) = (place.Start, place.Start + place.Length);
        if (from >= to) (from, to) = (line.Length - line.TrimStart().Length, line.TrimEnd().Length);
        var message = problem.Line is { } lineNumber ? $"Line {lineNumber}: {problem.Problem}." : problem.Problem;
        return Diagnostic(lines, start + from, start + to, ErrorSeverity, message);
    }

    private static int DungeonLine(string[] lines, string problem)
    {
        var key = PullProblem().Match(problem) is { Success: true } pull ? DungeonProfile.PullPrefix + pull.Groups[1].Value : "";
        var found = key.Length > 0 ? Array.FindIndex(lines, l => SimProfile.KeyOf(l.Trim()) == key) : -1;
        if (found < 0) found = Array.FindIndex(lines, SimProfile.IsDungeonLine);
        return Math.Max(found, 0);
    }

    [GeneratedRegex("'([^']+)'")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"^Pull ([A-Za-z0-9_]+)\b")]
    private static partial Regex PullProblem();

    private static JsonObject Diagnostic(LineMap lines, int from, int to, int severity, string message) => new()
    {
        [LspProperty.Range] = Range(lines, from, to),
        [LspProperty.Severity] = severity,
        [LspProperty.Source] = ServerName,
        [LspProperty.Message] = message,
    };

    private JsonObject SemanticTokens(string uri)
    {
        var text = _documents.GetValueOrDefault(uri, "");
        return new JsonObject { [LspProperty.Data] = new JsonArray([.. SemanticTokenData(text, _language.Check(PathOf(uri), text)).Select(n => JsonValue.Create(n))]) };
    }

    public static List<int> SemanticTokenData(string text, SimcCheck? check)
    {
        var data = new List<int>();
        if (check == null) return data;
        var lines = new LineMap(text);
        var lastLine = 0;
        var lastStart = 0;
        foreach (var token in check.Tokens.Where(t => t.Length > 0).OrderBy(t => t.Start))
        {
            var (line, start) = lines.PositionOf(token.Start);
            data.AddRange([line - lastLine, line == lastLine ? start - lastStart : start, token.Length, SemanticTokenTypes.IndexOf(token.Kind), 0]);
            (lastLine, lastStart) = (line, start);
        }
        return data;
    }

    private JsonObject? Completion(JsonNode parameters)
    {
        var uri = (string)parameters[LspProperty.TextDocument]![LspProperty.Uri]!;
        var text = _documents.GetValueOrDefault(uri, "");
        var lines = new LineMap(text);
        var offset = lines.OffsetOf((int)parameters[LspProperty.Position]![LspProperty.Line]!, (int)parameters[LspProperty.Position]![LspProperty.Character]!);
        var always = (int?)parameters[LspProperty.Context]?[LspProperty.TriggerKind] is InvokedTrigger or CharacterTrigger;
        if (_language.Complete(PathOf(uri), text, offset, always) is not { } list) return null;
        var range = Range(lines, list.From, list.To);
        var items = new JsonArray();
        for (var i = 0; i < list.Items.Count; i++) items.Add(Item(list.Items[i], range, i));
        return new JsonObject { [LspProperty.IsIncomplete] = true, [LspProperty.Items] = items };
    }

    private static JsonObject Item(Completion item, JsonObject range, int order)
    {
        var json = new JsonObject
        {
            [LspProperty.Label] = item.Text,
            [LspProperty.Kind] = CompletionKind(item.Node.Kind),
            [LspProperty.SortText] = order.ToString("D4"),
            [LspProperty.FilterText] = item.Insert ?? item.Text,
            [LspProperty.TextEdit] = new JsonObject { [LspProperty.Range] = range.DeepClone(), [LspProperty.NewText] = item.Written },
        };
        if (item.Node.Detail.Length > 0) json[LspProperty.Detail] = item.Node.Detail;
        if (item.OpensNext) json[LspProperty.Command] = new JsonObject { [LspProperty.Title] = CompleteTitle, [LspProperty.Command] = TriggerSuggestCommand };
        return json;
    }

    private static int CompletionKind(AplTokenKind? kind) => kind switch
    {
        AplTokenKind.Function => FunctionCompletion,
        AplTokenKind.Cooldown => MethodCompletion,
        AplTokenKind.Keyword => KeywordCompletion,
        AplTokenKind.Operator => OperatorCompletion,
        AplTokenKind.List => ModuleCompletion,
        AplTokenKind.Resource => ValueCompletion,
        _ => VariableCompletion,
    };

    private static JsonObject Range(LineMap lines, int from, int to) => new() { [LspProperty.Start] = Position(lines, from), [LspProperty.End] = Position(lines, to) };

    private static JsonObject Position(LineMap lines, int offset)
    {
        var (line, character) = lines.PositionOf(offset);
        return new JsonObject { [LspProperty.Line] = line, [LspProperty.Character] = character };
    }

    private static string? PathOf(string uri) => Uri.TryCreate(uri, UriKind.Absolute, out var parsed) && parsed.IsFile ? parsed.LocalPath : null;

    private static JsonObject Error(JsonNode id, int code, string message) => new()
    {
        [LspProperty.JsonRpc] = JsonRpcVersion,
        [LspProperty.Id] = id,
        [LspProperty.Error] = new JsonObject { [LspProperty.Code] = code, [LspProperty.Message] = message },
    };
}
