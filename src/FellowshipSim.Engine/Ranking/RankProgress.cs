using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Ranking;

public sealed record RankProgress(int Stage, int Stages, long FightsDone, long FightsExpected, int CandidatesDone = 0, int Candidates = 0)
{
    [JsonIgnore]
    public bool IsFullResults => Stage > Stages;
}
