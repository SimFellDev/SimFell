namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One logged cast of a <see cref="PatternGroup"/>: its whole-fight file, its first hit's time in seconds of its phase's time
/// in combat in that file (<see cref="PhaseSeconds"/>), its first hit's time in seconds of the log, and its hits.
/// </summary>
internal sealed record PatternCast(string Fight, double PhaseSeconds, double Seconds, IReadOnlyList<PatternCastHit> Hits);
