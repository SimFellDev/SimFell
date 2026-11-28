namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One hit of a <see cref="PatternCast"/>: its time in seconds of the log, its member, the base amount it counts at (an
/// avoided hit at the mean of its ability's landed hits on its member) and whether it was a crit or avoided.
/// </summary>
internal readonly record struct PatternCastHit(double Seconds, int Target, double Base, bool Crit, bool Avoided);
