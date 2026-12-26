namespace FellowshipSim.Engine.Ranking;

public readonly record struct RankGain(RankMeasure Measure, double Percent, double MarginPercent)
{
    public int Verdict => Math.Abs(Percent) <= MarginPercent ? 0 : Math.Sign(Percent);

    public static MeasuredMean? MeanOf(RankRow row, RankMeasure side) => side == RankMeasure.Dps ? row.Dps : row.Survival;

    public static RankGain? OfSide(RankMeasure side, RankRow row, RankRow against)
    {
        if (MeanOf(row, side) is not { GainMargin: { } margin } own || MeanOf(against, side) is not { } worn) return null;
        var gain = RankFocus.LowerIsBetter(side) ? worn.Mean - own.Mean : own.Mean - worn.Mean;
        return new RankGain(side, PercentOf(gain, worn.Mean), PercentOf(margin, worn.Mean));
    }

    public static double PercentOf(double amount, double against) => against > 0 ? amount / against * Percentage.PerFraction : 0;
}
