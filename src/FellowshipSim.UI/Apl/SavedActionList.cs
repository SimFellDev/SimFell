using FellowshipSim.Core.APL;

namespace FellowshipSim.UI.Apl;

public sealed record SavedActionList(string Text, IReadOnlyList<AplDocumentAction>? Actions, string? Error);
