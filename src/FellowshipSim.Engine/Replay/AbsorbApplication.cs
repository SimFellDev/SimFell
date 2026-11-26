namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One application of an absorb in a replay: its log ID and name, whether the hero cast it, the target's actor ID, and its
/// amount. An absorb of the hero's is the engine's; an absorb of another caster's on the hero has the log's amount.
/// </summary>
public sealed record AbsorbApplication(int Id, string Name, bool ByHero, int Target, double Time, double Amount);
