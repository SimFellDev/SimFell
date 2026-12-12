using System.Text;
using System.Text.Json;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class RawEventTests
{
    private static RawEvent Read(string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(bytes);
        reader.Read();
        return RawEvent.Read(ref reader, 0);
    }

    [Fact]
    public void A_Heal_Has_Its_Overheal_Tick_And_Hit_Type()
    {
        const string json = """{"timestamp":20459978,"type":"heal","sourceID":106,"targetID":106,"abilityGameID":995,"hitType":2,"amount":0,"overheal":6431,"tick":true}""";
        var rawEvent = Read(json);

        Assert.Equal(RawEventType.Heal, rawEvent.Type);
        Assert.Equal(2, rawEvent.HitType);
        Assert.True(rawEvent.Tick);
        Assert.Equal("6431", Encoding.UTF8.GetString(rawEvent.Overheal.Of(Encoding.UTF8.GetBytes(json))));
    }

    [Fact]
    public void An_Absorbed_Event_Has_Its_Attacker_And_The_Enemy_Ability()
    {
        const string json = """{"timestamp":20476117,"type":"absorbed","sourceID":107,"targetID":107,"abilityGameID":1001969,"attackerID":69,"attackerInstance":3,"amount":12434,"extraAbilityGameID":2190}""";
        var rawEvent = Read(json);

        Assert.Equal(RawEventType.Absorbed, rawEvent.Type);
        Assert.Equal(69, rawEvent.AttackerId);
        Assert.Equal(3, rawEvent.AttackerInstance);
        Assert.Equal(1001969.0, rawEvent.AbilityGameId);
        Assert.Equal("2190", Encoding.UTF8.GetString(rawEvent.ExtraAbilityGameId.Of(Encoding.UTF8.GetBytes(json))));
    }

    [Fact]
    public void An_Attacker_Without_An_Instance_Is_Instance_1()
    {
        var rawEvent = Read("""{"timestamp":1,"type":"absorbed","attackerID":69}""");

        Assert.Equal(69, rawEvent.AttackerId);
        Assert.Equal(1, rawEvent.AttackerInstance);
        Assert.Null(Read("""{"timestamp":1,"type":"damage"}""").AttackerId);
    }

    [Fact]
    public void A_Shield_Buff_Has_Its_Absorb()
    {
        const string json = """{"timestamp":5,"type":"applybuff","sourceID":1,"targetID":2,"abilityGameID":1001969,"absorb":4800,"duration":15000}""";
        var rawEvent = Read(json);

        Assert.Equal(RawEventType.ApplyBuff, rawEvent.Type);
        Assert.Equal("4800", Encoding.UTF8.GetString(rawEvent.Absorb.Of(Encoding.UTF8.GetBytes(json))));
        Assert.True(Read("""{"timestamp":5,"type":"applybuff"}""").Absorb.IsNone);
    }

    [Fact]
    public void An_Enemy_Cast_Has_Its_Melee_Flag()
    {
        Assert.True(Read("""{"timestamp":5,"type":"cast","sourceID":9,"targetID":1,"melee":true}""").Melee);
        Assert.False(Read("""{"timestamp":5,"type":"cast","sourceID":9,"targetID":1}""").Melee);
    }

    [Fact]
    public void A_Damage_Events_Enemy_Position_Is_Read()
    {
        var rawEvent = Read("""{"timestamp":5,"type":"damage","sourceID":108,"targetID":69,"sourceResources":{"hitPoints":28262,"x":-5786,"y":-14637},"targetResources":{"hitPoints":1}}""");

        Assert.True(rawEvent.SourceResources.HasPosition);
        Assert.Equal(-5786.0, rawEvent.SourceResources.PositionX);
        Assert.Equal(-14637.0, rawEvent.SourceResources.PositionY);
        Assert.False(rawEvent.TargetResources.HasPosition);
    }
}
