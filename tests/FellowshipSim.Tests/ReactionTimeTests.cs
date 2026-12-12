using System.Globalization;
using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class ReactionTimeTests(ITestOutputHelper output)
{
    private const double IdleSeconds = 1.0;

    private sealed record Delay(string Hold, string Ability, double Seconds, string Fight, double At);

    private readonly record struct HoldEnd(string Hold, SimTime End);

    private readonly record struct DelayGroup(string Name, List<Delay> Delays);

    [Fact]
    public async Task Delay_After_Each_Hold_Over_Current_Patch_Fights()
    {
        if (Environment.GetEnvironmentVariable("REACTION_HERO") is not { Length: > 0 } heroName)
        {
            output.WriteLine("REACTION_HERO is not set; nothing to measure.");
            return;
        }
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var delays = new List<Delay>();
        var fights = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var driver = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false });
                Watch(hero, $"{reportCode} #{fightId}", delays);
                driver.Run();
                fights++;
            }
        }
        if (fights == 0)
        {
            output.WriteLine($"No {heroName} fight of patch {GamePatch.Current.Name} in {library.FightsDirectory}.");
            return;
        }

        var text = Format(heroName, fights, delays);
        var folder = Path.Combine(library.DataDirectory, "accuracy", heroName);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "reaction.txt"), text);
        output.WriteLine(text);
        Assert.NotEmpty(delays);
    }

    private static void Watch(Hero hero, string fight, List<Delay> delays)
    {
        var gcdEnd = SimTime.FromSeconds(-1);
        var castEnd = SimTime.FromSeconds(-1);
        var channelEnd = SimTime.FromSeconds(-1);
        var readyAt = new Dictionary<string, SimTime>();
        hero.OnCastStarted += (ability, _, now) =>
        {
            if (ability.IgnoresGcd || ability.UsableDuringGcd) return;
            var holds = new List<HoldEnd> { new("global cooldown", gcdEnd), new("cast time", castEnd), new("channel", channelEnd) };
            if (readyAt.TryGetValue(ability.Name, out var ready)) holds.Add(new HoldEnd("cooldown", ready));
            var last = holds.MaxBy(h => h.End);
            gcdEnd = hero.GlobalCooldownEndTime;
            if (last.End.TotalSeconds < 0) return;
            delays.Add(new Delay(last.Hold, ability.Name, (now - last.End).TotalSeconds, fight, now.TotalSeconds));
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (!ability.IsInstant) castEnd = now;
            if (ability.Cooldown > SimTime.Zero && hero.FindCooldown(ability) is { } cooldown)
            {
                readyAt[ability.Name] = cooldown.ChargesAt(now) == 0 ? now + SimTime.FromSeconds(hero.GetCooldownRemains(ability, now)) : now;
            }
        };
        hero.OnChannelEnded += (_, _, now, clipped) => { if (!clipped) channelEnd = now; };
    }

    private static string Format(string hero, int fights, List<Delay> delays)
    {
        var builder = new StringBuilder();
        builder.AppendLine(CultureInfo.InvariantCulture, $"{hero}: delay from the end of the last hold to the next cast on the global cooldown, {fights} fights, patch {GamePatch.Current.Name}");
        builder.AppendLine(CultureInfo.InvariantCulture, $"Statistics over delays under {IdleSeconds:0.0}s; 'idle' counts the longer ones. 1 frame = {PeriodicEffect.ServerFrameSeconds:0.000}s.");
        builder.AppendLine();
        Table(builder, delays.GroupBy(d => d.Hold).OrderByDescending(g => g.Count()).Select(g => new DelayGroup(g.Key, g.ToList())));
        builder.AppendLine();
        builder.AppendLine("After a channel, by the next ability:");
        Table(builder, delays.Where(d => d.Hold == "channel").GroupBy(d => d.Ability).OrderByDescending(g => g.Count()).Select(g => new DelayGroup(g.Key, g.ToList())));
        builder.AppendLine();
        builder.AppendLine("After the global cooldown, by the next ability:");
        Table(builder, delays.Where(d => d.Hold == "global cooldown").GroupBy(d => d.Ability).OrderByDescending(g => g.Count()).Take(12).Select(g => new DelayGroup(g.Key, g.ToList())));
        return builder.ToString();
    }

    private static void Table(StringBuilder builder, IEnumerable<DelayGroup> groups)
    {
        builder.AppendLine(CultureInfo.InvariantCulture, $"{"",-22}{"n",6}{"idle",6}{"<=1fr",7}{"min",8}{"p10",8}{"p25",8}{"median",8}{"p75",8}{"p90",8}{"mean",8}");
        foreach (var (name, all) in groups)
        {
            var seconds = all.Where(d => d.Seconds < IdleSeconds).Select(d => d.Seconds).Order().ToList();
            if (seconds.Count == 0) continue;
            double Percentile(double quantile) => seconds[(int)Math.Round(quantile * (seconds.Count - 1))];
            var frame = seconds.Count(x => x <= PeriodicEffect.ServerFrameSeconds + 0.005);
            builder.AppendLine(CultureInfo.InvariantCulture,
                $"{name,-22}{all.Count,6}{all.Count - seconds.Count,6}{frame,7}{seconds[0],8:0.000}{Percentile(0.1),8:0.000}{Percentile(0.25),8:0.000}{Percentile(0.5),8:0.000}{Percentile(0.75),8:0.000}{Percentile(0.9),8:0.000}{seconds.Average(),8:0.000}");
        }
    }
}
