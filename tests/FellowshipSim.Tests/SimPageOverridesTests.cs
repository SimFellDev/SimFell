using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.UI.Apl;
using FellowshipSim.UI.Build;
using FellowshipSim.UI.Debugger;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Services;
using FellowshipSim.UI.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.Extensions.Logging.Abstractions;

namespace FellowshipSim.Tests;

public class SimPageOverridesTests
{
    private const string FrostBolt = "override.ability.frost_bolt.coefficient=2.2", IceComet = "override.ability.ice_comet.damage_multiplier=1.1",
        IceBlitz = "override.ability.ice_blitz.cooldown=90", Invictus = "override.ability.invictus.damage_multiplier=2";

    private const string Actions = "actions=/ice_blitz\nactions+=/ice_comet\nactions+=/frost_bolt\n";

    private const string Settings = "iterations=5\nthreads=1\nseed=3\nduration=60\ntargets=2\nlength_variance=0\n";

    private static EngineOverride Entry(string line) => EngineOverrideLine.Parse(line);

    private static string[] Lines(IEnumerable<EngineOverride>? overrides) => [.. (overrides ?? []).Select(EngineOverrideLine.Format)];

    private static string[] LinesOf(string profile) => Lines(SimProfile.Parse(profile).Settings.Overrides);

    private static SimPageState Imported(string text)
    {
        var state = new SimPageState { ProfileText = text };
        state.ImportProfile();
        Assert.Equal("", state.ImportStatus.Text);
        return state;
    }

    private static string RunText(SimPageState state, CompareRow row) => state.SimProfileText(state.BuildOf(row)!, state.OwnListText(row)!, row.Overrides);

    private static ProfileLinesEdit Edit(string text, params SimProfileProblem[] problems) => new(text, problems);

    [Fact]
    public void A_Load_Keeps_The_Overrides_And_A_Profile_Without_Them_Clears_Them()
    {
        var page = Imported($"{FrostBolt}\nrime=\"Base\"\n{IceBlitz}\n{Settings}{Actions}");
        Assert.Equal([FrostBolt, IceBlitz], Lines(page.Overrides));
        var text = page.SimProfileText(page.Build, page.ActionListText!);

        var loaded = new SimPageState();
        Assert.True(loaded.LoadSim(text));
        Assert.Equal([FrostBolt, IceBlitz], Lines(loaded.Overrides));
        Assert.Equal(text, loaded.SimProfileText(loaded.Build, loaded.ActionListText!));

        Assert.True(loaded.LoadSim($"rime=\"Base\"\n{Settings}{Actions}"));
        Assert.Empty(loaded.Overrides);
        Assert.DoesNotContain("override", loaded.SimProfileText(loaded.Build, loaded.ActionListText!));
    }

    [Fact]
    public void The_Preview_Has_The_Override_Lines_Above_The_Hero_Line_And_Reads_As_The_Run()
    {
        var page = Imported($"rime=\"Base\"\n{Settings}{Actions}");
        var plain = page.SimProfileText(page.Build, page.ActionListText!);
        Assert.Equal(plain, page.PreviewText(page.ActionListText!));

        page.Overrides = [Entry(FrostBolt), Entry(IceBlitz)];

        var preview = page.PreviewText(page.ActionListText!);
        Assert.Equal($"{FrostBolt}\n{IceBlitz}\n\n{plain}", preview);
        Assert.Equal(page.SimProfileText(page.Build, page.ActionListText!), SimProfile.Parse(preview).Format());
    }

    [Fact]
    public void A_Rows_Run_Has_The_Pages_Overrides_Then_Its_Own_And_Its_Own_Wins()
    {
        var page = Imported($"rime=\"Base\"\n{Actions}");
        page.Overrides = [Entry(FrostBolt), Entry(IceComet)];
        page.Extra = SimExtra.Compare;
        var row = new CompareRow { Overrides = [Entry(IceBlitz), Entry("override.ability.frostbolt.coefficient=3")] };
        page.CompareRows.AddRange([new CompareRow(), row]);

        Assert.Equal([FrostBolt, IceComet], LinesOf(RunText(page, page.CompareRows[0])));
        Assert.Equal([IceComet, IceBlitz, "override.ability.frostbolt.coefficient=3"], LinesOf(RunText(page, row)));
        Assert.Null(page.OverridesProblem());
    }

