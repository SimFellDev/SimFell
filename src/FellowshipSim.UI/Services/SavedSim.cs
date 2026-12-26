using System.Text.Json.Serialization;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Jobs;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.UI.Services;

public sealed record SavedSim(
    string Id,
    string Title,
    string Hero,
    string ProfileName,
    string Profile,
    int Targets,
    SimResult Result,
    DateTime CreatedAt,
    IReadOnlyList<SimRun>? Runs = null,
    bool Favorite = false,
    SimSettings? Settings = null,
    SavedRanking? Ranking = null)
{
    public const string SimTitle = "Sim";

    [JsonIgnore]
    public string KindTitle => TitleOf(Ranking?.Kind);

    public static string TitleOf(SimJob job) => job.RankingKind is { } kind ? RankingKinds.Title(kind) : job.Kind.ToString();

    public static string TitleOf(RankingKind? ranking) => ranking is { } kind ? RankingKinds.Title(kind) : SimTitle;
}

public sealed record SimRun(
    string Label,
    string Detail,
    string Hero,
    string ActionListName,
    string ActionListValue,
    string Profile,
    SimResult Result)
{
    public const string CurrentBuildLabel = RankingView.BaseLabel;
}
