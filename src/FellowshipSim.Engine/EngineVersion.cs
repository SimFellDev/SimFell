using System.Reflection;

namespace FellowshipSim.Engine;

public static class EngineVersion
{
    private const string VersionMetadataKey = "SimFellVersion";

    private const char CommitSeparator = '+';

    private const int CommitCharacters = 8;

    public static string Text { get; } = TextOf(
        typeof(EngineVersion).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == VersionMetadataKey)?.Value,
        typeof(EngineVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public static string TextOf(string? released, string? informational)
    {
        if (released != null) return released;
        var commit = informational?.Split(CommitSeparator).Skip(1).FirstOrDefault() ?? "";
        return commit.Length == 0 ? "development" : $"development {commit[..Math.Min(commit.Length, CommitCharacters)]}";
    }
}
