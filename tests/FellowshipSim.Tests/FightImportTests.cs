using System.Text;
using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class FightImportTests(ITestOutputHelper output)
{
    private const string TankFight = "PCyzqnLDHxkdfwFB_fight15.raw.json";

    private const string HealerFight = "6MzG2Ffjq1Hb7ZcL_fight7.raw.json";

    private readonly LocalSimEngine _engine = new();

    [Theory]
    [InlineData(TankFight, "Xavian", null)]
    [InlineData(HealerFight, "Sylvie", null)]
    [InlineData(TankFight, "Aeona", "Mara")]
    public async Task A_Tank_Or_Healer_Import_Parses_And_Sims_With_Damage_Taken_Rows_Of_Its_Pattern(string file, string hero, string? noCombatantInfoHero)
    {
        if (Raw(file) is not { } raw) return;
        if (noCombatantInfoHero != null) raw = WithoutCombatantInfo(raw, noCombatantInfoHero);
        var player = FightParty.Read(raw).Members.Single(m => m.Hero == hero);
        var character = new SimcProfile(CharacterReader.FromCombatantInfo(CombatantInfo(raw, player.ActorId), player.Name, hero),
            DefaultActionLists.Read(hero, DefaultActionLists.DefaultName)!);

        var imported = await _engine.ImportFightAsync(raw, player.ActorId, character, new SimSettings(2, 300, DegreeOfParallelism: 2));

        Assert.Null(imported.Problem);
        Assert.True(imported.CurrentPatch);
        string text = imported.Text!;
        output.WriteLine(string.Join('\n', text.Split('\n').Where(l => !SimcProfile.IsActionLine(l.Trim())).Take(60)));
        Assert.Empty(SimProfile.Problems(text));
        var profile = SimProfile.Parse(text);
        Assert.True(profile.Settings.IncomingDamage);
        Assert.NotNull(profile.Settings.Dungeon);
        Assert.Equal(3, profile.Settings.Party!.Count);
        var kinds = profile.Settings.Pattern!.Hits!;
        Assert.NotEmpty(kinds);
        Assert.Equal(PatternReader.FromFight(raw, player.ActorId), kinds);

        var result = await _engine.SimulateAsync(profile.Profile, profile.Settings);
        var rows = result.DamageTaken!;
        foreach (var row in rows) output.WriteLine($"{row.Name}  {row.Creature}  {row.Amount / Math.Max(1, result.DurationSeconds):N1}");
        var names = kinds.Select(k => k.Name).ToHashSet();
        Assert.Contains(rows, r => names.Contains(r.Name));
        Assert.All(rows, r => Assert.Contains(r.Name, names));
    }

    [Fact]
    public async Task The_Member_With_No_Combatantinfo_Imports_As_A_Dps_Hero_With_No_Incoming_Hit_Line()
    {
        if (Raw(TankFight) is not { } fight) return;
        byte[] raw = WithoutCombatantInfo(fight, "Mara");
        var mara = FightParty.Read(raw).Members.Single(m => m.Hero == "Mara");
        Assert.False(mara.HasCombatantInfo);
        var character = new SimcProfile(new CharacterBuild { Hero = "Mara", Name = "Faeyurae", PrimaryStat = 200, Stamina = 500 },
            DefaultActionLists.Read("Mara", DefaultActionLists.DefaultName)!);
        var settings = new SimSettings(2, 300);

        var imported = await _engine.ImportFightAsync(raw, mara.ActorId, character, settings);

        Assert.Null(imported.Problem);
        string text = imported.Text!;
        Assert.DoesNotContain(text.Split('\n'), SimProfile.IsIncomingHitLine);
        Assert.DoesNotContain($"{SimProfile.IncomingDamage}=", text);
        Assert.Empty(SimProfile.Problems(text));
        Assert.Equal(SimProfile.FromFight(character, settings, raw, mara.ActorId).Format(), text);
    }

    [Fact]
    public async Task An_Import_Replaces_The_Profiles_Own_Party_And_Pattern()
    {
        if (Raw(TankFight) is not { } raw) return;
        var xavian = FightParty.Read(raw).Members.Single(m => m.Hero == "Xavian");
        var own = SimProfile.Parse(new SimProfile(new SimcProfile(new CharacterBuild { Hero = "Xavian", Name = "x", PrimaryStat = 200, Stamina = 500 },
            "actions=auto_attack\n"), new SimSettings(2, 300)).Format()
            + "party_member=Gwen,role=healer\nparty_member=Sam,role=dps\nincoming_hit=none\ndamage_scale=1.5\n");

        var imported = await _engine.ImportFightAsync(raw, xavian.ActorId, own.Profile, own.Settings);

        var profile = SimProfile.Parse(imported.Text!);
        Assert.Equal(PartyReader.FromFight(raw, xavian.ActorId), profile.Settings.Party);
        Assert.Equal(PatternReader.FromFight(raw, xavian.ActorId), profile.Settings.Pattern!.Hits);
        Assert.Equal(1.5, profile.Settings.Pattern.Scale);
    }

    [Fact]
    public async Task A_Fight_The_Readers_Cannot_Read_Has_A_Problem()
    {
        var character = new SimcProfile(new CharacterBuild { Hero = "Xavian", Name = "x", PrimaryStat = 200, Stamina = 500 }, "actions=auto_attack\n");
        var settings = new SimSettings(2, 300);
        foreach (string text in new[] { "{}", "[]", "", """{"fight":{"id":7},"master_data":{"actors":[]},"events":[""" })
        {
            var imported = await _engine.ImportFightAsync(Encoding.UTF8.GetBytes(text), 1, character, settings);
            output.WriteLine($"{text}: {imported.Problem}");
            Assert.Null(imported.Text);
            Assert.False(string.IsNullOrEmpty(imported.Problem));
        }
        if (Raw(TankFight) is not { } raw) return;
        var missing = await _engine.ImportFightAsync(raw, 9999, character, settings);
        output.WriteLine(missing.Problem);
        Assert.Null(missing.Text);
        Assert.Contains("9999", missing.Problem);
    }

    [Theory]
    [InlineData(47, 0, "The run has no game mode, as every run from before patch 5.2.0, so its difficulty level 47 is no Eternal level.")]
    [InlineData(51, 5, "The run's difficulty level 51 is no Eternal level.")]
    [InlineData(1, 3, "The run's difficulty level 1 is no Eternal level.")]
    public async Task A_Fight_Of_No_Eternal_Level_Has_A_Problem(int level, int gameMode, string problem)
    {
        var character = new SimcProfile(new CharacterBuild { Hero = "Rime", Name = "x", PrimaryStat = 200, Stamina = 500 }, "actions=frost_bolt\n");
        string text = $$"""
            { "report_code": "a", "report_start_time": 1000,
              "fight": { "id": 7, "name": "Cithrel's Fall", "startTime": 100, "endTime": 400, "friendlyPlayers": [1], "enemyNPCs": [] },
              "master_data": { "actors": [ { "id": 1, "name": "x", "type": "Player", "subType": "Rime" } ], "abilities": [] },
              "events": [ { "timestamp": 100, "type": "dungeonstart", "encounterID": 7, "name": "Cithrel's Fall", "level": {{level}}, "affixes": [], "gameMode": {{gameMode}} } ] }
            """;

        var imported = await _engine.ImportFightAsync(Encoding.UTF8.GetBytes(text), 1, character, new SimSettings(2, 300));

        Assert.Null(imported.Text);
        Assert.Equal(problem, imported.Problem);
    }

    [Fact]
    public async Task A_Players_Slice_Of_A_Fight_Has_A_Problem()
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", TankFight);
        if (!File.Exists(path))
        {
            output.WriteLine($"No {path}.");
            return;
        }
        var character = new SimcProfile(new CharacterBuild { Hero = "Xavian", Name = "x", PrimaryStat = 200, Stamina = 500 }, "actions=auto_attack\n");
        var slices = WholeFightFiles.SlicesOf(path);
        Assert.NotEmpty(slices);
        foreach (string slice in slices)
        {
            byte[] raw = File.ReadAllBytes(slice);
            int player = int.Parse(Path.GetFileName(slice).Split("_p")[1].Split('.')[0]);
            Assert.Equal(4, FightParty.Read(raw).Members.Count);

            var imported = await _engine.ImportFightAsync(raw, player, character, new SimSettings(2, 300));

            Assert.Null(imported.Text);
            Assert.Equal(FightImport.OnePlayersEventsProblem, imported.Problem);
        }

        var rime = new SimcProfile(new CharacterBuild { Hero = "Rime", Name = "r", PrimaryStat = 200, Stamina = 500 }, "actions=frost_bolt\n");
        byte[] first = File.ReadAllBytes(slices[0]);
        int id = int.Parse(Path.GetFileName(slices[0]).Split("_p")[1].Split('.')[0]);
        var dps = await _engine.ImportFightAsync(first, id, rime, new SimSettings(2, 300));
        Assert.Null(dps.Problem);
        Assert.Equal(SimProfile.FromFight(rime, new SimSettings(2, 300), first, id).Format(), dps.Text);
    }

    [Fact]
    public void The_Whole_Fight_Files_Are_Of_An_Earlier_Patch()
    {
        var files = WholeFightFiles.All();
        if (files.Count != 76)
        {
            output.WriteLine($"{files.Count} whole-fight files, not the 76 of the count.");
            return;
        }
        int current = files.Count(path => FightImport.CurrentPatch(File.ReadAllBytes(path)));
        Assert.Equal((0, 76), (current, files.Count - current));
    }

    [Fact]
    public void Each_Whole_Fight_File_Has_The_Partys_Damage_Events()
    {
        var files = WholeFightFiles.All();
        if (files.Count == 0) output.WriteLine("No whole-fight files in data/fights.");
        foreach (string path in files) Assert.True(FightImport.HasThePartysEvents(File.ReadAllBytes(path)), Path.GetFileName(path));
    }

    private byte[]? Raw(string file)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (File.Exists(path)) return File.ReadAllBytes(path);
        output.WriteLine($"No {path}.");
        return null;
    }

    private static byte[] WithoutCombatantInfo(byte[] raw, string hero)
    {
        int actor = FightParty.Read(raw).Members.Single(m => m.Hero == hero).ActorId;
        var cut = new List<(int Start, int End)>();
        RawEvents.ForEach(raw, RawFightHead.Read(raw).EventsStart, (in RawEvent e) =>
        {
            if (e.Type == RawEventType.CombatantInfo && e.SourceId == actor) cut.Add((e.Start, Array.IndexOf(raw, (byte)',', e.Start + e.Length) + 1));
        });
        Assert.NotEmpty(cut);
        var kept = new List<byte>(raw.Length);
        int from = 0;
        foreach (var (start, end) in cut)
        {
            kept.AddRange(raw.AsSpan(from, start - from));
            from = end;
        }
        kept.AddRange(raw.AsSpan(from));
        return [.. kept];
    }

    private static JsonObject CombatantInfo(byte[] raw, int actorId)
    {
        JsonObject? info = null;
        var head = RawFightHead.Read(raw);
        RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
        {
            if (info != null || e.Type != RawEventType.CombatantInfo || e.SourceId != actorId) return;
            info = JsonNode.Parse(raw.AsSpan(e.Start, e.Length))!.AsObject();
        });
        return info ?? throw new ArgumentException($"no combatantinfo of actor {actorId}");
    }
}
