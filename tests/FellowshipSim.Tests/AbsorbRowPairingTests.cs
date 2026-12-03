using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class AbsorbRowPairingTests(ITestOutputHelper output)
{
    [Fact]
    public async Task The_Barriers_Row_Compares_The_Logs_Applications_Alone()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        HealthMeasure.AbsorbRow? row = null;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Helena", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var barrier = HealthMeasure.From(result).Absorbs.SingleOrDefault(r => r.ByHero && r.Id == 1_000_000 + HoldTheLine.BarrierEffectId);
                if (barrier != null) row = row == null ? barrier : row.Add(barrier);
            }
        }
        if (row == null) return;
        output.WriteLine($"barrier: log applications {row.LogApplications}, engine {row.EngineApplications}, calibration {row.Calibration:F3}");
        Assert.True(row.EngineApplications > row.LogApplications);
        Assert.InRange(row.Calibration, 0.98, 1.02);
    }
}
