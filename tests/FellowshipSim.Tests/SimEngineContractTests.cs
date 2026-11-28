using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// <see cref="ISimEngine"/> through <see cref="LocalSimEngine"/>: each result reads back from its JSON unchanged, so an
/// engine server can send it, and a refused request throws <see cref="SimEngineException"/>.
/// </summary>
public class SimEngineContractTests
{
    private const string Profile = """
        rime="sww"
        primary_stat=300
        crit=30%
        haste=24%
        expertise=0%
        spirit=0%
        talents=avalanche/coalescing_frost/cold_shower/chilling_finesse/cascading_blitz/bursting_swallows/soulfrost_torrent/supreme_torrent/wisdom_of_the_north
        weapon=ashas_chronoshift_spire

        actions+=/chronoshift,if=cooldown.ice_blitz.remains>10
        actions+=/ice_blitz
        actions+=/winters_blessing,if=buff.ice_blitz.up|cooldown.ice_blitz.remains>20
        actions+=/bursting_ice,target_if=min:debuff.bursting_ice.remains,if=debuff.bursting_ice.remains<2
        actions+=/freezing_torrent
        actions+=/frost_bolt
        """;

    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;
    private readonly LocalSimEngine _engine = new();

    [Fact]
    public async Task Heroes_Include_Rime()
    {
        Assert.Contains("Rime", await _engine.GetHeroesAsync());
    }

    [Fact]
    public async Task A_Vocabulary_Reads_Back_From_Its_Json()
    {
        var vocabulary = (await _engine.GetVocabularyAsync("Rime"))!;
        Assert.NotEmpty(vocabulary.BuildNames[PropertyExpression.TalentScope]);
        AssertRoundTrip(vocabulary);
        Assert.Null(await _engine.GetVocabularyAsync("Nobody"));
    }

    [Fact]
    public async Task A_Vocabularys_Party_Member_Targets_Read_Back_From_Its_Json()
    {
        var vocabulary = (await _engine.GetVocabularyAsync("Xavian"))!;
        AssertRoundTrip(vocabulary);
        var read = JsonSerializer.Deserialize<AplVocabulary>(JsonSerializer.Serialize(vocabulary, Web), Web)!;
        Assert.Equal(Core.Domain.AbilityTargetKind.LivingMember, read.MemberTargets["brilliant_flare"]);
    }

    [Fact]
    public async Task An_Expression_Check_Reads_Back_From_Its_Json()
    {
        var check = (await _engine.CheckExpressionAsync("Rime", "buff.ice_blitz.up&cooldown.ice_blitz.remains>10|-!worb+100*(spirit>=15|talent.x)<=gcd.max<1"))!;
        Assert.NotNull(check.Condition);
        AssertRoundTrip(check);
        Assert.Null(await _engine.CheckExpressionAsync("Nobody", "1"));
    }

    [Fact]
    public async Task An_Action_List_Check_Reads_Back_From_Its_Json()
    {
        var check = (await _engine.CheckActionListAsync("Rime", "# opener\nactions+=/frost_bolt,if=buff.ice_blitz.up\nactions+=/nothing,if=("))!;
        Assert.Contains(check.Tokens, t => t.Kind == AplTokenKind.Comment);
        Assert.NotNull(check.Error);
        AssertRoundTrip(check);
        Assert.Null(await _engine.CheckActionListAsync("Nobody", "actions+=/frost_bolt"));
    }

    [Fact]
    public async Task Parsed_Actions_And_Written_Text_Read_Back_From_Their_Json()
    {
        var actions = await _engine.ParseActionListAsync(SimcProfile.Parse(Profile).ActionList);
        AssertRoundTrip(actions);
        var text = await _engine.WriteActionListAsync(actions.Actions);
        Assert.NotNull(text.Text);
        AssertRoundTrip(text);
    }

    [Fact]
    public async Task Text_Outside_The_Grammar_Is_Refused()
    {
        await Assert.ThrowsAsync<SimEngineException>(() => _engine.ParseActionListAsync("actions+=/frost_bolt,if=(("));
    }

