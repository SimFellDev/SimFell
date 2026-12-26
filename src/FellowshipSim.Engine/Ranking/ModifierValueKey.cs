using System.Security.Cryptography;
using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class ModifierValueKey
{
    private sealed record Measured(string Engine, CharacterBuild Build, string ActionList, SimSettings Fight, RankFocus Focus, RankStage Stage, IReadOnlyList<ModifierChange> Changes);

    public static string EngineVersion { get; } = $"{typeof(CharacterBuild).Module.ModuleVersionId}/{typeof(ModifierValueKey).Module.ModuleVersionId}";

    public static string Of(string engine, SimcProfile profile, SimSettings settings, RankFocus focus, RankStage stage, IReadOnlyList<ModifierChange> changes)
    {
        var build = profile.Build.Copy();
        (build.Name, build.LogSource) = ("", "");
        build.Bag.Clear();
        var fight = settings with { Seeds = null, Iterations = 1, TargetError = 0, DegreeOfParallelism = null, MaxLegendaries = SimSettings.DefaultMaxLegendaries, DropTempers = null };
        var measured = new Measured(engine, build, profile.ActionList, fight, focus, stage, changes);
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(measured, SimChunks.Json)));
    }
}
