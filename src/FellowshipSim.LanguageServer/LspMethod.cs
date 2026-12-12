namespace FellowshipSim.LanguageServer;

public static class LspMethod
{
    public const string Exit = "exit";
    public const string Initialize = "initialize";
    public const string Shutdown = "shutdown";
    public const string DidOpen = "textDocument/didOpen";
    public const string DidChange = "textDocument/didChange";
    public const string DidClose = "textDocument/didClose";
    public const string SemanticTokensFull = "textDocument/semanticTokens/full";
    public const string Completion = "textDocument/completion";
    public const string PublishDiagnostics = "textDocument/publishDiagnostics";
}
