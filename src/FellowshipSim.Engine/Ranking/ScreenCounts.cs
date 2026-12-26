using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Ranking;

public sealed record ScreenCounts(int Sampled, int Checked, bool SecondFit, int Reaching, int Picked, double ErrorPercent)
{
    [JsonIgnore]
    public bool LimitReached => Reaching > Picked;
}
