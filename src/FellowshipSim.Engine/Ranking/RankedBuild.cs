using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record RankedBuild(SimcProfile Base, SavedRanking Ranking)
{
    public static RankedBuild Of(DroptimizerResult result) => new(result.Base, result.ToSaved());

    public static RankedBuild Of(BestInBagResult result) => new(result.Base, result.ToSaved());

    public static RankedBuild Of(CustomizationResult result) => new(result.Base, result.ToSaved());
}
