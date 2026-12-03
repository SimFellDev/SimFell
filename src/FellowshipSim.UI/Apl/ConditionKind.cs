using FellowshipSim.Core.APL;

namespace FellowshipSim.UI.Apl;

public sealed record ConditionKind(string Id, string Label, AplTokenKind Token, IReadOnlyList<AplName> Names, IReadOnlyList<string>? Properties = null,
    bool MatchesStart = false, string? Description = null);
