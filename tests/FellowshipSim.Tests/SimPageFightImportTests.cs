using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;
using FellowshipSim.UI.Build;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Services;
using FellowshipSim.UI.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FellowshipSim.Tests;

public sealed class SimPageFightImportTests : IDisposable
{
    private const string Report = "aBcD1234";
    private const int Fight = 3;
    private const int Player = 7;
    private const string Link = "https://www.fellowshiplogs.com/reports/aBcD1234?fight=3&source=7";
    private const string Swing = "incoming_hit=swing,target=tank,school=physical,preset=EnemyPhysicalAutoAttack,amount=200,interval=1.5,phase=boss";
    private const string Party = "party_member=Mender,role=healer,hero=Vigour\nparty_member=Ada\nparty_member=Bo";

    private readonly string _data = Path.Combine(Path.GetTempPath(), $"simfell-fight-import-{Guid.NewGuid():N}");
    private readonly ReplayLibrary _library;
    private readonly LogsSettingsStore _settings;
    private readonly FakeEngine _engine = new();
    private readonly FightLinkImport _import;

    public SimPageFightImportTests()
    {
        _library = new ReplayLibrary(_data);
        var services = new ServiceCollection().AddHttpClient().BuildServiceProvider();
        var http = services.GetRequiredService<IHttpClientFactory>();
        _settings = new LogsSettingsStore(http, new ConfigurationBuilder().Build(), new LogsSignIn(_library, http, services));
        _import = new FightLinkImport(new DiskFightImporter(_library, _settings, _engine));
    }

    public void Dispose() => Directory.Delete(_data, recursive: true);

    private static SimPageState Page(string hero)
    {
        var state = new SimPageState { Threads = 1 };
        state.Editor = new BuildEditor(BuildEditor.NewBuild(hero));
        state.IncomingDamage = true;
        return state;
    }

    private static string ImportedText(SimPageState page)
    {
        var dungeon = DefaultDungeons.Default with { Name = "Cithrel's Fall: 12" };
        var sim = SimProfile.Parse(page.SimProfileText(page.Build, ""));
        return sim.Format().TrimEnd() + "\n" + dungeon.Format().TrimEnd() + "\n" + Party + "\n" + Swing + "\n";
    }

    private void PartyFile(string text = "{\"events\":[]}") =>
        File.WriteAllText(Path.Combine(_library.FightsDirectory, $"{ReplayLibrary.PartyFightId(Report, Fight)}.raw.json"), text);

    private Task<ImportedProfile> ImportAsync(SimPageState page, string link = Link) =>
        _import.ImportAsync(link, new SimcProfile(page.Build, ""), page.FightSettings(page.Iterations, 1, page.FirstSeed));

    [Fact]
    public async Task The_Import_Loads_The_Fights_Dungeon_Party_And_Pattern_And_Keeps_The_Build_And_Tab()
    {
        var page = Page("Vigour");
        page.Tab = SimTab.Modes;
        page.SavedName = "Main";
        _engine.Reply = new ImportedProfile(ImportedText(page), null, true);
        PartyFile();
        var progress = new List<string>();

        var imported = await _import.ImportAsync(Link, new SimcProfile(page.Build, ""), page.FightSettings(page.Iterations, 1, page.FirstSeed),
            new SyncProgress(progress));
        var status = page.UseImportedFight(imported);

        Assert.Equal("{\"events\":[]}", _engine.FightText);
        Assert.Equal(Player, _engine.PlayerId);
        Assert.Equal(page.Build.Hero, _engine.Profile!.Build.Hero);
        Assert.Equal("", _engine.Profile.ActionList);
        Assert.Contains("Using the downloaded fight", progress);

        Assert.Equal(MessageState.None, status);
        Assert.Equal(SimMode.Dungeon, page.Mode);
        Assert.Equal("Cithrels Fall 12", page.Dungeon.Name);
        Assert.Equal(["Mender", "Ada", "Bo"], page.PartyMembers.Select(m => m.Name));
        Assert.Equal(["swing"], page.Pattern.Kinds.Select(k => k.Name));
        Assert.Equal(PatternList.Custom, page.PatternList);
        Assert.Equal(SimTab.Modes, page.Tab);
        Assert.Equal("Main", page.SavedName);
        Assert.Contains(Swing, page.SimProfileText(page.Build, "actions=auto_attack\n").Split('\n').Select(l => l.Trim()));
    }

