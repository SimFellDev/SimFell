using FellowshipSim.Core.APL;

namespace FellowshipSim.LanguageServer;

public static class SemanticTokenTypes
{
    public static IReadOnlyList<string> All { get; } = Enum.GetValues<AplTokenKind>().Select(Of).ToList();

    public static string Of(AplTokenKind kind) => $"apl{kind}";

    public static int IndexOf(AplTokenKind kind) => Array.IndexOf(Enum.GetValues<AplTokenKind>(), kind);
}