namespace FellowshipSim.Engine.Ranking;

public static class RankingSteps
{
    public static string NameOf(RankingStep step) => step switch
    {
        RankingStep.FullResults => "Full results",
        RankingStep.ModifierValues => "Modifier values",
        RankingStep.Combinations => "Combinations",
        RankingStep.Sample => "Sample",
        RankingStep.WholeGain => "Whole gain",
        _ => "Candidates",
    };
}
