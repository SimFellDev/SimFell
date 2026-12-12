using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

internal struct RawEvent
{
    public int Start, Length;
    public RawEventType Type;
    public RawSlice TypeText;
    public double Timestamp;
    public int? SourceId, TargetId;
    public int? AttackerId;
    public int SourceInstance, TargetInstance, AttackerInstance;
    public double AbilityGameId;
    public RawSlice AbilityGameIdText;
    public int? HitType;
    public RawSlice HitTypeText;
    public RawSlice Amount, UnmitigatedAmount, Mitigated, Absorbed, Blocked, Overkill, Stack, Duration, ExtraAbilityGameId, Affixes;
    public RawSlice Level;
    public int? GameMode;
    public RawSlice Overheal, Absorb;
    public bool Tick, Fake, Activation, Melee;
    public RawUnitResources SourceResources, TargetResources;

    public readonly bool IsAura => Type >= RawEventType.ApplyBuff;

    public static RawEvent Read(ref Utf8JsonReader reader, int offset)
    {
        var rawEvent = new RawEvent { Start = offset + (int)reader.TokenStartIndex, SourceInstance = 1, TargetInstance = 1, AttackerInstance = 1 };
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("timestamp"u8)) { reader.Read(); rawEvent.Timestamp = Num(ref reader); }
            else if (reader.ValueTextEquals("type"u8)) { reader.Read(); ReadType(ref reader, offset, ref rawEvent); }
            else if (reader.ValueTextEquals("sourceID"u8)) { reader.Read(); rawEvent.SourceId = Int(ref reader); }
            else if (reader.ValueTextEquals("targetID"u8)) { reader.Read(); rawEvent.TargetId = Int(ref reader); }
            else if (reader.ValueTextEquals("sourceInstance"u8)) { reader.Read(); rawEvent.SourceInstance = Int(ref reader) ?? 1; }
            else if (reader.ValueTextEquals("targetInstance"u8)) { reader.Read(); rawEvent.TargetInstance = Int(ref reader) ?? 1; }
            else if (reader.ValueTextEquals("attackerID"u8)) { reader.Read(); rawEvent.AttackerId = Int(ref reader); }
            else if (reader.ValueTextEquals("attackerInstance"u8)) { reader.Read(); rawEvent.AttackerInstance = Int(ref reader) ?? 1; }
            else if (reader.ValueTextEquals("abilityGameID"u8))
            {
                reader.Read();
                rawEvent.AbilityGameId = Num(ref reader);
                rawEvent.AbilityGameIdText = RawSlice.Read(ref reader, offset);
            }
            else if (reader.ValueTextEquals("sourceResources"u8)) { reader.Read(); rawEvent.SourceResources = RawUnitResources.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("targetResources"u8)) { reader.Read(); rawEvent.TargetResources = RawUnitResources.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("hitType"u8))
            {
                reader.Read();
                rawEvent.HitType = Int(ref reader);
                rawEvent.HitTypeText = RawSlice.Read(ref reader, offset);
            }
            else if (reader.ValueTextEquals("amount"u8)) { reader.Read(); rawEvent.Amount = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("unmitigatedAmount"u8)) { reader.Read(); rawEvent.UnmitigatedAmount = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("mitigated"u8)) { reader.Read(); rawEvent.Mitigated = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("absorbed"u8)) { reader.Read(); rawEvent.Absorbed = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("blocked"u8)) { reader.Read(); rawEvent.Blocked = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("overkill"u8)) { reader.Read(); rawEvent.Overkill = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("tick"u8)) { reader.Read(); rawEvent.Tick = reader.TokenType == JsonTokenType.True; }
            else if (reader.ValueTextEquals("fake"u8)) { reader.Read(); rawEvent.Fake = reader.TokenType == JsonTokenType.True; }
            else if (reader.ValueTextEquals("activation"u8)) { reader.Read(); rawEvent.Activation = reader.TokenType == JsonTokenType.True; }
            else if (reader.ValueTextEquals("melee"u8)) { reader.Read(); rawEvent.Melee = reader.TokenType == JsonTokenType.True; }
            else if (reader.ValueTextEquals("overheal"u8)) { reader.Read(); rawEvent.Overheal = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("absorb"u8)) { reader.Read(); rawEvent.Absorb = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("stack"u8)) { reader.Read(); rawEvent.Stack = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("duration"u8)) { reader.Read(); rawEvent.Duration = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("extraAbilityGameID"u8)) { reader.Read(); rawEvent.ExtraAbilityGameId = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("affixes"u8)) { reader.Read(); rawEvent.Affixes = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("level"u8)) { reader.Read(); rawEvent.Level = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals("gameMode"u8)) { reader.Read(); rawEvent.GameMode = Int(ref reader); }
            else reader.Read();
            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray) reader.Skip();
        }
        rawEvent.Length = offset + (int)reader.BytesConsumed - rawEvent.Start;
        return rawEvent;
    }

    private static void ReadType(ref Utf8JsonReader reader, int offset, ref RawEvent rawEvent)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            rawEvent.Type = RawEventType.Other;
            rawEvent.TypeText = default;
            return;
        }
        rawEvent.TypeText = RawSlice.Read(ref reader, offset);
        rawEvent.Type = reader.ValueTextEquals("damage"u8) ? RawEventType.Damage
            : reader.ValueTextEquals("heal"u8) ? RawEventType.Heal
            : reader.ValueTextEquals("absorbed"u8) ? RawEventType.Absorbed
            : reader.ValueTextEquals("cast"u8) ? RawEventType.Cast
            : reader.ValueTextEquals("begincast"u8) ? RawEventType.BeginCast
            : reader.ValueTextEquals("applybuff"u8) ? RawEventType.ApplyBuff
            : reader.ValueTextEquals("applybuffstack"u8) ? RawEventType.ApplyBuffStack
            : reader.ValueTextEquals("removebuff"u8) ? RawEventType.RemoveBuff
            : reader.ValueTextEquals("removebuffstack"u8) ? RawEventType.RemoveBuffStack
            : reader.ValueTextEquals("refreshbuff"u8) ? RawEventType.RefreshBuff
            : reader.ValueTextEquals("applydebuff"u8) ? RawEventType.ApplyDebuff
            : reader.ValueTextEquals("applydebuffstack"u8) ? RawEventType.ApplyDebuffStack
            : reader.ValueTextEquals("removedebuff"u8) ? RawEventType.RemoveDebuff
            : reader.ValueTextEquals("removedebuffstack"u8) ? RawEventType.RemoveDebuffStack
            : reader.ValueTextEquals("refreshdebuff"u8) ? RawEventType.RefreshDebuff
            : reader.ValueTextEquals("beginchannel"u8) ? RawEventType.BeginChannel
            : reader.ValueTextEquals("endchannel"u8) ? RawEventType.EndChannel
            : reader.ValueTextEquals("death"u8) ? RawEventType.Death
            : reader.ValueTextEquals("resurrect"u8) ? RawEventType.Resurrect
            : reader.ValueTextEquals("combatantinfo"u8) ? RawEventType.CombatantInfo
            : reader.ValueTextEquals("dungeonstart"u8) ? RawEventType.DungeonStart
            : RawEventType.Other;
    }

    public static double Num(ref Utf8JsonReader reader) =>
        reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out var number) ? number : 0;

    public static int? Int(ref Utf8JsonReader reader) => reader.TokenType switch
    {
        JsonTokenType.Number => (int)Num(ref reader),
        JsonTokenType.String or JsonTokenType.True or JsonTokenType.False => 0,
        _ => null,
    };
}
