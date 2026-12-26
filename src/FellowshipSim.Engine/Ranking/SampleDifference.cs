namespace FellowshipSim.Engine.Ranking;

internal readonly record struct SampleDifference(double Mean, double Error, double DegreesOfFreedom)
{
    public double Margin => StudentT.ErrorsOf(DpsMoments.ConfidenceZScore, DegreesOfFreedom) * Error;

    public static SampleDifference Of(FightSample row, FightSample against)
    {
        var (rowError, againstError) = (row.SquaredError, against.SquaredError);
        var squaredError = rowError + againstError;
        var freedom = squaredError > 0
            ? squaredError * squaredError / (rowError * rowError / (row.Fights - 1) + againstError * againstError / (against.Fights - 1))
            : row.Fights - 1 + (against.Fights - 1);
        return new SampleDifference(row.Mean - against.Mean, Math.Sqrt(squaredError), freedom);
    }
}
