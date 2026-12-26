using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record CustomizationResult(SimcProfile Base, CharacterBuild Best, SimSettings Settings, RankMeasure Measure, CustomizationSteps Steps,
    RankResult Result, bool GemTiersChanged)
{
    public const int BestId = 1;

    public const string BestLabel = "Best customizations";

    public const string GemTiersNote = "Both builds have the gem tiers picked.";

    public const string UnsourcedGemPowerNote = "The build has gem power and no gems, so its gems and gem power bonuses stay as they are.";

    public SavedRanking ToSaved() => SavedRanking.Of(RankingKind.Customizations, Measure, Result,
        Steps.Steps.Count == 0 ? [] : [new SavedRankingRow(BestId, BestLabel, StepsText, CustomizationDifference.ChangeOf(Base.Build, Best), [])],
        Settings, Notes, customizations: Steps);

    private IReadOnlyList<string> Notes =>
    [
        .. GemTiersChanged ? [GemTiersNote] : Array.Empty<string>(),
        .. CustomizationCandidates.HasUnsourcedGemPower(Base.Build) ? [UnsourcedGemPowerNote] : Array.Empty<string>(),
        .. Steps.RoundLimitReached ? [$"The run ended at its {Steps.Rounds} {(Steps.Rounds == 1 ? "round" : "rounds")}. Load the best build and run again to find more."] : Array.Empty<string>(),
    ];

    private string StepsText => $"{Steps.Steps.Count} {(Steps.Steps.Count == 1 ? "change" : "changes")}";
}
