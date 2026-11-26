namespace FellowshipSim.Core.Dungeons;

/// <summary>
/// The difficulties a dungeon runs at, with each one's creature health and damage scale. <see cref="Levels"/> is the game data's,
/// from FellowshipSim.Codex.Generators.
/// </summary>
public static partial class DifficultyScaling
{
    /// <summary>The Base difficulty.</summary>
    public static DifficultyLevel Base => Levels[0];

    /// <summary>The difficulty of Eternal level <paramref name="eternal"/> (0 for Base); null when there is none.</summary>
    public static DifficultyLevel? At(int eternal) => Levels.FirstOrDefault(l => l.Eternal == eternal);

    /// <summary>
    /// The difficulty of the game's difficulty number <paramref name="difficulty"/> (a fight's <c>difficultyLevel</c> in
    /// FellowshipLogs); null when there is none.
    /// </summary>
    public static DifficultyLevel? WithDifficulty(int difficulty) => Levels.FirstOrDefault(l => l.Difficulty == difficulty);
}
