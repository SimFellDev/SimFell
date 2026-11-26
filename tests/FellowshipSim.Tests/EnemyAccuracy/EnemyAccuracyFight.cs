namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// One whole-fight file of the measure: its name, its <c>dungeonstart</c> level, its tank's hero, the log's side, the sim's
/// side over its fights, and the creature IDs of its dungeon text's groups (the creatures of the sim).
/// </summary>
public sealed record EnemyAccuracyFight(string Name, int Level, string TankHero, EnemyLog Log, EnemySideTally Sim, IReadOnlySet<int> Creatures);