    [Theory]
    [InlineData($"{FrostBolt}\nrime=\"Base\"\ntalents=avalanche/coalescing_frost\n{IceComet}\n{Settings}{Actions}\ncopy=\"Longer blitz\"\n{IceBlitz}\n\ncopy=\"Other\",Base\ntalents=avalanche/chilling_finesse\noverride.ability.frost_bolt.coefficient=3\n")]
    [InlineData($"{FrostBolt}\noverride.ability.frost_bolt.coefficient=3\nrime=\"Base\"\n{Settings}{Actions}\ncopy=One\n{FrostBolt}\ncopy=Two\nactions+=/cold_snap\n")]
    [InlineData($"{Invictus}\nxavian=\"Base\"\n{Settings}incoming_damage=false\nactions=/sun_strike\ncopy=One\ntalents=invictus\ncopy=Two\ntalents=\n")]
    public async Task Compare_Has_The_Dps_Of_The_Command_Line_For_Each_Profile_Of_A_File(string text)
    {
        var folder = Directory.CreateTempSubdirectory("simfell-").FullName;
        try
        {
            var path = Path.Combine(folder, "file.simc");
            var output = Path.Combine(folder, "report.json");
            File.WriteAllText(path, text);
            Assert.Equal(0, (int)typeof(CliOptions).Assembly.EntryPoint!.Invoke(null, [new[] { "--profile", path, "--format", "json", "--output", output }])!);
            var report = JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(output), JsonSerializerOptions.Web)!;

            var page = Imported(text);
            page.Threads = 1;

            Assert.Null(page.OverridesProblem());
            Assert.Equal(3, report.Rows.Count);
            Assert.Equal(report.Rows.Count, page.CompareRows.Count);
            Assert.Contains(report.Rows, r => r.Overrides > 0);
            var engine = new LocalSimEngine();
            foreach (var (expected, row) in report.Rows.Zip(page.CompareRows))
            {
                var sim = SimProfile.Parse(RunText(page, row));
                var result = await engine.SimulateAsync(sim.Profile, sim.Settings);
                Assert.Equal(expected.ProfileName, sim.Profile.Build.Name);
                Assert.Equal(expected.Dps, result.MeanDps);
                Assert.Equal(expected.Overrides, result.Overrides?.Count ?? 0);
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_Page_Override_Is_Left_Out_Of_The_Rows_With_No_Use_For_It_And_Is_A_Problem_When_No_Row_Has_One()
    {
        var page = Imported("xavian=\"Base\"\nactions=/auto_attack\n");
        var with = SimcProfile.Parse("xavian=\"With\"\ntalents=invictus\nactions=/auto_attack\n");
        page.Overrides = [Entry(Invictus)];
        Assert.Equal("Xavian has no ability 'invictus'", page.OverridesProblem());

        page.Extra = SimExtra.Compare;
        page.CompareRows.AddRange([new CompareRow(), new CompareRow { Copy = with }]);
        Assert.Null(page.OverridesProblem());
        Assert.Empty(LinesOf(RunText(page, page.CompareRows[0])));
        Assert.Equal([Invictus], LinesOf(RunText(page, page.CompareRows[1])));

        page.CompareRows.RemoveAt(1);
        Assert.Equal("Xavian has no ability 'invictus'", page.OverrideProblem(page.Overrides[0]));
    }

    [Fact]
    public void An_Override_Of_A_Finders_Talent_Applies_To_Its_Variant_Alone()
    {
        var page = Imported("xavian=\"Base\"\nactions=/auto_attack\n");
        page.Overrides = [Entry(Invictus)];
        page.Extra = SimExtra.Finder;
        page.Finder = FinderKind.Sigils;
        Assert.NotNull(page.OverridesProblem());

        page.Finder = FinderKind.Talents;

        Assert.Null(page.OverridesProblem());
        Assert.Empty(LinesOf(page.SimProfileText(page.Build, "actions=/auto_attack")));
        var variant = BuildFinders.Variants(page.Build, FinderKind.Talents, FinderRanks.NextRank).Single(v => v.Label == "Invictus");
        Assert.Equal([Invictus], LinesOf(page.SimProfileText(variant.Build, "actions=/auto_attack")));
    }

    [Fact]
    public void A_Rows_Own_Override_Is_A_Problem_Of_The_Row_While_Compare_Is_On()
    {
        var page = Imported($"rime=\"Base\"\n{Actions}");
        var row = new CompareRow { Overrides = [Entry(Invictus)] };
        page.CompareRows.AddRange([new CompareRow(), row]);

        Assert.Equal("Rime has no ability 'invictus'", page.OverridesProblem(row));
        Assert.Null(page.OverridesProblem());
        page.Extra = SimExtra.Compare;
        Assert.Equal("Rime has no ability 'invictus'", page.OverridesProblem());
        Assert.Throws<SimcLineException>(() => SimProfile.Parse(RunText(page, row)));
    }

    [Fact]
    public void A_Row_Whose_Saved_Build_Is_Not_Read_Yet_Has_No_Problem()
    {
        var page = Imported($"rime=\"Base\"\n{Actions}");
        page.Extra = SimExtra.Compare;
        page.Overrides = [Entry(Invictus)];
        var row = new CompareRow { Saved = new ProfileEntry("Xavian", "Main") };
        page.CompareRows.Add(row);

        Assert.Null(page.OverridesProblem());
        Assert.Empty(page.RunBuilds());

        row.SavedBuild = BuildEditor.NewBuild("Xavian");
        Assert.Equal("Xavian has no ability 'invictus'", page.OverridesProblem());
    }

    [Fact]
    public void Another_Hero_Keeps_The_List_With_Its_Problem()
    {
        var page = Imported($"{FrostBolt}\nrime=\"Base\"\n{Actions}");

        page.UseBuild(BuildEditor.NewBuild("Ardeos"));

        Assert.Equal([FrostBolt], Lines(page.Overrides));
        Assert.Equal("Ardeos has no ability 'frost_bolt'", page.OverridesProblem());
    }

    [Fact]
    public void Text_That_Does_Not_Read_Is_A_Problem_And_Leaves_The_List_Until_It_Reads()
    {
        var page = Imported($"{FrostBolt}\nrime=\"Base\"\n{Actions}");

        page.OverrideLines.Read(Edit("override.abilty.x.cooldown=1", new SimProfileProblem(1, "'abilty' is no kind of override (ability, hero, talent, aspect, sigil, protective_enchant, glyph, relic, weapon, legendary, gem)")));
        Assert.Equal("'abilty' is no kind of override (ability, hero, talent, aspect, sigil, protective_enchant, glyph, relic, weapon, legendary, gem)", page.OverridesProblem());
        Assert.Equal("override.abilty.x.cooldown=1", page.OverrideLines.Text);
        Assert.Equal([FrostBolt], Lines(page.Overrides));

        page.OverrideLines.DropUnread();
        Assert.Null(page.OverridesProblem());

        page.OverrideLines.Read(Edit($"# note\n{IceBlitz}\n\n{IceComet}\noverride.ability.iceblitz.cooldown=60"));
        Assert.Equal([IceComet, "override.ability.iceblitz.cooldown=60"], Lines(page.Overrides));
        Assert.Equal($"{IceComet}\noverride.ability.iceblitz.cooldown=60", page.OverrideLines.Text);
    }

    [Fact]
    public void The_Cards_Lines_Are_The_Override_Lines_Alone()
    {
        var page = Imported($"{FrostBolt}\nrime=\"Base\"\n{Settings}{Actions}");

        Assert.Equal(FrostBolt, page.LinesOf(SimPageState.OverrideKeys));
        Assert.Equal("", new SimPageState().LinesOf(SimPageState.OverrideKeys));
    }

    [Fact]
    public void Loading_A_Run_Puts_Its_Overrides_In_The_Page_And_None_For_A_Run_With_None()
    {
        var page = Imported($"{FrostBolt}\nrime=\"Base\"\n{Settings}{Actions}");
        page.Extra = SimExtra.Compare;
        var row = new CompareRow { Overrides = [Entry(IceBlitz)] };
        page.CompareRows.Add(row);
        SimRun Run(string profile) => new("Base", "", "Rime", "Mine", "", profile, new SimResult(1, 1, 1, 0, new Dictionary<string, double>(), 1, 60));

        page.LoadRun(Run(RunText(page, row)));

        Assert.Equal([FrostBolt, IceBlitz], Lines(page.Overrides));
        Assert.Equal(SimExtra.None, page.Extra);
        Assert.Equal("Mine", page.ActionListName);
        Assert.Equal([FrostBolt, IceBlitz], LinesOf(page.SimProfileText(page.Build, page.ActionListText!)));

        page.LoadRun(Run($"rime=\"Base\"\n{Actions}"));
        Assert.Empty(page.Overrides);
    }

    [Fact]
    public void An_Imported_Fight_Leaves_The_Pages_Overrides()
    {
        var page = Imported($"{FrostBolt}\nrime=\"Base\"\n{Actions}");

        page.LoadImportedFight($"rime=\"Base\"\n{Settings}");

        Assert.Equal([FrostBolt], Lines(page.Overrides));
    }

    [Fact]
    public void A_Runs_Detail_Names_Its_Own_Overrides_Up_To_Two_And_Counts_More()
    {
        var build = BuildEditor.NewBuild("Rime");

        Assert.Equal("Default", SimPageState.RunDetail("Default", build, []));
        Assert.Equal("Default · Frost Bolt coefficient 2.2, Ice Blitz cooldown 90", SimPageState.RunDetail("Default", build, [Entry(FrostBolt), Entry(IceBlitz)]));
        Assert.Equal("Default · 3 overrides", SimPageState.RunDetail("Default", build, [Entry(FrostBolt), Entry(IceBlitz), Entry(IceComet)]));
    }

    [Fact]
    public void The_Action_List_Of_A_File_With_Copies_Is_Its_First_Profiles()
    {
        Assert.Equal("actions=/frost_bolt", ActionListsCard.ActionListOf($"{FrostBolt}\nrime=\"Base\"\nactions=/frost_bolt\n\ncopy=One\nactions=/ice_comet").Trim());
        Assert.Equal("actions=/frost_bolt", ActionListsCard.ActionListOf("rime=\"Base\"\nactions=/frost_bolt").Trim());
    }

    [Fact]
    public async Task The_Debugger_Replays_A_Runs_Own_Overrides()
    {
        const string slow = "override.ability.frost_bolt.cast_time=4";
        var plain = SimProfile.Parse($"rime=\"Base\"\n{Settings}actions=/frost_bolt\n");
        var sim = SimProfile.Parse($"{slow}\n{plain.Format()}");
        var engine = new LocalSimEngine();
        var result = await engine.SimulateAsync(sim.Profile, sim.Settings);
        var debugger = new AplDebuggerState();

        debugger.OpenSimFight("Sim", sim.Format(), plain.Settings, result);
        var trace = await engine.TraceFightAsync(debugger.SimProfile!, debugger.SimSettings!);

        Assert.Equal([slow], Lines(debugger.SimSettings!.Overrides));
        Assert.Equal(result.Casts, trace.Casts);
        var haste = 1.5;
        Assert.InRange(trace.Casts[1].Time - trace.Casts[0].Time, 4 / haste, 4);
        Assert.InRange(result.Overrides!.Single().Default, 0.1, 3.9);
    }

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters, SimPageState? page = null) where T : IComponent
    {
        await using var services = new ServiceCollection().AddSingleton(page ?? new SimPageState()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString());
    }

    [Fact]
    public async Task The_Card_Has_A_Row_For_Each_Override_With_The_Games_Value_And_Its_Problem()
    {
        var page = Imported($"{FrostBolt}\nrime=\"Base\"\n{Actions}");
        Dictionary<string, object?> parameters = new() { ["State"] = page };
        page.Overrides = [.. page.Overrides, Entry(Invictus)];

        var card = System.Net.WebUtility.HtmlDecode(await RenderAsync<OverridesCard>(parameters));

        Assert.Contains(">Frost Bolt<", card);
        Assert.Contains(">coefficient<", card);
        Assert.Contains($">Game {AbilityFields.Text(OverrideNames.Of(page.Build).Values(OverrideKind.Ability, "frost_bolt").Single(v => v.Name == "coefficient").Default)}<", card);
        Assert.Contains("value=\"2.2\"", card);
        Assert.Contains("Rime has no ability 'invictus'", card);
        Assert.DoesNotContain("Every value is the game's.", card);

        page.Overrides = [];
        Assert.Contains("Every value is the game's.", System.Net.WebUtility.HtmlDecode(await RenderAsync<OverridesCard>(parameters)));
    }

    private sealed class NoScripts : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }

