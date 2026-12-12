namespace FellowshipSim.Engine.Replay;

internal readonly record struct FightLevels(IReadOnlyList<MemberLevels> Members, double Seconds);
