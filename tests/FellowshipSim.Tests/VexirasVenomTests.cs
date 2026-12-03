using FellowshipSim.Core.Customization.Legendaries;

namespace FellowshipSim.Tests;

public class VexirasVenomTests
{
    [Theory]
    [InlineData(1787, 15061, 3.931, 1.401, 0.335, 2506)]
    [InlineData(1321, 13122, 3.923, 1.738, 0.200, 2043)]
    [InlineData(2506, 20136, 0.377, 1.305, 0.472, 2006)]
    public void A_Refresh_Spreads_The_Ticks_Left_And_The_Crit_Over_The_Ticks_Of_A_New_Venom(
        double tick, double crit, double left, double nextTick, double sinceTick, double logged)
    {
        double refreshed = VexirasVenom.RefreshedTick(tick, 0.28 * crit, left, nextTick, sinceTick);

        Assert.InRange(refreshed / logged, 0.99, 1.01);
    }
}
