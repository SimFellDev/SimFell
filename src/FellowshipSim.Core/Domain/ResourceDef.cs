namespace FellowshipSim.Core.Domain;

public sealed record ResourceDef(string Name, double Max, double Initial = 0)
{
    public string AplName { get; } = Name.ToLowerInvariant().Replace(' ', '_').Replace("'", "");

    public IReadOnlyList<string> Aliases { get; init; } = [];
}
