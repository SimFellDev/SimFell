using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// The enemies of an application on several enemies, from the log's application lines of its effect
/// (<see cref="LoggedApplications"/>): the cluster nearest the engine's moment, one line for each enemy, each line taken once.
/// </summary>
public class LoggedApplicationsTests
{
    private const int Player = 5, Effect = 1002819;

    private static LogAura Line(double time, string type, int enemy, int ability = Effect, int source = Player) => new()
    {
        Time = time, Type = type, AbilityId = ability, Source = new UnitRef(source, 1), Target = new UnitRef(enemy, 1),
    };

    private static LoggedApplications Lines(params LogAura[] auras) => new(new ReplayScript
    {
        Player = new ReplayPlayer { Id = Player },
        Observations = new ReplayObservations { Auras = auras.ToList() },
    }, Effect);

    [Fact]
    public void An_Application_Takes_The_Lines_Of_The_Nearest_Cluster_Once_Each()
    {
        var lines = Lines(
            Line(10.000, "applydebuff", 7), Line(10.002, "applydebuffstack", 8), Line(10.003, "refreshdebuff", 9),
            Line(10.001, "removedebuff", 10), Line(10.002, "applydebuff", 11, ability: 1002603), Line(10.002, "applydebuff", 12, source: 6),
            Line(10.060, "applydebuffstack", 7));
        var options = new ReplayOptions();

        // 30 ms after the first line: the cluster at 10.000 to 10.003, not the line at 10.060.
        Assert.Equal([7, 8, 9], lines.Claim(10.030, options).Select(u => u.Id));
        // A second application in the same moment takes the next cluster; then none is left.
        Assert.Equal([7], lines.Claim(10.030, options).Select(u => u.Id));
        Assert.Empty(lines.Claim(10.030, options));
    }

    [Fact]
    public void An_Application_With_No_Lines_Near_It_Reaches_No_Enemy()
    {
        var lines = Lines(Line(10.0, "applydebuff", 7));
        Assert.Empty(lines.Claim(10.2, new ReplayOptions()));
        Assert.Equal([7], lines.Claim(10.05, new ReplayOptions()).Select(u => u.Id));
    }
}
