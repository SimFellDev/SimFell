using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Ranking;

public sealed record CustomizationSteps(IReadOnlyList<CustomizationStep> Steps, int Rounds, bool RoundLimitReached, int Candidates = 0, long Fights = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool StoppedByTheLossLimit = false)
{
    [JsonIgnore]
    public CustomizationCost Cost => Steps.Aggregate(new CustomizationCost(), (sum, step) => sum + (step.Cost ?? new CustomizationCost()));

    [JsonIgnore]
    public int Rerolls => Steps.Count(s => s.Reroll != TreeReroll.None);
}
