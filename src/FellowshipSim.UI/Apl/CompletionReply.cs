using FellowshipSim.Core.APL.Editing;
namespace FellowshipSim.UI.Apl;

public sealed record CompletionReply(int From, int To, IReadOnlyList<CompletionOption> Options)
{
    public static CompletionReply Of(CompletionList list) => new(list.From, list.To, list.Items.Select(CompletionOption.Of).ToList());
}
