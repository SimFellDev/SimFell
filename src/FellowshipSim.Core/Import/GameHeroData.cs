namespace FellowshipSim.Core.Import;

public static partial class GameHeroData
{
    /// <summary>The hero record named <paramref name="name"/> in any case, or null.</summary>
    public static GameHeroRecord? ByName(string name) =>
        Heroes.FirstOrDefault(h => h.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
