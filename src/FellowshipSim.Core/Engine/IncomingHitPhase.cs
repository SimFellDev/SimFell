namespace FellowshipSim.Core.Engine;

/// <summary>
/// The part of a fight an <see cref="IncomingHitKind"/> hits in. A training fight is a boss phase. In a dungeon fight a boss
/// phase is a time with a boss in combat, and a trash phase a time with enemies in combat and no boss.
/// </summary>
public enum IncomingHitPhase
{
    /// <summary>Every time with an enemy in combat.</summary>
    Any,

    /// <summary>A time with a boss in combat.</summary>
    Boss,

    /// <summary>A time with enemies in combat and no boss.</summary>
    Trash,
}
