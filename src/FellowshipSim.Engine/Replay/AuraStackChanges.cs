namespace FellowshipSim.Engine.Replay;

public readonly record struct AuraStackChanges(List<StackGain> Gains, List<double> Losses);
