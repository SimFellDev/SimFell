namespace FellowshipSim.Engine.Replay;

internal readonly record struct FightPhaseWindows(IReadOnlyList<TimeWindow> Boss, IReadOnlyList<TimeWindow> Combat, double Seconds);
