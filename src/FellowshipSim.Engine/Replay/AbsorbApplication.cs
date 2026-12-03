namespace FellowshipSim.Engine.Replay;

public sealed record AbsorbApplication(int Id, string Name, bool ByHero, int Target, double Time, double Amount);
