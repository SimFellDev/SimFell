using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

internal static class ExactReplayAssertions
{
    public static void Hold(ReplayResult result)
    {
        Assert.True(result.MatchedLogHits > 0);
        Assert.Equal(result.LogHits, result.MatchedLogHits + result.LoggedHitsDealt);
        double logTotal = result.LogDamage.Sum(d => d.DealtAmount);
        Assert.Equal(logTotal, result.DamageDealt, Math.Max(1e-6, logTotal * 1e-9));
        Assert.Equal(result.Issues.Count, ReplayFindings.From(result).Sum(f => f.Issues.Count));
        foreach (var issue in result.Issues.Where(i => i.Expected != null))
        {
            Assert.True(issue.Observed.HasValue, issue.ToString());
        }
        foreach (var issue in result.Issues.Where(i => i.Category is IssueCategory.Damage or IssueCategory.Ticks or IssueCategory.GlobalCooldown
                     or IssueCategory.Cooldown or IssueCategory.Resources or IssueCategory.Auras))
        {
            Assert.True(issue.Expected != null && issue.Observed.HasValue, issue.ToString());
        }
    }
}
