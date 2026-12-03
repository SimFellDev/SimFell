using FellowshipSim.Core.APL.Editing;
namespace FellowshipSim.UI.Apl;

public sealed record CompletionOption(string Label, string Written, string Detail, string? Class, bool More)
{
    public static CompletionOption Of(Completion item) =>
        new(item.Text, item.Written, item.Node.Detail, HighlightSegment.ClassOf(item.Node.Kind, false), item.HasMore);
}
