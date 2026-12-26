using FellowshipSim.Core.Engine;

namespace FellowshipSim.UI.Pages;

public static class SeedInput
{
    public const string Placeholder = "New for each run";

    public const string Tip = "Empty, each run has its own seeds. A whole number, or a result's seed (a UUID), repeats a run exactly";

    public static RunSeed? Read(string? text, RunSeed? current) =>
        string.IsNullOrWhiteSpace(text) ? null : RunSeed.Parse(text.Trim()) ?? current;
}
