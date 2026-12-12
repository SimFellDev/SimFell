using System.Text;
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
             "observations":{"auras":[{"t":1,"type":"applybuffpartial"},{"t":2,"type":null},{"t":3},{"t":4,"type":7}],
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
    public void An_External_Aura_Command_Prints_The_Log_Text_Of_Its_Type()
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
}
