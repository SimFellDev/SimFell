using FellowshipSim.Engine;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests.Services;

public sealed class SimResultLibraryTests : IDisposable
{
    private readonly string _data = Path.Combine(Path.GetTempPath(), $"simfell-results-{Guid.NewGuid():N}");
    private readonly DiskBlobStore _store;
    private readonly SimResultLibrary _results;
    private static readonly Visitor FirstVisitor = new("a1b2", OwnsDataFolder: false);
    private static readonly Visitor SecondVisitor = new("c3d4", OwnsDataFolder: false);

    public SimResultLibraryTests()
    {
        _store = new DiskBlobStore(_data);
        _results = new SimResultLibrary(_store);
    }

    private static SavedSim Sim(string id, DateTime createdAt) => new(id, $"sim {id}", "Rime", "sww", "rime=\"sww\"", 1,
        new SimResult(5000, 4000, 6000, 300, new Dictionary<string, double> { ["Frost Bolt"] = 600 }, 100, 300), createdAt);

    [Fact]
    public async Task A_Saved_Sim_Reads_Back_By_Its_Id()
    {
        var sim = Sim("a1", new DateTime(2026, 10, 23, 1, 0, 0, DateTimeKind.Utc));
        await _results.SaveAsync(FirstVisitor, sim);

        var read = await _results.GetAsync(FirstVisitor, "a1");
        Assert.NotNull(read);
        Assert.Equal(sim.Title, read.Title);
        Assert.Equal(5000, read.Result.MeanDps);
        Assert.Equal(600, read.Result.AbilityDps["Frost Bolt"]);
        Assert.Null(await _results.GetAsync(FirstVisitor, "missing"));
        Assert.Null(await _results.GetAsync(FirstVisitor, "..\\..\\a1"));
    }

    [Fact]
    public async Task Saved_Sims_List_Newest_First_And_Skip_An_Unreadable_File()
    {
        await _results.SaveAsync(FirstVisitor, Sim("old", new DateTime(2026, 10, 22, 0, 0, 0, DateTimeKind.Utc)));
        await _results.SaveAsync(FirstVisitor, Sim("new", new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc)));
        await _store.WriteAsync(FirstVisitor.Key("results/broken.json"), "{ not json");

        Assert.Equal(["new", "old"], (await _results.ListAsync(FirstVisitor)).Select(s => s.Id));
    }

    [Fact]
    public async Task A_Library_That_Keeps_Some_Drops_The_Oldest_As_New_Ones_Come()
    {
        var kept = new SimResultLibrary(_store) { Keep = 2 };
        var day = new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc);
        foreach (var index in Enumerable.Range(0, 4)) await kept.SaveAsync(FirstVisitor, Sim($"s{index}", day.AddDays(index)));

        Assert.Equal(["s3", "s2"], (await kept.ListAsync(FirstVisitor)).Select(s => s.Id));
        Assert.Null(await kept.GetAsync(FirstVisitor, "s0"));
    }

    [Fact]
    public async Task A_Favorite_Is_Never_Dropped_For_Newer_Sims()
    {
        var kept = new SimResultLibrary(_store) { Keep = 2 };
        var day = new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc);
        await kept.SaveAsync(FirstVisitor, Sim("fav", day) with { Favorite = true });
        foreach (var index in Enumerable.Range(1, 3)) await kept.SaveAsync(FirstVisitor, Sim($"s{index}", day.AddDays(index)));

        Assert.Equal(["s3", "s2", "fav"], (await kept.ListAsync(FirstVisitor)).Select(s => s.Id));
    }

    [Fact]
    public async Task A_Sim_Is_Renamed_Favorited_And_Deleted()
    {
        var sim = Sim("a1", DateTime.UtcNow);
        await _results.SaveAsync(FirstVisitor, sim);

        await _results.UpdateAsync(FirstVisitor, SavedSimSummary.Of(sim) with { Title = "renamed", Favorite = true });
        var read = await _results.GetAsync(FirstVisitor, "a1");
        Assert.Equal("renamed", read?.Title);
        Assert.True(read?.Favorite);

        await _results.UpdateAsync(SecondVisitor, SavedSimSummary.Of(sim) with { Title = "theirs" });
        Assert.Empty(await _results.ListAsync(SecondVisitor));

        await _results.DeleteAsync(SecondVisitor, "a1");
        Assert.NotNull(await _results.GetAsync(FirstVisitor, "a1"));
        await _results.DeleteAsync(FirstVisitor, "a1");
        Assert.Empty(await _results.ListAsync(FirstVisitor));
        Assert.Empty(Directory.GetFiles(Path.Combine(_data, "visitors", FirstVisitor.Id, "results")));
    }

    [Fact]
    public async Task A_Sim_Saved_Before_Summaries_Lists_And_Gets_Its_Summary()
    {
        var sim = Sim("old", new DateTime(2026, 10, 22, 0, 0, 0, DateTimeKind.Utc));
        await _store.WriteAsync(FirstVisitor.Key("results/old.json"), System.Text.Json.JsonSerializer.Serialize(sim, System.Text.Json.JsonSerializerOptions.Web));

        var listed = Assert.Single(await _results.ListAsync(FirstVisitor));
        Assert.Equal(SavedSimSummary.Of(sim), listed);
        Assert.True(File.Exists(Path.Combine(_data, "visitors", FirstVisitor.Id, "results", "old.summary.json")));
    }

    [Fact]
    public async Task A_Visitor_Reads_Only_Their_Own_Sims()
    {
        await _results.SaveAsync(FirstVisitor, Sim("a-sim", DateTime.UtcNow));

        Assert.Empty(await _results.ListAsync(SecondVisitor));
        Assert.Null(await _results.GetAsync(SecondVisitor, "a-sim"));
        Assert.True(File.Exists(Path.Combine(_data, "visitors", FirstVisitor.Id, "results", "a-sim.json")));
    }

    [Fact]
    public async Task The_Data_Folders_Owner_Has_Sims_In_The_Results_Folder()
    {
        await _results.SaveAsync(Visitor.DataFolderOwner, Sim("local", DateTime.UtcNow));

        Assert.True(File.Exists(Path.Combine(_data, "results", "local.json")));
        Assert.Equal(["local"], (await _results.ListAsync(Visitor.DataFolderOwner)).Select(s => s.Id));
    }

    [Fact]
    public async Task No_Results_Folder_Lists_Nothing() => Assert.Empty(await _results.ListAsync(FirstVisitor));

    public void Dispose()
    {
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }
}
