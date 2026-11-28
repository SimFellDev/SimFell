namespace FellowshipSim.Engine;

/// <summary>
/// A sim profile imported from a logged fight (<see cref="ISimEngine.ImportFightAsync"/>): its text, or the problem that
/// stops the import. <see cref="CurrentPatch"/> is true for a fight of the patch the engine models
/// (<see cref="Logs.GamePatch.Current"/>), and true for a fight with no report start time.
/// </summary>
public sealed record ImportedProfile(string? Text, string? Problem, bool? CurrentPatch);
