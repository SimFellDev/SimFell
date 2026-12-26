using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Engine;

public sealed record AppliedOverride(string Line, string Record, string Value, double Default, double Amount)
{
    public string Title() => $"{Record} {ValueText(Value)}";

    public string Text() => $"{Title()} {AbilityFields.Text(Amount)}";

    public string GameText() => $"{Text()} (game {AbilityFields.Text(Default)})";

    public static string ValueText(string value) => value.Replace('_', ' ');

    public static string CountText(int count) => $"{count} {(count == 1 ? "override" : "overrides")}";
}
