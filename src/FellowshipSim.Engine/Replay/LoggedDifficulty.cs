using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Engine.Replay;

public static class LoggedDifficulty
{
    public const int EternalGameMode = 5;

    public const int PinnacleGameMode = 6;

    public const int OtherGameMode = 0;

    public const int CasualLevel = 1;

    public static DifficultyLevel? Of(int level, int? gameMode) => gameMode == OtherGameMode ? null : RowOf(level, gameMode);

    public static DifficultyLevel? RowOf(int level, int? gameMode) =>
        level == CasualLevel && gameMode is not (EternalGameMode or PinnacleGameMode) ? null : DifficultyScaling.WithDifficulty(level);

    public static string Problem(int level, int? gameMode) => gameMode == OtherGameMode
        ? $"The run has no game mode, as every run from before patch {GamePatch.Current.Name}, so its difficulty level {level} is no Eternal level."
        : $"The run's difficulty level {level} is no Eternal level.";
}
