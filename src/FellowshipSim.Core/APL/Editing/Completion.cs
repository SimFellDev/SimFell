namespace FellowshipSim.Core.APL.Editing;

public sealed record Completion(string Text, CompletionNode Node, string? Insert = null)
{
    public bool HasMore => Node.Children.Count > 0 && !Node.Leaf;

    public string Written => Insert ?? (HasMore ? Text + "." : Text);

    public bool OpensNext => HasMore || Insert is [.., '=' or '.'];
}
