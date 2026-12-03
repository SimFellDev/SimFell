namespace FellowshipSim.Engine.Replay;

internal sealed record PatternCast(string Fight, double PhaseSeconds, double Seconds, IReadOnlyList<PatternCastHit> Hits);
