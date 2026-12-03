namespace FellowshipSim.Core.Domain;

public abstract partial class GameDungeon
{
    public abstract int Id { get; }

    public abstract string Name { get; }

    public abstract IReadOnlyList<CodexPlacement> Placements { get; }
}
