using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class NaturalSelectionLogTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("Helena", 356, 344)]
    [InlineData("Meiko", 208, 208)]
    [InlineData("Xavian", 12, 12)]
    public async Task The_Max_Health_Follows_Natural_Selection(string heroName, int expectedInSpans, int expectedWithin)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int logId = LogIds.Effect(PartyBuffs.NaturalSelectionEffectId);
        int inSpans = 0, within = 0, outside = 0, outsideWithin = 0, firstIsRemoval = 0, players = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var events = script.Commands.Where(c => c.Kind == CommandKind.ExternalAura && c.AbilityId == logId && c.Target?.Id == playerId).OrderBy(c => c.Time).ToList();
                if (events.Count == 0) continue;
                players++;
                if (events[0].AuraEventType == "removebuff") firstIsRemoval++;
                var spans = new List<(double From, double To)>();
                for (int i = 0; i < events.Count; i++)
                {
                    if (events[i].AuraEventType != "removebuff") continue;
                    var back = events.Skip(i + 1).FirstOrDefault(c => c.AuraEventType == "applybuff");
                    spans.Add((events[i].Time, back?.Time ?? double.PositiveInfinity));
                }
                var hero = ReplayDriver.CreateHero(script);
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var r in result.HealthReadings)
                {
                    bool near = Math.Abs(r.EngineMax / r.LogMax - 1) <= 0.01;
                    if (spans.Any(s => r.Time > s.From + 0.0005 && r.Time < s.To - 0.0005)) { inSpans++; if (near) within++; }
                    else { outside++; if (near) outsideWithin++; }
                }
            }
        }
        output.WriteLine($"{heroName}: players with Natural Selection {players}, first event a removal {firstIsRemoval}; readings in its spans {inSpans}, max health within 1% {within}; outside {outside}, within 1% {outsideWithin}");
        if (players == 0) return;
        Assert.Equal(players, firstIsRemoval);
        Assert.Equal((expectedInSpans, expectedWithin), (inSpans, within));
    }
}
