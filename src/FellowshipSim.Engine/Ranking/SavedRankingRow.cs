using System.Text.Json.Serialization;
using FellowshipSim.Core.Customization;

namespace FellowshipSim.Engine.Ranking;

public sealed record SavedRankingRow(int Id, string Label, string Detail, BuildChange Change, IReadOnlyList<string> Dungeons)
{
    [JsonIgnore]
    public IReadOnlyList<ModifierChange> Removed => [.. (Change.Modifiers ?? []).Where(m => m.Count < 0)];

    [JsonIgnore]
    public IReadOnlyList<ModifierChange> Added => [.. (Change.Modifiers ?? []).Where(m => m.Count > 0)];
}