    [Fact]
    public async Task A_Sim_Request_From_Json_Has_The_Result_Of_The_Request()
    {
        // One thread: with several, the threads' totals merge in the order the threads finish, and the mean and standard
        // deviation differ in their last digits from run to run.
        var request = new SimRequest(SimcProfile.Parse(Profile), new SimSettings(Iterations: 20, DurationSeconds: 60, TargetCount: 2, DegreeOfParallelism: 1));
        var sent = JsonSerializer.Deserialize<SimRequest>(JsonSerializer.Serialize(request, Web), Web)!;
        var progress = new Collected();

        var result = await _engine.SimulateAsync(request.Profile, request.Settings);
        var fromJson = await _engine.SimulateAsync(sent.Profile, sent.Settings, progress);

        Assert.Equal(JsonSerializer.Serialize(result, Web), JsonSerializer.Serialize(fromJson, Web));
        Assert.Equal(20, result.Iterations);
        Assert.Equal(new SimProgress(20, 20), progress.Reports[^1]);
        AssertRoundTrip(result);
        AssertRoundTrip(new SimStreamLine(Progress: progress.Reports[0]), SimStreamLine.Json);
        AssertRoundTrip(new SimStreamLine(Result: result), SimStreamLine.Json);
    }

    [Fact]
    public async Task A_Sim_With_No_Incoming_Hit_Has_No_Damage_Taken_Healing_Or_Deaths()
    {
        var result = await _engine.SimulateAsync(SimcProfile.Parse(Profile), new SimSettings(Iterations: 5, DurationSeconds: 30, DegreeOfParallelism: 1));
        AssertNewMembersNull(result);
    }

    [Fact]
    public void A_Result_With_Damage_Taken_Healing_And_Deaths_Reads_Back_From_Its_Json()
    {
        var options = new FightOptions { Party = [new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700)] };
        var result = SimResult.From(IncomingFights.Simulator(IncomingFights.Rolled, scripted: false)
            .Run(SimTime.FromSeconds(60), 4, degreeOfParallelism: 1, fight: options, rollTypicalFight: true));

