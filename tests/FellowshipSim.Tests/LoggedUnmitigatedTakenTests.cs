namespace FellowshipSim.Tests;

/// <summary>The log's unmitigated damage of each member (<see cref="LoggedUnmitigatedTaken"/>), as numbers.</summary>
public class LoggedUnmitigatedTakenTests
{
    [Fact]
    public void The_Logs_Unmitigated_Damage_Counts_An_Avoided_Hit_At_Its_Abilitys_Mean_Landed_Hit()
    {
        var taken = new LoggedUnmitigatedTaken();
        foreach (string e in new[]
        {
            """{"unmitigatedAmount":1000}""", """{"unmitigatedAmount":1200}""", """{"hitType":7}""", """{"unmitigatedAmount":500}""",
        })
        {
            using var doc = System.Text.Json.JsonDocument.Parse(e);
            taken.Add(e.Contains("500") ? "Ada" : "Gwen", 5, doc.RootElement.Clone());
        }
        var perSecond = taken.PerSecond(10);
        Assert.Equal((2200 + 1100) / 10.0, perSecond["Gwen"], 9);
        Assert.Equal(50, perSecond["Ada"], 9);
    }
}
