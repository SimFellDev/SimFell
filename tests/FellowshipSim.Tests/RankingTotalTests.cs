using System.Globalization;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class RankingTotalTests
{
    private const int Limit = 18_000;

    [Theory]
    [InlineData(18_000, false, false, false)]
    [InlineData(18_001, true, false, false)]
    [InlineData(300_000, true, false, false)]
    [InlineData(300_001, true, true, false)]
    [InlineData(10_000_000, true, true, false)]
    [InlineData(10_000_001, false, false, true)]
    public void A_Bag_Has_The_Note_The_Warning_And_The_Maximum_From_Their_Thresholds(long combinations, bool sample, bool warning, bool aboveTheMost)
    {
        var total = new RankingTotal(RankingKind.BestInBag, combinations, Limit);
        Assert.Equal(sample, total.HasSample);
        Assert.Equal(warning, total.HasWarning);
        Assert.Equal(aboveTheMost, total.IsAboveTheMost);
    }

    [Fact]
    public void A_Sample_Is_Of_A_Bag_Alone() =>
        Assert.False(new RankingTotal(RankingKind.Droptimizer, Limit + 1, Limit).HasSample);

    [Theory]
    [InlineData(RankingKind.Droptimizer, 61, "61 items")]
    [InlineData(RankingKind.Droptimizer, 1, "1 item")]
    [InlineData(RankingKind.BestInBag, 304_128, "304,128 combinations")]
    [InlineData(RankingKind.Customizations, 142, "About 142 changes in the first round")]
    public void The_Text_Names_The_Kind_Counted(RankingKind kind, long count, string text) =>
        Assert.Equal(text, new RankingTotal(kind, count, Limit).Text(CultureInfo.InvariantCulture));

    [Fact]
    public void The_Texts_Have_The_Total_The_Limit_And_The_Most()
    {
        var culture = CultureInfo.InvariantCulture;
        Assert.Equal("304,128 combinations take long to sim. Uncheck items or lock slots for a faster result.",
            new RankingTotal(RankingKind.BestInBag, 304_128, Limit).WarningText(culture));
        Assert.StartsWith("Above 18,000 combinations with different stats, a sample", new RankingTotal(RankingKind.BestInBag, 18_001, Limit).SampleText(culture));
        Assert.Equal("The run cannot start: the bag has 10,000,001 combinations, and the most is 10,000,000.",
            new RankingTotal(RankingKind.BestInBag, 10_000_001, Limit).MostText(culture));
    }
}
