namespace FellowshipSim.UI.Shared;

public readonly record struct PendingAction(string What, Func<Task> Then);