        Assert.NotNull(result.MeanDtps);
        Assert.NotNull(result.MeanUnmitigatedDtps);
        Assert.NotNull(result.MeanHps);
        Assert.NotNull(result.MeanRawHps);
        Assert.NotNull(result.OverhealShare);
        Assert.NotEmpty(result.DamageTaken!);
        Assert.NotEmpty(result.Healing!);
        Assert.NotEmpty(result.Deaths!.ByAbility);
        Assert.NotEmpty(result.PartyDeaths!.Members);
        Assert.NotEmpty(result.PartyDamageTaken!.ByMember);
        Assert.NotNull(result.MeanPartyDtps);
        Assert.NotEmpty(result.HealthTimeline!.Mean);
        Assert.NotEmpty(result.HitsTaken!);
        Assert.NotEmpty(result.Heals!);
        Assert.NotEmpty(result.DeathEvents!);
        AssertRoundTrip(result);
        AssertRoundTrip(result, SimChunks.Json);
        AssertRoundTrip(new SimStreamLine(Result: result), SimStreamLine.Json);
    }

    [Fact]
    public void A_Saved_Result_Of_Main_Opens_With_Each_New_Member_Null()
    {
        // A result of the CLI at main's commit bb7f56de.
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "main_sim_result.json"));
        var result = JsonSerializer.Deserialize<SimResult>(json, Web)!;

        Assert.Equal(2, result.Iterations);
        Assert.True(result.MeanDps > 0);
        AssertNewMembersNull(result);
    }

    private static void AssertNewMembersNull(SimResult result)
    {
        Assert.Null(result.MeanDtps);
        Assert.Null(result.MeanUnmitigatedDtps);
        Assert.Null(result.MeanHps);
        Assert.Null(result.MeanRawHps);
        Assert.Null(result.OverhealShare);
        Assert.Null(result.DamageTaken);
        Assert.Null(result.Healing);
        Assert.Null(result.Deaths);
        Assert.Null(result.PartyDeaths);
        Assert.Null(result.PartyDamageTaken);
        Assert.Null(result.MeanPartyDtps);
        Assert.Null(result.HealthTimeline);
        Assert.Null(result.HitsTaken);
        Assert.Null(result.Heals);
        Assert.Null(result.DeathEvents);
        Assert.Null(result.MeanExternalHealingRequired);
        Assert.Null(result.MeanExternalHealingRequiredShare);
        Assert.Null(result.ExternalHealingRequiredStandardDeviation);
        Assert.Null(result.ExternalHealingRequiredShareStandardDeviation);
        Assert.Null(result.ExternalHealingTimeline);
        Assert.Null(result.ExternalHealingInterval);
    }

    [Fact]
    public async Task A_Tanks_Result_With_External_Healing_Round_Trips_Through_Json()
    {
        var character = new SimcProfile(new CharacterBuild { Hero = "Helena", Name = "h", PrimaryStat = 200, Stamina = 500 },
            DefaultActionLists.Read("Helena", DefaultActionLists.Names("Helena")[0])!);
        var profile = SimProfile.Parse(new SimProfile(character, new SimSettings(5, 60, DegreeOfParallelism: 1)).Format()
            + "incoming_damage=true\nexternal_healing_interval=2\n");
        var request = new SimRequest(profile.Profile, profile.Settings);
        var sent = JsonSerializer.Deserialize<SimRequest>(JsonSerializer.Serialize(request, Web), Web)!;

        Assert.Equal(2, sent.Settings.ExternalHealingInterval);
        var result = await _engine.SimulateAsync(sent.Profile, sent.Settings);
        Assert.NotNull(result.MeanExternalHealingRequired);
        Assert.NotNull(result.MeanExternalHealingRequiredShare);
        Assert.NotNull(result.ExternalHealingRequiredStandardDeviation);
        Assert.NotNull(result.ExternalHealingRequiredShareStandardDeviation);
        Assert.NotEmpty(result.ExternalHealingTimeline!);
        Assert.Equal(2, result.ExternalHealingInterval);
        Assert.Equal(JsonSerializer.Serialize(result, Web), JsonSerializer.Serialize(await _engine.SimulateAsync(request.Profile, request.Settings), Web));
        AssertRoundTrip(result);
        AssertRoundTrip(result, SimChunks.Json);
        AssertRoundTrip(new SimStreamLine(Result: result), SimStreamLine.Json);
    }

    [Fact]
    public async Task A_Dungeon_Sim_Request_From_Json_Has_The_Result_Of_The_Request()
    {
        var settings = new SimSettings(Iterations: 10, DurationSeconds: DefaultDungeons.Default.TimeLimitSeconds, DegreeOfParallelism: 1,
            Dungeon: DefaultDungeons.Default);
        var sent = JsonSerializer.Deserialize<SimSettings>(JsonSerializer.Serialize(settings, Web), Web)!;

        Assert.Equal(settings.Dungeon!.Format(), sent.Dungeon!.Format());
        // A dungeon's affixes round-trip through JSON.
        var affixed = settings with { Dungeon = settings.Dungeon with { Affixes = ["anomalous_orbs", "storm_shield"] } };
        Assert.Equal(["anomalous_orbs", "storm_shield"],
            JsonSerializer.Deserialize<SimSettings>(JsonSerializer.Serialize(affixed, Web), Web)!.Dungeon!.Affixes);
        var result = await _engine.SimulateAsync(SimcProfile.Parse(Profile), settings);
        Assert.Equal(JsonSerializer.Serialize(result, Web), JsonSerializer.Serialize(await _engine.SimulateAsync(SimcProfile.Parse(Profile), sent), Web));
        Assert.True(result.BossDps > 0);
        Assert.True(result.PartyDps > result.MeanDps);
        Assert.InRange(result.GroupDamageShare!.Value, 0.0001, 1.0);
        Assert.NotNull(result.Timeline!.PartyDps);
        AssertRoundTrip(result);
    }

    [Fact]
    public async Task A_Profile_With_Three_Party_Member_Lines_Round_Trips_Through_Json()
    {
        const string party = "party_member=Gwen,role=tank,hero=Helena,stamina=1200,armor=900\nparty_member=Sam,role=healer\nparty_member=Ada,hero=Rime,armor=0\n";
        var profile = SimProfile.Parse(new SimProfile(SimcProfile.Parse(Profile), new SimSettings(5, 60, DegreeOfParallelism: 1)).Format() + party);
        var request = new SimRequest(profile.Profile, profile.Settings);

        var sent = JsonSerializer.Deserialize<SimRequest>(JsonSerializer.Serialize(request, Web), Web)!;

        Assert.Equal(3, sent.Settings.Party!.Count);
        Assert.Equal(profile.Settings.Party, sent.Settings.Party);
        Assert.Equal(new SimProfile(sent.Profile, sent.Settings).Format(), profile.Format());
        var result = await _engine.SimulateAsync(request.Profile, request.Settings);
        Assert.Equal(JsonSerializer.Serialize(result, Web), JsonSerializer.Serialize(await _engine.SimulateAsync(sent.Profile, sent.Settings), Web));
    }

    [Fact]
    public void A_Tank_Members_Damage_Taken_Key_Round_Trips_Through_Json()
    {
        const string party = "party_member=Gwen,role=tank,hero=Helena,damage_taken=0.05/0.125/0.3\n";
        var profile = SimProfile.Parse(new SimProfile(SimcProfile.Parse(Profile), new SimSettings(5, 60, DegreeOfParallelism: 1)).Format() + party);
        var request = new SimRequest(profile.Profile, profile.Settings);

        var sent = JsonSerializer.Deserialize<SimRequest>(JsonSerializer.Serialize(request, Web), Web)!;

        Assert.Equal(new Core.Domain.DamageTakenShares(0.05, 0.125, 0.3), sent.Settings.Party!.Single().DamageTaken);
        Assert.Equal(new SimProfile(sent.Profile, sent.Settings).Format(), profile.Format());
        var options = sent.Settings.FightFor(sent.Profile);
        var read = JsonSerializer.Deserialize<FightOptions>(JsonSerializer.Serialize(options, Web), Web)!;
        Assert.Equal(options.Party, read.Party);
        Assert.Equal(new Core.Domain.DamageTakenShares(0.05, 0.125, 0.3), read.Party.Single().DamageTaken);
    }

    [Fact]
    public async Task A_Tank_Profile_With_Incoming_Damage_Round_Trips_Through_Json()
    {
        var character = new SimcProfile(new CharacterBuild { Hero = "Xavian", Name = "x", PrimaryStat = 200, Stamina = 500 },
            DefaultActionLists.Read("Xavian", DefaultActionLists.Names("Xavian")[0])!);
        var profile = SimProfile.Parse(new SimProfile(character, new SimSettings(5, 60, DegreeOfParallelism: 1)).Format() + "incoming_damage=true\n");
        var request = new SimRequest(profile.Profile, profile.Settings);

        var sent = JsonSerializer.Deserialize<SimRequest>(JsonSerializer.Serialize(request, Web), Web)!;

        Assert.True(sent.Settings.IncomingDamage);
        Assert.Equal(new SimProfile(sent.Profile, sent.Settings).Format(), profile.Format());
        var result = await _engine.SimulateAsync(request.Profile, request.Settings);
        Assert.Equal(JsonSerializer.Serialize(result, Web), JsonSerializer.Serialize(await _engine.SimulateAsync(sent.Profile, sent.Settings), Web));
    }

    [Fact]
    public async Task A_Tank_Profile_With_A_Damage_Pattern_Round_Trips_Through_Json()
    {
        var character = new SimcProfile(new CharacterBuild { Hero = "Helena", Name = "h", PrimaryStat = 200, Stamina = 500 },
            DefaultActionLists.Read("Helena", DefaultActionLists.Names("Helena")[0])!);
        var profile = SimProfile.Parse(new SimProfile(character, new SimSettings(5, 60, DegreeOfParallelism: 1)).Format()
            + "incoming_damage=true\ndeaths=false\nenemy_difficulty=35\ndamage_spread=0.1\ndamage_scale=1.5\n"
            + "incoming_hit=swing,target=tank,school=physical,preset=EnemyPhysicalAutoAttack,amount=150,interval=1.5,spread=1.2,interval_sigma=1.4\n"
            + "incoming_hit=rot,target=random,count=2,school=magic,preset=EnemyMagicalOT,amount=40,interval=8,first=2,burst=2,burst_gap=0.5,period=1,duration=4,phase=boss,spread=0,interval_spread=0.1\n");
        var request = new SimRequest(profile.Profile, profile.Settings);

        var sent = JsonSerializer.Deserialize<SimRequest>(JsonSerializer.Serialize(request, Web), Web)!;

        Assert.Equal(35, sent.Settings.EnemyDifficulty);
        Assert.Equal(profile.Settings.Pattern, sent.Settings.Pattern);
        Assert.Equal(150, sent.Settings.Pattern!.Hits![0].Amount);
        Assert.Equal(1.4, sent.Settings.Pattern.Hits[0].IntervalSigma);
        Assert.Equal(IncomingHitPhase.Boss, sent.Settings.Pattern.Hits[1].Phase);
        Assert.Equal(new SimProfile(sent.Profile, sent.Settings).Format(), profile.Format());
        var options = sent.Settings.FightFor(sent.Profile);
        Assert.Equal(options.Pattern, JsonSerializer.Deserialize<FightOptions>(JsonSerializer.Serialize(options, Web), Web)!.Pattern);
        var result = await _engine.SimulateAsync(request.Profile, request.Settings);
        Assert.Contains(result.DamageTaken!, r => r.Name == "swing" && r.Creature == "Training Dummy 1");
        Assert.Equal(JsonSerializer.Serialize(result, Web), JsonSerializer.Serialize(await _engine.SimulateAsync(sent.Profile, sent.Settings), Web));
    }

    [Fact]
    public async Task An_Imported_Profile_Reads_Back_From_Its_Json()
    {
        var character = SimcProfile.Parse(Profile);
        var settings = new SimSettings(5, 60);
        var request = new SimRequest(character, settings);
        var sent = JsonSerializer.Deserialize<SimRequest>(JsonSerializer.Serialize(request, Web), Web)!;

        // A fight the readers cannot read: its problem, with no text and no patch.
        using var empty = new MemoryStream("{}"u8.ToArray());
        var problem = await _engine.ImportFightAsync(empty, 1, sent.Profile, sent.Settings);
        Assert.Equal((null, false, null), (problem.Text, string.IsNullOrEmpty(problem.Problem), problem.CurrentPatch));
        AssertRoundTrip(problem);
        AssertRoundTrip(problem, SimChunks.Json);
        AssertRoundTrip(new ImportedProfile(new SimProfile(character, settings).Format(), null, true));
        AssertRoundTrip(new ImportedProfile(new SimProfile(character, settings).Format(), null, true), SimChunks.Json);

        // A whole-fight file: the stream's import is the bytes'.
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "1cAfr4DvZKzMqV76_fight10.raw.json");
        if (!File.Exists(path)) return;
        await using var fight = File.OpenRead(path);
        var imported = await _engine.ImportFightAsync(fight, 107, sent.Profile, sent.Settings);
        Assert.NotNull(imported.Text);
        Assert.Equal(imported, await _engine.ImportFightAsync(await File.ReadAllBytesAsync(path), 107, character, settings));
        AssertRoundTrip(imported);
    }

    [Fact]
    public async Task A_Dungeon_With_A_Pull_Of_No_Hit_Points_Is_Refused()
    {
        var dungeon = new DungeonProfile("Broken", 600, [new DungeonPull("1", [new EnemyGroup(1, "Boss", HitPoints: 0, Boss: true)], 30)]);
        await Assert.ThrowsAsync<SimEngineException>(() => _engine.SimulateAsync(SimcProfile.Parse(Profile), new SimSettings(1, 10, Dungeon: dungeon)));
    }

    [Fact]
    public async Task An_Action_List_Naming_No_Ability_Of_The_Hero_Is_Refused()
    {
        var profile = SimcProfile.Parse(Profile) with { ActionList = "actions+=/not_an_ability\n" };
        await Assert.ThrowsAsync<SimEngineException>(() => _engine.SimulateAsync(profile, new SimSettings(1, 10)));
        await Assert.ThrowsAsync<SimEngineException>(() => _engine.TraceFightAsync(profile, new SimSettings(1, 10)));
    }

    [Fact]
    public async Task A_Sims_Typical_Fight_Is_Traced_Again_From_Its_Seed()
    {
        var profile = SimcProfile.Parse(Profile);
        var settings = new SimSettings(Iterations: 40, DurationSeconds: 90, TargetCount: 8, DegreeOfParallelism: 2, LengthVariance: 0.2);
        var result = await _engine.SimulateAsync(profile, settings);
        int typical = result.TypicalFight!.Value;

        var trace = await _engine.TraceFightAsync(profile, settings with { Iterations = 1, FirstSeed = settings.FirstSeed + typical });
        Assert.Equal(result.Casts, trace.Casts);
    }

    [Fact]
    public async Task A_Traced_Fight_Reads_Back_From_Its_Json()
    {
        var trace = await _engine.TraceFightAsync(SimcProfile.Parse(Profile), new SimSettings(Iterations: 1, DurationSeconds: 30, TargetCount: 2));
        Assert.NotEmpty(trace.Decisions);
        AssertRoundTrip(trace, SimChunks.Json);
    }

    [Fact]
    public async Task A_Traced_Fight_With_A_Target_Switch_Reads_Back_From_Its_Json()
    {
        // Gunde on a pull whose boss enters combat 5 s after its trash.
        var build = JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "gunde_character.json")))!;
        var dungeon = new DungeonProfile("Test", 600, [new DungeonPull("1",
            [new EnemyGroup(1, "Trash Mob", HitPoints: 10_000, DiesSeconds: 20), new EnemyGroup(1, "Boss", HitPoints: 60_000, Boss: true, FirstSeenSeconds: 5)],
            30, Final: true)]);
        var profile = new SimcProfile(build, "actions=switch_target,target_if=target.is_boss\nactions+=/attack\n");

        var trace = await _engine.TraceFightAsync(profile, new SimSettings(Iterations: 1, DurationSeconds: dungeon.TimeLimitSeconds, Dungeon: dungeon));
        Assert.Contains(trace.Decisions.SelectMany(d => d.Steps), s => s.Outcome == AplStepOutcome.TargetSwitched && s.Target == "Boss");
        Assert.Contains(trace.Decisions.SelectMany(d => d.Steps), s => s.Outcome == AplStepOutcome.TargetKept);
        AssertRoundTrip(trace, SimChunks.Json);
        var read = JsonSerializer.Deserialize<AplFightTrace>(JsonSerializer.Serialize(trace, SimChunks.Json), SimChunks.Json)!;
        Assert.Equal(trace.Decisions.SelectMany(d => d.Steps).Select(s => (s.Outcome, s.Target)), read.Decisions.SelectMany(d => d.Steps).Select(s => (s.Outcome, s.Target)));
    }

    [Fact]
    public async Task A_Cancelled_Sim_Throws_OperationCanceledException()
    {
        using var cancel = new CancellationTokenSource();
        var progress = new Collected(cancel.Cancel);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _engine.SimulateAsync(SimcProfile.Parse(Profile), new SimSettings(100_000, 60, DegreeOfParallelism: 2), progress, cancel.Token));
    }

    private static void AssertRoundTrip<T>(T value, JsonSerializerOptions? options = null)
    {
        options ??= Web;
        string json = JsonSerializer.Serialize(value, options);
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<T>(json, options), options));
    }

    private sealed class Collected(Action? onReport = null) : IProgress<SimProgress>
    {
        public List<SimProgress> Reports { get; } = [];

        public void Report(SimProgress value)
        {
            lock (Reports) Reports.Add(value);
            onReport?.Invoke();
        }
    }
}
