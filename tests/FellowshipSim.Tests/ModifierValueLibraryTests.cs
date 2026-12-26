using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests;

public sealed class ModifierValueLibraryTests : IDisposable
{
    private static readonly SimSettings Settings = new(20, 20, DegreeOfParallelism: 4, Seed: 1);

    private static readonly Visitor Owner = Visitor.DataFolderOwner;

    private readonly RankingEngine _engine = new();
    private readonly string _data = Path.Combine(Path.GetTempPath(), $"simfell-values-{Guid.NewGuid():N}");
    private readonly ModifierValueLibrary _library;

    public ModifierValueLibraryTests() => _library = new ModifierValueLibrary(new DiskBlobStore(_data));

    public void Dispose()
    {
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }

    private Task<IReadOnlyDictionary<Modifier, double>> Measure(SimcProfile profile, SimSettings settings, RankFocus? focus = null,
        IReadOnlySet<ModifierKind>? kinds = null, Visitor? visitor = null) =>
        ModifierValues.MeasureAsync(_engine, profile, settings, focus ?? new(RankMeasure.Dps), kinds: kinds, store: _library.For(visitor ?? Owner));

    [Fact]
    public async Task Values_Are_Measured_Once_For_One_Build_List_Fight_And_Measure()
    {
        var profile = RankingFixture.Profile("Rime");
        var first = await Measure(profile, Settings);
        var again = await Measure(RankingFixture.Profile("Rime"), Settings with { Iterations = 900, DegreeOfParallelism = 2, TargetError = 0.1, DropTempers = 3, MaxLegendaries = 2 });
        Assert.Single(_engine.Requests);
        Assert.Equal(first, again);
        profile.Build.AddToBag(new BagItem(GearItem.Of("Rime")[0].Id, 1));
        await Measure(profile, Settings);
        Assert.Single(_engine.Requests);
    }

    [Fact]
    public async Task Another_Build_List_Fight_Seed_Focus_Set_Of_Kinds_Or_Visitor_Is_Measured_Again()
    {
        var profile = RankingFixture.Profile("Rime");
        await Measure(profile, Settings);
        var requests = 1;
        async Task Again(Task measured)
        {
            await measured;
            Assert.Equal(++requests, _engine.Requests.Count);
        }
        await Again(Measure(profile with { ActionList = profile.ActionList + "\n" }, Settings));
        await Again(Measure(profile with { Build = RankingFixture.Tempers(profile.Build, _ => 3).ApplyTo(profile.Build) }, Settings));
        await Again(Measure(profile, Settings with { DurationSeconds = 30 }));
        await Again(Measure(profile, Settings with { TargetCount = 2 }));
        await Again(Measure(profile, Settings with { Seed = 5 }));
        await Again(Measure(profile, Settings, new(RankMeasure.Dps, RankMeasure.Hps)));
        await Again(Measure(profile, Settings, new(RankMeasure.Hps, RankMeasure.Hps)));
        await Again(Measure(profile, Settings, new(RankMeasure.Balance, RankMeasure.Hps)));
        await Again(Measure(profile, Settings, new(RankMeasure.Balance, RankMeasure.Ehrps)));
        await Again(Measure(profile, Settings, kinds: new HashSet<ModifierKind> { ModifierKind.Glyph }));
        await Again(Measure(profile, Settings, visitor: new Visitor("a1b2", OwnsDataFolder: false)));
        await Measure(profile, Settings);
        Assert.Equal(requests, _engine.Requests.Count);
    }

    [Fact]
    public void Another_Engine_Version_Is_Another_Key()
    {
        var profile = RankingFixture.Profile("Rime");
        string Key(string engine) => ModifierValueKey.Of(engine, profile, Settings, new(RankMeasure.Dps), ModifierValues.StageFor("Rime", new(RankMeasure.Dps), Settings.DurationSeconds, 1), []);
        Assert.Equal(Key("1"), Key("1"));
        Assert.NotEqual(Key("1"), Key("2"));
        Assert.Contains(typeof(ModifierValueKey).Module.ModuleVersionId.ToString(), ModifierValueKey.EngineVersion);
    }

    [Fact]
    public async Task The_File_Keeps_The_Latest_40_Measures_And_A_Damaged_File_Is_Measured_Again()
    {
        var store = _library.For(Owner);
        var values = new Dictionary<Modifier, double> { [new(ModifierKind.Glyph, 7)] = -1.5, [new(ModifierKind.Aspect, 7)] = 2 };
        for (var i = 0; i < 45; i++) await store.SaveAsync($"key{i}", values);
        Assert.Null(await store.FindAsync("key4"));
        Assert.Equal(values, await store.FindAsync("key5"));
        Assert.Equal(values, await store.FindAsync("key44"));

        await File.WriteAllTextAsync(Path.Combine(_data, DataFolderNames.ModifierValuesFile), "[{");
        Assert.Null(await store.FindAsync("key44"));
        await store.SaveAsync("key1", values);
        Assert.Equal(values, await store.FindAsync("key1"));
    }

    [Fact]
    public async Task A_Second_Droptimizer_Run_Of_One_Profile_Uses_The_First_Runs_Values()
    {
        var profile = RankingFixture.Profile("Rime");
        var options = new RankOptions([new(5, 100, 6)], new(RankMeasure.Dps), FullResults: 1);
        Task<DroptimizerResult> Run() => DroptimizerRun.RunAsync(_engine, profile, Settings, DungeonRun.Default, GearItem.DungeonsOf("Rime"), options, store: _library.For(Owner));
        var first = await Run();
        Assert.Equal(2, _engine.Requests.Count);
        var second = await Run();
        Assert.Equal(3, _engine.Requests.Count);
        Assert.Equal(first.Result.Rows, second.Result.Rows);
    }
}
