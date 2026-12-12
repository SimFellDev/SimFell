using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests;

public class DpsDistributionTests
{
    [Fact]
    public void The_Quartiles_Are_Between_The_Fights_Around_Them()
    {
        var distribution = DpsDistribution.Of([40, 10, 30, 20])!;

        Assert.Equal(17.5, distribution.LowerQuartile);
        Assert.Equal(25, distribution.Median);
        Assert.Equal(32.5, distribution.UpperQuartile);
        Assert.Equal(4, distribution.Counts.Sum());
    }

    [Fact]
    public void One_Fight_Is_Every_Quartile()
    {
        var distribution = DpsDistribution.Of([10])!;

        Assert.Equal(10, distribution.LowerQuartile);
        Assert.Equal(10, distribution.Median);
        Assert.Equal(10, distribution.UpperQuartile);
        Assert.Equal([1], distribution.Counts);
    }
}
