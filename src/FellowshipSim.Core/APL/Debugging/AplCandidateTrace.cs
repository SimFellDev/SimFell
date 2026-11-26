namespace FellowshipSim.Core.APL.Debugging;

/// <summary>
/// One candidate <c>target_if</c> read, and the expression's values at it: an enemy, or for an ability with a party member
/// target a party member by its name (<see cref="Enemy"/> has the member's name).
/// </summary>
public sealed record AplCandidateTrace(string Enemy, AplNodeTrace Value);
