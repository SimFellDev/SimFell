namespace FellowshipSim.Core.APL;

public sealed record AplTerm(
    string? Operator,
    string? Prefix = null,
    string? Path = null,
    double? Number = null,
    IReadOnlyList<AplConditionItem>? Items = null,
    string? Function = null,
    IReadOnlyList<IReadOnlyList<AplConditionItem>>? Arguments = null);
