using System.Text;
using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// <see cref="ISimEngine.ImportFightAsync"/> through <see cref="LocalSimEngine"/> over whole-fight files of data/fights of the
/// patch the engine models: a tank's and a healer's import has the fight's dungeon, party and <c>incoming_hit</c> lines with
/// <c>incoming_damage=true</c>, parses with no problem and sims with damage taken rows of the pattern's kinds; a DPS hero's
/// import is <see cref="SimProfile.FromFight"/>'s. Without the files the tests over them do nothing.
/// </summary>
public class FightImportTests(ITestOutputHelper output)
{
    /// <summary>A Xavian tank's fight (Xurath, Fist of the Warden).</summary>
    private const string TankFight = "1cAfr4DvZKzMqV76_fight10.raw.json";

    /// <summary>A Sylvie healer's fight.</summary>
    private const string HealerFight = "HrNZ6wQfFKGxybDR_fight1.raw.json";

    /// <summary>The fight of Faeyurae the Mara (actor 1), the party member with no <c>combatantinfo</c>, and an Aeona healer.</summary>
    private const string NoCombatantInfoFight = "2FWA9pVC1MjLKTzv_fight3.raw.json";

    private readonly LocalSimEngine _engine = new();

    [Theory]
    [InlineData(TankFight, "Xavian")]
    [InlineData(HealerFight, "Sylvie")]
    [InlineData(NoCombatantInfoFight, "Aeona")]
    public async Task A_Tank_Or_Healer_Import_Parses_And_Sims_With_Damage_Taken_Rows_Of_Its_Pattern(string file, string hero)
    {
        if (Raw(file) is not { } raw) return;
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
        // Faeyurae the Mara, actor 1: no combatantinfo, so a character of the profile's own.
        if (Raw(NoCombatantInfoFight) is not { } raw) return;
        var character = new SimcProfile(new CharacterBuild { Hero = "Mara", Name = "Faeyurae", PrimaryStat = 200, Stamina = 500 },
            DefaultActionLists.Read("Mara", DefaultActionLists.DefaultName)!);
        var settings = new SimSettings(2, 300);

        var imported = await _engine.ImportFightAsync(raw, 1, character, settings);

        Assert.Null(imported.Problem);
        string text = imported.Text!;
        Assert.DoesNotContain(text.Split('\n'), SimProfile.IsIncomingHitLine);
        Assert.DoesNotContain($"{SimProfile.IncomingDamage}=", text);
        Assert.Empty(SimProfile.Problems(text));
        Assert.Equal(SimProfile.FromFight(character, settings, raw, 1).Format(), text);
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
        // The pattern's settings stay the profile's.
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

    [Fact]
    public async Task A_Players_Slice_Of_A_Fight_Has_A_Problem()
    {
        // The slice's FightParty has the four players of their combatantinfo, and its damage events are the player's alone.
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

        // A DPS hero's import of a slice is SimProfile.FromFight's: its dungeon and party, and no pattern.
        var rime = new SimcProfile(new CharacterBuild { Hero = "Rime", Name = "r", PrimaryStat = 200, Stamina = 500 }, "actions=frost_bolt\n");
        byte[] first = File.ReadAllBytes(slices[0]);
        int id = int.Parse(Path.GetFileName(slices[0]).Split("_p")[1].Split('.')[0]);
        var dps = await _engine.ImportFightAsync(first, id, rime, new SimSettings(2, 300));
        Assert.Null(dps.Problem);
        Assert.Equal(SimProfile.FromFight(rime, new SimSettings(2, 300), first, id).Format(), dps.Text);
    }

    [Fact]
    public void The_Whole_Fight_Files_Of_The_Patch_Are_The_Readers_41()
    {
        // pattern-model: 41 whole-fight files of 0.5.1.0 and 35 of earlier days, by GamePatch.Current.Covers of the report's start.
        var files = WholeFightFiles.All();
        if (files.Count != 76)
        {
            output.WriteLine($"{files.Count} whole-fight files, not the 76 of the count.");
            return;
        }
        int current = files.Count(path => FightImport.CurrentPatch(File.ReadAllBytes(path)));
        Assert.Equal((41, 35), (current, files.Count - current));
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
