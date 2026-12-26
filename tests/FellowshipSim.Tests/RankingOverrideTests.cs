using System.Globalization;
using FellowshipSim.Cli;
using FellowshipSim.Core;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;
using FellowshipSim.Reports;

namespace FellowshipSim.Tests;

public sealed class RankingOverrideTests : IDisposable
{
    private const int SplintersOff = 1, FewerTempers = 2;

    private static readonly EngineOverride FrostBolt = new(OverrideKind.Ability, "frost_bolt", "damage_multiplier", 3);
    private static readonly EngineOverride Splinters = new(OverrideKind.Aspect, "amethyst_splinters", "debuff_damage_percentage", 0.5);
    private static readonly EngineOverride Spite = new(OverrideKind.Legendary, "frostwyrms_spite", "stack_buff_for_instant_single_damage_max_num_stacks", 20);

    private readonly LocalSimEngine _engine = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("simfell-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static BuildChange WithoutSplinters(CharacterBuild build)
    {
        var splinters = build.Augmentations.Single(a => Catalog.CreateAugmentation(a.Id, a.Rank)?.Name == "Amethyst Splinters");
        return new BuildChange(Modifiers: [new ModifierChange(new Modifier(ModifierKind.Aspect, splinters.Id), -splinters.Rank)]);
    }

    private static RankRequest Request()
    {
        var request = RankingFixture.Request("Rime", candidates: 0);
        return request with
        {
            Settings = request.Settings with { Overrides = [FrostBolt, Splinters] },
            Candidates = [new RankCandidate(SplintersOff, WithoutSplinters(request.Base.Build)), new RankCandidate(FewerTempers, RankingFixture.Tempers(request.Base.Build, _ => 4))],
            Options = request.Options with { Stages = [new RankStage(0, 200, 2)] },
        };
    }

    [Fact]
    public async Task Each_Row_Is_The_Sim_Of_Its_Build_With_The_Overrides_Of_Its_Records()
    {
        var request = Request();
        var result = await _engine.RankAsync(request);
        foreach (var row in result.Rows.Prepend(result.Base))
        {
            IReadOnlyList<EngineOverride> expected = row.CandidateId == SplintersOff ? [FrostBolt] : [FrostBolt, Splinters];
            var profile = RankSims.ProfileOf(request.Base, request.Candidates.FirstOrDefault(c => c.Id == row.CandidateId));
            var sim = await _engine.SimulateAsync(profile, request.Settings with { Iterations = 200, Overrides = expected });
            Assert.Equal(sim.MeanDps, row.Mean, sim.MeanDps * 1e-9);
            var full = result.Results.Single(r => r.CandidateId == row.CandidateId).Result;
            Assert.Equal(expected.Select(o => o.Amount), full.Overrides!.Select(o => o.Amount));
        }
        var plain = await _engine.RankAsync(request with { Settings = request.Settings with { Overrides = null } });
        Assert.True(plain.Base.Mean < result.Base.Mean);
        Assert.All(plain.Results, r => Assert.Null(r.Result.Overrides));
    }

    [Fact]
    public async Task A_Later_Rounds_Build_Without_The_Record_Has_The_Other_Overrides()
    {
        var request = Request();
        var next = request.Base with { Build = WithoutSplinters(request.Base.Build).ApplyTo(request.Base.Build) };
        var result = await _engine.RankAsync(request with { Base = next, Candidates = [] });
        Assert.Equal([3.0], result.Results.Single().Result.Overrides!.Select(o => o.Amount));
    }

    [Fact]
    public async Task An_Override_Outside_The_Starting_Build_Is_Refused_By_Every_Ranking()
    {
        var profile = RankingFixture.Profile("Rime");
        profile.Build.AddToBag(new BagItem(GearItem.Of("Rime").First(i => i is { Kind: GearKind.Hands, Legendary: false } && profile.Build.Gear.All(p => p.ItemId != i.Id)).Id, 0));
        var settings = new SimSettings(2, 10, Overrides: [new EngineOverride(OverrideKind.Glyph, "the_monarch", "cooldown_acceleration", 0.2)]);
        foreach (var run in new Func<Task>[]
                 {
                     () => DroptimizerRun.RunAsync(_engine, profile, settings, DungeonRun.Default, ["Stormwatch"]),
                     () => BestInBagRun.RunAsync(_engine, profile, settings, BagPicks.Every, 10),
                     () => CustomizationRun.RunAsync(_engine, profile, settings, CustomizationOptions.Every),
                 })
        {
            Assert.EndsWith("The Monarch is not in this build.", (await Assert.ThrowsAsync<SimEngineException>(run)).Message);
        }
    }

    [Fact]
    public async Task A_Candidates_Profile_Has_The_Overrides_Of_Its_Records_And_The_Reports_Name_The_Starting_Builds()
    {
        var profile = RankingFixture.Profile("Rime");
        var head = GearItem.Of("Rime").First(i => i is { Kind: GearKind.Head, Legendary: false });
        profile.Build.AddToBag(new BagItem(head.Id, 0));
        var engine = new RankingEngine { ScoreOf = b => b.Gear.Any(p => p.ItemId == head.Id) ? 2000 : 1000 };
        var ranked = RankedBuild.Of(await BestInBagRun.RunAsync(engine, profile, new SimSettings(2, 10, Overrides: [FrostBolt, Spite]), BagPicks.Every, 10));
        var view = new RankingView(ranked.Ranking, ranked.Base.Build, CultureInfo.InvariantCulture);

        Assert.Equal([FrostBolt, Spite], SimProfile.Parse(view.ProfileOf(ranked.Base, null).Format()).Settings.Overrides);
        Assert.Equal([FrostBolt], SimProfile.Parse(view.ProfileOf(ranked.Base, view.Lines.Single()).Format()).Settings.Overrides);
        const string FrostBoltText = "Override: Frost Bolt damage multiplier 3 (game 1)";
        Assert.Contains(FrostBoltText, RankingSummary.Format(ranked));
        Assert.Contains(FrostBoltText, RankingReportWriter.Render(ranked, GamePatch.Current, DateTime.UnixEpoch));
    }

    [Fact]
    public void A_File_With_A_Copy_Is_A_Usage_Error_Of_A_Ranking()
    {
        var path = Path.Combine(_folder, "rime.simc");
        File.WriteAllText(path, RankingFixture.Profile("Rime").Format() + "\ncopy=\"Longer blitz\"\noverride.ability.ice_blitz.cooldown=90\n");
        var exitCode = (int)typeof(CliOptions).Assembly.EntryPoint!.Invoke(null, [new[] { "--profile", path, "--rank", "customizations" }])!;
        Assert.Equal(2, exitCode);
    }
}
