using System.Reflection;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests.Services;

public class CandidateLimitsTests
{
    [Fact]
    public void Every_Host_Has_A_Positive_Limit_For_Every_Focus()
    {
        var hosts = typeof(CandidateLimits).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(CandidateLimits)).Select(p => (CandidateLimits)p.GetValue(null)!).ToList();
        Assert.Equal(3, hosts.Count);
        Assert.All(hosts, host => Assert.All(Enum.GetValues<Role>().SelectMany(role => RankFocus.AllOf(role, incomingDamage: true)), focus => Assert.True(host.For(focus) > 0)));
    }
}
