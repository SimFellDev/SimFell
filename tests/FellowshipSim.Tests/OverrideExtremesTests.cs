using System.Diagnostics;
using System.Text.Json;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class OverrideExtremesTests(ITestOutputHelper output)
{
    private static readonly TimeSpan LongestFight = TimeSpan.FromSeconds(0.5);

    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(30);

    private readonly record struct TimedLine(string Line, double Seconds, string Problem);

    public static TheoryData<string> Heroes => [.. Catalog.Heroes.Keys];

    private static CharacterBuild BuildOf(string hero) => new()
    {
        Name = "x", Hero = hero, PrimaryStat = 1000, Stamina = 500, CritRating = 200, HasteRating = 200, SpiritRating = 100,
        Talents = [.. Catalog.CreateHero(hero).TalentTreeSlots.Select(slot => slot.TalentId)],
        GemPower = OverrideBuilds.OfEveryColour(OverrideBuilds.RankTwoPower),
        LegendaryItemIds = [.. Catalog.Legendaries(hero).Select(legendary => legendary.ItemIds[0])],
    };

    private static string EveryAbility(CharacterBuild build)
    {
        var slugs = HeroImporter.Import(build).Abilities.OrderByDescending(ability => ability.BaseCooldownSeconds).Select(ability => AplNames.Slug(ability.Name)).Distinct();
        return string.Join('\n', slugs.Select((slug, at) => $"actions{(at == 0 ? "" : "+")}=/{slug}"));
    }

    private static SimResult Sim(CharacterBuild build, AplActionLists actions, FightOptions fight, EngineOverride entry)
    {
        EngineOverride[] overrides = [entry];
        Hero Guarded()
        {
            var hero = HeroImporter.Import(build, EngineOverrides.Of(overrides));
            hero.FightGuard!.LongestFight = LongestFight;
            return hero;
        }
        return OverriddenSim.Checked(OverriddenSim.Run(overrides, () => SimResult.From(new MonteCarloSimulator(Guarded, actions)
            .Run(SimTime.FromSeconds(30), 1, targetCount: 3, degreeOfParallelism: 1, fight: fight))), overrides);
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public async Task Each_Value_At_0_1_And_Its_Largest_Number_Gives_A_Finite_Result_Or_A_Problem_With_Its_Line(string hero)
    {
        var build = BuildOf(hero);
        var actions = AplParser.ParseScript(EveryAbility(build));
        var fight = new SimSettings(1, 30, TargetCount: 3, StartingSpirit: 100).FightFor(new SimcProfile(build, ""));
        var names = OverrideNames.Of(build);
        var slowest = new List<TimedLine>();
        var lines = from kind in EngineOverrideLine.Kinds
                    from record in names.Records(kind)
                    from value in record.Values
                    from amount in new[] { 0, 1, value.Most ?? 1e9 }
                    select new EngineOverride(kind, record.Slug, value.Name, amount);
        foreach (var entry in lines)
        {
            if (new OverrideCheck(build, [entry]).Problem(entry) is { } refused)
            {
                Assert.True(entry.Amount < 1 || refused.Part != OverridePart.Number, $"{EngineOverrideLine.Format(entry)}: {refused.Text}");
                continue;
            }
            var line = EngineOverrideLine.Format(entry);
            var began = Stopwatch.GetTimestamp();
            var said = "";
            try
            {
                var result = await Task.Run(() => Sim(build, actions, fight, entry)).WaitAsync(Longest);
                JsonSerializer.Serialize(Stream.Null, result, JsonSerializerOptions.Web);
            }
            catch (SimEngineException problem)
            {
                Assert.EndsWith($" with these overrides: {line[EngineOverrideLine.Prefix.Length..]}", problem.Message);
                said = problem.Message.Split(" with these")[0];
            }
            catch (TimeoutException)
            {
                Assert.Fail($"{line} is still running after {Longest.TotalSeconds} seconds");
            }
            slowest.Add(new TimedLine(line, Stopwatch.GetElapsedTime(began).TotalSeconds, said));
        }
        foreach (var (line, seconds, said) in slowest.OrderByDescending(timed => timed.Seconds).Take(3)) output.WriteLine($"{seconds:0.00} s {line} {said}");
    }
}