    [Fact]
    public async Task A_Fight_Of_An_Earlier_Patch_Loads_With_A_Warning()
    {
        var page = Page("Helena");
        _engine.Reply = new ImportedProfile(ImportedText(page), null, false);
        PartyFile();
        var status = page.UseImportedFight(await ImportAsync(page));
        Assert.Equal(MessageKind.Warning, status.Kind);
        Assert.Contains($"before patch {GamePatch.Current.Name}", status.Text);
        Assert.Equal(["swing"], page.Pattern.Kinds.Select(k => k.Name));
    }

    [Fact]
    public async Task A_Problem_Shows_And_Leaves_The_Page()
    {
        var page = Page("Vigour");
        var before = page.SimProfileText(page.Build, "actions=auto_attack\n");
        _engine.Reply = new ImportedProfile(null, "The fight has no player with actor ID 7.", null);
        PartyFile();
        var status = page.UseImportedFight(await ImportAsync(page));
        Assert.Equal(MessageKind.Error, status.Kind);
        Assert.Equal("The fight has no player with actor ID 7.", status.Text);
        Assert.Equal(before, page.SimProfileText(page.Build, "actions=auto_attack\n"));
    }

    [Fact]
    public async Task With_No_Party_File_And_No_Sign_In_The_Import_Asks_For_The_Sign_In()
    {
        var page = Page("Vigour");
        var exception = await Assert.ThrowsAsync<FellowshipLogsException>(() => ImportAsync(page));
        Assert.Equal("Sign in with FellowshipLogs to download fights.", exception.Message);
        Assert.Null(_engine.Profile);
    }

    [Theory]
    [InlineData("https://www.fellowshiplogs.com/reports/aBcD1234?source=7", "The link names no fight")]
    [InlineData("https://www.fellowshiplogs.com/reports/aBcD1234?fight=3", "The link names no player")]
    [InlineData("", "Paste a FellowshipLogs report link or code.")]
    public async Task A_Link_Needs_A_Fight_And_A_Player(string link, string problem)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => ImportAsync(Page("Vigour"), link));
        Assert.StartsWith(problem, exception.Message);
    }

    private sealed class SyncProgress(List<string> lines) : IProgress<string>
    {
        public void Report(string value) => lines.Add(value);
    }

    private sealed class FakeEngine : ISimEngine
    {
        private readonly LocalSimEngine _local = new();

        public ImportedProfile Reply { get; set; } = new(null, "No reply.", null);

        public string? FightText { get; private set; }

        public int? PlayerId { get; private set; }

        public SimcProfile? Profile { get; private set; }

        public async Task<ImportedProfile> ImportFightAsync(Stream wholeFight, int playerId, SimcProfile profile, SimSettings settings, CancellationToken ct = default)
        {
            FightText = await new StreamReader(wholeFight).ReadToEndAsync(ct);
            (PlayerId, Profile) = (playerId, profile);
            return Reply;
        }

        public Task<IReadOnlyList<string>> GetHeroesAsync(CancellationToken ct = default) => _local.GetHeroesAsync(ct);
        public Task<AplVocabulary?> GetVocabularyAsync(string hero, CancellationToken ct = default) => _local.GetVocabularyAsync(hero, ct);
        public Task<AplExpressionCheck?> CheckExpressionAsync(string hero, string text, CancellationToken ct = default) => _local.CheckExpressionAsync(hero, text, ct);
        public Task<AplExpressionCheck?> CheckActionListAsync(string hero, string text, CancellationToken ct = default) => _local.CheckActionListAsync(hero, text, ct);
        public Task<AplDocumentActions> ParseActionListAsync(string text, CancellationToken ct = default) => _local.ParseActionListAsync(text, ct);
        public Task<AplDocumentText> WriteActionListAsync(IReadOnlyList<AplDocumentAction> actions, CancellationToken ct = default) => _local.WriteActionListAsync(actions, ct);
        public Task<ReviewArtifacts> ReviewAsync(Stream rawFight, int playerId, IProgress<string>? progress = null, CancellationToken ct = default) => _local.ReviewAsync(rawFight, playerId, progress, ct);
        public Task<SimResult> SimulateAsync(SimcProfile profile, SimSettings settings, IProgress<SimProgress>? progress = null, CancellationToken ct = default) => _local.SimulateAsync(profile, settings, progress, ct);
        public Task<RankResult> RankAsync(RankRequest request, IProgress<RankProgress>? progress = null, CancellationToken ct = default) => _local.RankAsync(request, progress, ct);
        public Task<AplFightTrace> TraceFightAsync(SimcProfile profile, SimSettings settings, CancellationToken ct = default) => _local.TraceFightAsync(profile, settings, ct);
    }
}
