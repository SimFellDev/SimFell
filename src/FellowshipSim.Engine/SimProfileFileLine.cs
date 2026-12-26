namespace FellowshipSim.Engine;

internal sealed record SimProfileFileLine(SimProfileLineKind Kind, string Key, bool Adds, NumberedText Line, IReadOnlyList<NumberedText> CommentsAbove)
{
    private const string AddSymbol = "+=", AssignSymbol = "=";

    private static readonly NumberedText Blank = new(0, "");

    public List<NumberedText> CommentsBelow { get; } = [];

    public IEnumerable<NumberedText> Written => CommentsBelow.Count == 0 ? [.. CommentsAbove, Line] : [.. CommentsAbove, Line, .. CommentsBelow, Blank];

    public SimProfileFileLine WithText(string text) => this with { Line = Line with { Text = text } };

    public SimProfileFileLine Assigning() => Adds ? WithText($"{Key}{AssignSymbol}{Value}") with { Adds = false } : this;

    public string Value => Line.Text[(Line.Text.IndexOf('=') + 1)..].Trim();

    public static bool IsAdding(string line) => line.IndexOf('=') is > 0 and var assignAt && line[..(assignAt + 1)].EndsWith(AddSymbol, StringComparison.Ordinal);
}
