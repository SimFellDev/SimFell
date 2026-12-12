using System.Text;
using System.Text.Json;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class LogTypeReadingTests
{
    private static ReplayScript Read(string json) => ReplayScript.FromJson(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void Each_Log_Aura_Type_Reads_As_Its_Member()
    {
        var script = Read("""
            {"schema":"fellowship-replay/2","observations":{"auras":[
              {"t":1,"type":"applybuff"},{"t":2,"type":"applybuffstack"},{"t":3,"type":"applydebuff"},{"t":4,"type":"applydebuffstack"},
              {"t":5,"type":"refreshbuff"},{"t":6,"type":"refreshdebuff"},{"t":7,"type":"removebuff"},{"t":8,"type":"removebuffstack"},
              {"t":9,"type":"removedebuff"},{"t":10,"type":"removedebuffstack"}]}}
            """);
        Assert.Equal(
            [LogAuraType.ApplyBuff, LogAuraType.ApplyBuffStack, LogAuraType.ApplyDebuff, LogAuraType.ApplyDebuffStack, LogAuraType.RefreshBuff,
             LogAuraType.RefreshDebuff, LogAuraType.RemoveBuff, LogAuraType.RemoveBuffStack, LogAuraType.RemoveDebuff, LogAuraType.RemoveDebuffStack],
            script.Observations.Auras.Select(a => a.Type));
    }

    [Fact]
    public void An_Unknown_Null_Or_Absent_Aura_Type_Reads_As_Other()
    {
        var script = Read("""
            {"schema":"fellowship-replay/2",
             "commands":[{"t":1,"kind":"external_aura","type":"applybuffpartial"},{"t":2,"kind":"external_aura","type":null},{"t":3,"kind":"cast"},
                         {"t":4,"kind":"external_aura","type":"ApplyBuff"},{"t":5,"kind":"external_aura","type":"removebuff"}],
             "observations":{"auras":[{"t":1,"type":"applybuffpartial"},{"t":2,"type":null},{"t":3}],
                             "absorbs":[{"t":1,"type":"applybuffpartial"},{"t":2,"type":null},{"t":3},{"t":4,"type":"applybuff"}]}}
            """);
        Assert.Equal([LogAuraType.Other, LogAuraType.Other, LogAuraType.Other, LogAuraType.Other, LogAuraType.RemoveBuff],
            script.Commands.Select(c => c.AuraEventType));
        Assert.All(script.Observations.Auras, a => Assert.Equal(LogAuraType.Other, a.Type));
        Assert.All(script.Observations.Auras, a => Assert.False(a.IsGain || a.IsLoss));
        Assert.Equal([LogAuraType.Other, LogAuraType.Other, LogAuraType.Other, LogAuraType.ApplyBuff], script.Observations.Absorbs.Select(a => a.Type));
        Assert.Equal([false, false, false, true], script.Observations.Absorbs.Select(a => a.IsApplication));
    }

    [Fact]
    public void An_External_Aura_Command_Prints_The_Log_Text_Of_A_Known_Type_And_No_Text_For_Another()
    {
        var script = Read("""
            {"schema":"fellowship-replay/2","commands":[{"t":1.5,"kind":"external_aura","type":"applydebuffstack","ability_name":"Rend"},
              {"t":2.5,"kind":"external_aura","type":"applybuffpartial","ability_name":"Rend"}]}
            """);
        Assert.Equal(["1.500 applydebuffstack Rend ( -> )", "2.500  Rend ( -> )"], script.Commands.Select(c => c.ToString()));
    }

    [Fact]
    public void A_Resource_Snapshot_Reads_Its_Event_And_An_Unknown_Event_As_Other()
    {
        var script = Read("""
            {"schema":"fellowship-replay/2","observations":{"resources":[
              {"t":1,"event":"damage"},{"t":2,"event":"heal"},{"t":3,"event":"begincast"},{"t":4,"event":"cast"},{"t":5,"event":"beginchannel"},
              {"t":6,"event":"endchannel"},{"t":7,"event":"absorbed"},{"t":8,"event":null},{"t":9}]}}
            """);
        Assert.Equal(
            [LogEventType.Damage, LogEventType.Heal, LogEventType.BeginCast, LogEventType.Cast, LogEventType.BeginChannel, LogEventType.EndChannel,
             LogEventType.Other, LogEventType.Other, LogEventType.Other],
            script.Observations.Resources.Select(r => r.Event));
    }

    [Fact]
    public void Each_Command_Kind_Reads_From_The_Log_Text_The_Builder_Writes()
    {
        var kinds = Enum.GetValues<CommandKind>().Where(k => k != CommandKind.Other).ToList();
        var commands = string.Join(",", kinds.Select(k => $$"""{"t":1,"kind":"{{k.LogText()}}"}"""));
        var script = Read($$"""{"schema":"fellowship-replay/2","commands":[{{commands}}]}""");
        Assert.Equal(16, kinds.Select(k => k.LogText()).Distinct().Count());
        Assert.Equal(kinds, script.Commands.Select(c => c.Kind));
        Assert.Equal("member_death", CommandKind.MemberDeath.LogText());
        Assert.Equal("member_revive", CommandKind.MemberRevive.LogText());
    }

    [Fact]
    public void Each_Enemy_Removal_Reason_Reads_From_The_Log_Text_The_Builder_Writes()
    {
        var script = Read("""
            {"schema":"fellowship-replay/2","commands":[{"t":1,"kind":"enemy_demise","reason":"death"},{"t":2,"kind":"enemy_demise","reason":"last_seen"}]}
            """);
        Assert.Equal([EnemyRemovalReason.Death, EnemyRemovalReason.LastSeen], script.Commands.Select(c => c.Reason));
        Assert.Equal("death", EnemyRemovalReason.Death.LogText());
        Assert.Equal("last_seen", EnemyRemovalReason.LastSeen.LogText());
    }

    [Fact]
    public void A_Kind_Of_No_Command_Reads_As_Other()
    {
        var script = Read("""
            {"schema":"fellowship-replay/2","commands":[
              {"t":1,"kind":"5"},{"t":2,"kind":" cast "},{"t":3,"kind":"cast,begin_cast"},{"t":4,"kind":"None"},{"t":5,"kind":"Cast"},
              {"t":6,"kind":""},{"t":7,"kind":null},{"t":8},{"t":9,"kind":"Other"},{"t":10,"kind":"enemy arise"}]}
            """);
        Assert.Equal(10, script.Commands.Count);
        Assert.All(script.Commands, c => Assert.Equal(CommandKind.Other, c.Kind));
    }

    [Fact]
    public void A_Reason_Of_No_Removal_Reads_As_Other_And_A_Null_Or_Absent_Reason_As_Null()
    {
        var script = Read("""
            {"schema":"fellowship-replay/2","commands":[
              {"t":1,"reason":"0"},{"t":2,"reason":"1"},{"t":3,"reason":"Death"},{"t":4,"reason":"LastSeen"},{"t":5,"reason":""},
              {"t":6,"reason":" death "},{"t":7,"reason":"death,last_seen"},{"t":8,"reason":null},{"t":9}]}
            """);
        Assert.Equal(
            [EnemyRemovalReason.Other, EnemyRemovalReason.Other, EnemyRemovalReason.Other, EnemyRemovalReason.Other, EnemyRemovalReason.Other,
             EnemyRemovalReason.Other, EnemyRemovalReason.Other, null, null],
            script.Commands.Select(c => c.Reason));
    }

    [Theory]
    [InlineData("""{"commands":[{"ability_name":5}]}""")]
    [InlineData("""{"commands":[{"kind":5}]}""")]
    [InlineData("""{"commands":[{"kind":true}]}""")]
    [InlineData("""{"commands":[{"kind":{}}]}""")]
    [InlineData("""{"commands":[{"kind":["cast"]}]}""")]
    [InlineData("""{"commands":[{"reason":0}]}""")]
    [InlineData("""{"commands":[{"reason":false}]}""")]
    [InlineData("""{"commands":[{"reason":{"death":1}}]}""")]
    [InlineData("""{"commands":[{"reason":[]}]}""")]
    [InlineData("""{"commands":[{"type":7}]}""")]
    [InlineData("""{"commands":[{"type":{}}]}""")]
    [InlineData("""{"observations":{"auras":[{"type":7}]}}""")]
    [InlineData("""{"observations":{"auras":[{"type":["applybuff"]}]}}""")]
    [InlineData("""{"observations":{"absorbs":[{"type":true}]}}""")]
    [InlineData("""{"observations":{"absorbs":[{"type":{}}]}}""")]
    [InlineData("""{"observations":{"resources":[{"event":3}]}}""")]
    [InlineData("""{"observations":{"resources":[{"event":false}]}}""")]
    [InlineData("""{"observations":{"resources":[{"event":{}}]}}""")]
    [InlineData("""{"observations":{"resources":[{"event":[]}]}}""")]
    public void A_Number_Boolean_Object_Or_Array_In_Place_Of_Log_Text_Fails_As_In_A_String(string body)
    {
        Assert.ThrowsAny<JsonException>(() => Read("""{"schema":"fellowship-replay/2",""" + body[1..]));
    }

    [Theory]
    [InlineData("""{"schema":"fellowship-replay/1","commands":[{"kind":5}]}""", "fellowship-replay/1")]
    [InlineData("""{"commands":[{"kind":{}}],"schema":"fellowship-replay/1"}""", "fellowship-replay/1")]
    [InlineData("""{"Schema":"other","observations":{"auras":[{"type":7}]}}""", "other")]
    [InlineData("""{"schema":"fellowship-replay/2","schema":"other","commands":[{"reason":0}]}""", "other")]
    [InlineData("""{"commands":[{"reason":0}]}""", "")]
    [InlineData("""{"schema":null,"commands":[{"kind":true}]}""", "")]
    public void A_Script_Of_Another_Schema_Fails_On_Its_Schema_Whatever_Its_Commands_Hold(string json, string schema)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read(json));
        Assert.StartsWith($"Unsupported replay schema '{schema}', expected 'fellowship-replay/2'.", error.Message);
    }

    [Fact]
    public void A_Script_Of_The_Schema_Reads_With_The_Last_Schema_Property()
    {
        var script = Read("""{"schema":"other","schema":"fellowship-replay/2","commands":[{"t":1,"kind":"cast"}]}""");
        Assert.Equal([CommandKind.Cast], script.Commands.Select(c => c.Kind));
    }

    [Fact]
    public void A_Script_Of_Broken_Json_Fails_As_Json_And_A_Null_Script_Fails_To_Read()
    {
        Assert.ThrowsAny<JsonException>(() => Read("""{"schema":"fellowship-replay/1","commands":["""));
        Assert.Equal("Failed to read replay script", Assert.Throws<InvalidOperationException>(() => Read("null")).Message);
    }
}
