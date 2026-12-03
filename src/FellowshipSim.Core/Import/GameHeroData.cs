namespace FellowshipSim.Core.Import;

public static partial class GameHeroData
{
    public static GameHeroRecord? ByName(string name) =>
        Heroes.FirstOrDefault(h => h.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
