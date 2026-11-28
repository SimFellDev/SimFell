namespace FellowshipSim.UI.Pages;

/// <summary>
/// The list of a damage pattern on the Sim page: the built-in default list (no <c>incoming_hit</c> line), the profile's own
/// <c>incoming_hit</c> lines, or none (<c>incoming_hit=none</c>).
/// </summary>
public enum PatternList { Default, Custom, None }
