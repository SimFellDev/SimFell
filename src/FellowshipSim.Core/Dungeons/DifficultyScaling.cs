namespace FellowshipSim.Core.Dungeons;

public static partial class DifficultyScaling
{
    public static DifficultyLevel Base => Levels[0];

    public static DifficultyLevel? At(int eternal) => Levels.FirstOrDefault(l => l.Eternal == eternal);

    public static DifficultyLevel? WithDifficulty(int difficulty) => Levels.FirstOrDefault(l => l.Difficulty == difficulty);
}
