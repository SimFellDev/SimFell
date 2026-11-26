using System.Text;
using System.Text.Json;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// The decoded members of a raw fight event: the party's events (<c>heal</c>, <c>absorbed</c>, a shield's <c>absorb</c>, an enemy's
/// <c>melee</c> cast) as fields the three files of the event inventory (1cAfr4DvZKzMqV76 fight 10 and two more) have.
/// </summary>
public class RawEventTests
{
    private static RawEvent Read(string json)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(bytes);
        reader.Read();
        return RawEvent.Read(ref reader, 0);
    }

    [Fact]
    public void A_Heal_Has_Its_Overheal_Tick_And_Hit_Type()
    {
        const string json = """{"timestamp":20459978,"type":"heal","sourceID":106,"targetID":106,"abilityGameID":995,"hitType":2,"amount":0,"overheal":6431,"tick":true}""";
        var e = Read(json);

        Assert.Equal(RawEventType.Heal, e.Type);
        Assert.Equal((2, true), (e.HitType, e.Tick));
        Assert.Equal("6431", Encoding.UTF8.GetString(e.Overheal.Of(Encoding.UTF8.GetBytes(json))));
    }

    [Fact]
    public void An_Absorbed_Event_Has_Its_Attacker_And_The_Enemy_Ability()
    {
        const string json = """{"timestamp":20476117,"type":"absorbed","sourceID":107,"targetID":107,"abilityGameID":1001969,"attackerID":69,"attackerInstance":3,"amount":12434,"extraAbilityGameID":2190}""";
        var e = Read(json);

        Assert.Equal(RawEventType.Absorbed, e.Type);
        Assert.Equal((69, 3, 1001969.0), (e.AttackerId, e.AttackerInstance, e.AbilityGameId));
        Assert.Equal("2190", Encoding.UTF8.GetString(e.ExtraAbilityGameId.Of(Encoding.UTF8.GetBytes(json))));
    }

    [Fact]
    public void An_Attacker_Without_An_Instance_Is_Instance_1()
    {
        var e = Read("""{"timestamp":1,"type":"absorbed","attackerID":69}""");

        Assert.Equal((69, 1), (e.AttackerId, e.AttackerInstance));
        Assert.Null(Read("""{"timestamp":1,"type":"damage"}""").AttackerId);
    }

    [Fact]
    public void A_Shield_Buff_Has_Its_Absorb()
    {
        const string json = """{"timestamp":5,"type":"applybuff","sourceID":1,"targetID":2,"abilityGameID":1001969,"absorb":4800,"duration":15000}""";
        var e = Read(json);

        Assert.Equal(RawEventType.ApplyBuff, e.Type);
        Assert.Equal("4800", Encoding.UTF8.GetString(e.Absorb.Of(Encoding.UTF8.GetBytes(json))));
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
        var e = Read("""{"timestamp":5,"type":"damage","sourceID":108,"targetID":69,"sourceResources":{"hitPoints":28262,"x":-5786,"y":-14637},"targetResources":{"hitPoints":1}}""");

        Assert.Equal((true, -5786.0, -14637.0), (e.SourceResources.HasPosition, e.SourceResources.X, e.SourceResources.Y));
        Assert.False(e.TargetResources.HasPosition);
    }
}