    private sealed class CardHost : ComponentBase
    {
        [Parameter] public SimPageState Page { get; set; } = null!;

        [Parameter] public Action<CardHost> Created { get; set; } = null!;

        protected override void OnInitialized() => Created(this);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<OverridesCard>(0);
            builder.AddComponentParameter(1, "State", Page);
            builder.CloseComponent();
        }

        public void Render() => StateHasChanged();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_Talent_Added_To_The_Same_Build_Object_Checks_The_Same_Overrides_Again(bool inText)
    {
        const string problem = "Xavian has no ability 'invictus'";
        var page = Imported("xavian=\"Base\"\nactions=/sun_strike\n");
        if (inText) page.OverrideLines.Read(Edit($"{Invictus}\noverride.x=1"));
        else page.Overrides = [Entry(Invictus)];
        var build = page.Build;
        var talent = SimcProfile.Parse("xavian=\"With\"\ntalents=invictus\n").Build.Talents.Single();
        CardHost? host = null;
        await using var services = new ServiceCollection().AddSingleton<IJSRuntime>(new NoScripts()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var card = await renderer.RenderComponentAsync<CardHost>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Page"] = page, ["Created"] = (Action<CardHost>)(created => host = created),
            }));
            string Html() => System.Net.WebUtility.HtmlDecode(card.ToHtmlString());
            Assert.Equal(inText, Html().Contains(EngineOverrideLine.KeyProblem));
            Assert.Contains(problem, Html());
            Assert.DoesNotContain("value=\"invictus\"", Html());

            build.Talents.Add(talent);
            host!.Render();

            Assert.Same(build, page.Build);
            Assert.DoesNotContain(problem, Html());
            Assert.Equal(!inText, Html().Contains("value=\"invictus\""));
            Assert.Equal(inText, Html().Contains(EngineOverrideLine.KeyProblem));
        });
    }

    [Fact]
    public async Task The_Finder_Card_Has_The_Count_When_The_Page_Has_Overrides()
    {
        var page = Imported($"{FrostBolt}\nrime=\"Base\"\n{IceBlitz}\n{Actions}");
        Assert.Contains("With 2 overrides", await RenderAsync<FinderCard>(new() { ["State"] = page }, page));

        page.Overrides = [];
        Assert.DoesNotContain("override", await RenderAsync<FinderCard>(new() { ["State"] = page }, page));
    }

    [Fact]
    public async Task The_Notice_Has_A_Row_For_Each_Override_And_No_Markup_For_None()
    {
        var applied = OverrideCheck.Applied(BuildEditor.NewBuild("Rime"), [Entry("override.ability.frost_bolt.cast_time=4")])!;

        var notice = await RenderAsync<OverrideNotice>(new() { ["Overrides"] = applied });

        Assert.Contains("Overridden game values", notice);
        Assert.Contains("Frost Bolt cast time", notice);
        Assert.Contains(">4<", notice);
        Assert.Equal("", (await RenderAsync<OverrideNotice>(new() { ["Overrides"] = null })).Trim());
    }

    [Fact]
    public async Task The_Fields_List_Every_Kind_And_Have_A_Numbers_Own_Minimum()
    {
        var build = BuildEditor.NewBuild("Rime");
        var fields = System.Net.WebUtility.HtmlDecode(await RenderAsync<OverrideFields>(new()
        {
            ["Build"] = build,
            ["Overrides"] = (IReadOnlyList<EngineOverride>)[Entry("override.hero.rime.anima_per_winter_orb=6")],
        }));

        Assert.All(EngineOverrideLine.Kinds, kind => Assert.Contains($">{EngineOverrideLine.KindTitle(kind)}</option>", fields));
        Assert.Contains(">Protective enchant</option>", fields);
        Assert.Contains(">anima per winter orb<", fields);
        Assert.Contains(">Game 9<", fields);
        Assert.Contains("min=\"0\"", fields);
        var whole = await RenderAsync<OverrideFields>(new() { ["Build"] = build, ["Overrides"] = (IReadOnlyList<EngineOverride>)[Entry("override.hero.rime.max_winter_orbs=6")] });
        Assert.Contains("max=\"10000\" step=\"1\"", whole);
        Assert.DoesNotContain("step=\"1\"", fields);
        Assert.Contains("step=\"any\"", fields);
        Assert.DoesNotContain("max=\"10000\"", fields);
        Assert.Null(new OverrideValueName("x", -1, null).Least);
    }

    [Fact]
    public void A_Coefficient_And_Its_Tuned_Value_Are_A_Problem_Of_The_Page_And_Of_A_Rows_Own_Line()
    {
        const string tuned = "override.ability.frost_bolt.intellect_coefficient=3", problem = "coefficient and intellect_coefficient set the same value";
        var page = Imported($"rime=\"Base\"\n{Actions}");
        page.Overrides = [Entry(FrostBolt), Entry(tuned)];
        Assert.Equal(problem, page.OverridesProblem());

        page.Overrides = [Entry(FrostBolt)];
        page.Extra = SimExtra.Compare;
        page.CompareRows.Clear();
        page.CompareRows.Add(new CompareRow());
        var row = new CompareRow { Overrides = [Entry(tuned)] };
        page.CompareRows.Add(row);
        Assert.Null(page.OverridesProblem());
        Assert.Equal([tuned], LinesOf(RunText(page, row)));

        page.Overrides = [Entry(tuned)];
        row.Overrides = [Entry(FrostBolt)];
        Assert.Equal(problem, page.OverridesProblem());
    }
}
