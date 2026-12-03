namespace FellowshipSim.Engine.Replay;

public sealed record DamageSplit(string Condition, int HitsWith, double RatioWith, int HitsWithout, double RatioWithout);
