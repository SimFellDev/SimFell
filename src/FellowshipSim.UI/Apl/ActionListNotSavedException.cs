using FellowshipSim.Core.APL;

namespace FellowshipSim.UI.Apl;

public sealed class ActionListNotSavedException(string message, IReadOnlyList<AplDocumentError> errors) : Exception(message)
{
    public IReadOnlyList<AplDocumentError> Errors { get; } = errors;
}
