namespace FellowshipSim.Core.APL;

internal sealed record AplLineCheck(
    IReadOnlyList<AplTokenSpan> Tokens,
    string? Error,
    int ErrorAt,
    string? List,
    IReadOnlyList<AplListNameToken> ListNames);
