using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class LoggedApplicationsTests
{
    private const int Player = 5, Effect = 1002819;

    private static LogAura Line(double time, LogAuraType type, int enemy, int ability = Effect, int source = Player) => new()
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
            Line(10.000, LogAuraType.ApplyDebuff, 7), Line(10.002, LogAuraType.ApplyDebuffStack, 8), Line(10.003, LogAuraType.RefreshDebuff, 9),
            Line(10.001, LogAuraType.RemoveDebuff, 10), Line(10.002, LogAuraType.ApplyDebuff, 11, ability: 1002603), Line(10.002, LogAuraType.ApplyDebuff, 12, source: 6),
            Line(10.060, LogAuraType.ApplyDebuffStack, 7));
        var options = new ReplayOptions();

        Assert.Equal([7, 8, 9], lines.Claim(10.030, options).Select(u => u.Id));
        Assert.Equal([7], lines.Claim(10.030, options).Select(u => u.Id));
        Assert.Empty(lines.Claim(10.030, options));
    }

    [Fact]
    public void An_Application_With_No_Lines_Near_It_Reaches_No_Enemy()
    {
        var lines = Lines(Line(10.0, LogAuraType.ApplyDebuff, 7));
        Assert.Empty(lines.Claim(10.2, new ReplayOptions()));
        Assert.Equal([7], lines.Claim(10.05, new ReplayOptions()).Select(u => u.Id));
    }
}
