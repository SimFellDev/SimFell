using System.Text;
using System.Text.Json;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class ReplayScriptBuilderTests
{
    private static string Fight(string events) => $$"""
        { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
          "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100, "endTime": 200, "friendlyPlayers": [1] },
          "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Rime" } ], "abilities": [] },
          "events": {{events}} }
        """;

    public static TheoryData<string, string> Refused => new()
    {
        { "null", "has no events" },
        { """[ { "timestamp": 100, "type": "dungeonstart" } ]""", "has no character information (combatantinfo) for player 1" },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_Fight_Without_The_Players_Events_Is_An_Argument_Error(string events, string reason)
    {
        var exception = Assert.Throws<ArgumentException>(() => ReplayReview.Run(Encoding.UTF8.GetBytes(Fight(events)), 1));
        Assert.Contains(reason, exception.Message);
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task The_Engine_Refuses_Its_Review(string events, string reason)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Fight(events)));
        var exception = await Assert.ThrowsAsync<SimEngineException>(() => new LocalSimEngine().ReviewAsync(stream, 1));
        Assert.Contains(reason, exception.Message);
    }

    private const string Combatant = """{ "timestamp": 100, "type": "combatantinfo", "sourceID": 1, "gear": [] }""";

    private readonly record struct LoggedCast(double Timestamp, int AbilityId);

    private readonly record struct ScriptedCast(double Time, int AbilityId);

    private static byte[] Casts(params LoggedCast[] casts) => Encoding.UTF8.GetBytes(Fight(
        "[" + string.Join(", ", casts.Select(c => $$"""{ "timestamp": {{c.Timestamp}}, "type": "cast", "sourceID": 1, "abilityGameID": {{c.AbilityId}} }""").Prepend(Combatant)) + "]"));

    [Fact]
    public void An_Event_Earlier_Than_The_One_Before_It_Is_An_Argument_Error()
    {
        var exception = Assert.Throws<ArgumentException>(() => ReplayScriptBuilder.Build(Casts(new LoggedCast(150, 7), new LoggedCast(120, 7)), 1));
        Assert.Contains("out of time order at timestamp 120", exception.Message);
    }

    [Fact]
    public void An_Event_Equal_To_One_At_Its_Timestamp_Is_Dropped()
    {
        using var script = JsonDocument.Parse(ReplayScriptBuilder.Build(Casts(new LoggedCast(150, 7), new LoggedCast(150, 8), new LoggedCast(150, 7), new LoggedCast(160, 7)), 1));
        var casts = script.RootElement.GetProperty("commands").EnumerateArray()
            .Select(c => new ScriptedCast(c.GetProperty("t").GetDouble(), c.GetProperty("ability_id").GetInt32())).ToList();
        Assert.Equal([new ScriptedCast(0.05, 7), new ScriptedCast(0.05, 8), new ScriptedCast(0.06, 7)], casts);
    }

    [Theory]
    [InlineData(1, 5, 1)]
    [InlineData(1, 6, 1)]
    [InlineData(47, 0, 47)]
    [InlineData(1, 2, null)]
    [InlineData(1, 0, null)]
    [InlineData(82, 0, null)]
    public void A_Replay_Has_The_Difficulty_Of_An_Eternal_Run_Alone(int level, int gameMode, int? difficulty)
    {
        var raw = Encoding.UTF8.GetBytes($$"""
            { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
              "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100, "endTime": 200, "friendlyPlayers": [1] },
              "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Vigour" } ], "abilities": [] },
              "events": [ { "timestamp": 100, "type": "dungeonstart", "level": {{level}}, "affixes": [], "gameMode": {{gameMode}} }, {{Combatant}},
                { "timestamp": 110, "type": "cast", "sourceID": 1, "abilityGameID": 7 } ] }
            """);
        Assert.Equal(difficulty, ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, 1)).Difficulty);
    }

    [Fact]
    public void A_Hit_On_An_Enemy_With_Greeds_Embrace_Has_No_Mitigated_Part()
    {
        var raw = Encoding.UTF8.GetBytes($$"""
            { "report_code": "rf7qpV3tATCx86hN", "report_start_time": 1000,
              "fight": { "id": 6, "name": "Wraithtide Vault", "startTime": 100, "endTime": 200, "friendlyPlayers": [1] },
              "master_data": { "actors": [ { "id": 1, "name": "Frost", "type": "Player", "subType": "Mara" },
                { "id": 27, "name": "Greedspawned Demon", "type": "NPC" } ], "abilities": [] },
              "events": [ {{Combatant}},
                { "timestamp": 110, "type": "applybuff", "sourceID": 27, "targetID": 27, "abilityGameID": 1000649 },
                { "timestamp": 120, "type": "damage", "sourceID": 1, "targetID": 27, "abilityGameID": 7, "amount": 1022, "unmitigatedAmount": 5109, "mitigated": 4087 },
                { "timestamp": 130, "type": "removebuff", "sourceID": 27, "targetID": 27, "abilityGameID": 1000649 },
                { "timestamp": 140, "type": "damage", "sourceID": 1, "targetID": 27, "abilityGameID": 7, "amount": 2488, "unmitigatedAmount": 4570, "mitigated": 2082 } ] }
            """);
        var hits = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, 1)).Observations.Damage;
        Assert.Equal(1022, hits[0].UnblockedAmount);
        Assert.Equal(1022, hits[0].DealtAmount);
        Assert.Equal(4570, hits[1].UnblockedAmount);
    }
}
