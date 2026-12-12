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
            if (reader.ValueTextEquals(RawEventNames.Timestamp.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Timestamp = Num(ref reader); }
            else if (reader.ValueTextEquals(RawEventNames.Type.EncodedUtf8Bytes)) { reader.Read(); ReadType(ref reader, offset, ref rawEvent); }
            else if (reader.ValueTextEquals(RawEventNames.SourceId.EncodedUtf8Bytes)) { reader.Read(); rawEvent.SourceId = Int(ref reader); }
            else if (reader.ValueTextEquals(RawEventNames.TargetId.EncodedUtf8Bytes)) { reader.Read(); rawEvent.TargetId = Int(ref reader); }
            else if (reader.ValueTextEquals(RawEventNames.SourceInstance.EncodedUtf8Bytes)) { reader.Read(); rawEvent.SourceInstance = Int(ref reader) ?? 1; }
            else if (reader.ValueTextEquals(RawEventNames.TargetInstance.EncodedUtf8Bytes)) { reader.Read(); rawEvent.TargetInstance = Int(ref reader) ?? 1; }
            else if (reader.ValueTextEquals(RawEventNames.AttackerId.EncodedUtf8Bytes)) { reader.Read(); rawEvent.AttackerId = Int(ref reader); }
            else if (reader.ValueTextEquals(RawEventNames.AttackerInstance.EncodedUtf8Bytes)) { reader.Read(); rawEvent.AttackerInstance = Int(ref reader) ?? 1; }
            else if (reader.ValueTextEquals(RawEventNames.AbilityGameId.EncodedUtf8Bytes))
            {
                reader.Read();
                rawEvent.AbilityGameId = Num(ref reader);
                rawEvent.AbilityGameIdText = RawSlice.Read(ref reader, offset);
            }
            else if (reader.ValueTextEquals(RawEventNames.SourceResources.EncodedUtf8Bytes)) { reader.Read(); rawEvent.SourceResources = RawUnitResources.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.TargetResources.EncodedUtf8Bytes)) { reader.Read(); rawEvent.TargetResources = RawUnitResources.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.HitType.EncodedUtf8Bytes))
            {
                reader.Read();
                rawEvent.HitType = Int(ref reader);
                rawEvent.HitTypeText = RawSlice.Read(ref reader, offset);
            }
            else if (reader.ValueTextEquals(RawEventNames.Amount.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Amount = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.UnmitigatedAmount.EncodedUtf8Bytes)) { reader.Read(); rawEvent.UnmitigatedAmount = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Mitigated.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Mitigated = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Absorbed.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Absorbed = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Blocked.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Blocked = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Overkill.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Overkill = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Tick.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Tick = reader.TokenType == JsonTokenType.True; }
            else if (reader.ValueTextEquals(RawEventNames.Fake.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Fake = reader.TokenType == JsonTokenType.True; }
            else if (reader.ValueTextEquals(RawEventNames.Activation.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Activation = reader.TokenType == JsonTokenType.True; }
            else if (reader.ValueTextEquals(RawEventNames.Melee.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Melee = reader.TokenType == JsonTokenType.True; }
            else if (reader.ValueTextEquals(RawEventNames.Overheal.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Overheal = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Absorb.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Absorb = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Stack.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Stack = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Duration.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Duration = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.ExtraAbilityGameId.EncodedUtf8Bytes)) { reader.Read(); rawEvent.ExtraAbilityGameId = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Affixes.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Affixes = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.Level.EncodedUtf8Bytes)) { reader.Read(); rawEvent.Level = RawSlice.Read(ref reader, offset); }
            else if (reader.ValueTextEquals(RawEventNames.GameMode.EncodedUtf8Bytes)) { reader.Read(); rawEvent.GameMode = Int(ref reader); }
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
        rawEvent.Type = reader.ValueTextEquals(RawEventNames.DamageEvent.EncodedUtf8Bytes) ? RawEventType.Damage
            : reader.ValueTextEquals(RawEventNames.HealEvent.EncodedUtf8Bytes) ? RawEventType.Heal
            : reader.ValueTextEquals(RawEventNames.AbsorbedEvent.EncodedUtf8Bytes) ? RawEventType.Absorbed
            : reader.ValueTextEquals(RawEventNames.CastEvent.EncodedUtf8Bytes) ? RawEventType.Cast
            : reader.ValueTextEquals(RawEventNames.BeginCastEvent.EncodedUtf8Bytes) ? RawEventType.BeginCast
            : reader.ValueTextEquals(RawEventNames.ApplyBuffEvent.EncodedUtf8Bytes) ? RawEventType.ApplyBuff
            : reader.ValueTextEquals(RawEventNames.ApplyBuffStackEvent.EncodedUtf8Bytes) ? RawEventType.ApplyBuffStack
            : reader.ValueTextEquals(RawEventNames.RemoveBuffEvent.EncodedUtf8Bytes) ? RawEventType.RemoveBuff
            : reader.ValueTextEquals(RawEventNames.RemoveBuffStackEvent.EncodedUtf8Bytes) ? RawEventType.RemoveBuffStack
            : reader.ValueTextEquals(RawEventNames.RefreshBuffEvent.EncodedUtf8Bytes) ? RawEventType.RefreshBuff
            : reader.ValueTextEquals(RawEventNames.ApplyDebuffEvent.EncodedUtf8Bytes) ? RawEventType.ApplyDebuff
            : reader.ValueTextEquals(RawEventNames.ApplyDebuffStackEvent.EncodedUtf8Bytes) ? RawEventType.ApplyDebuffStack
            : reader.ValueTextEquals(RawEventNames.RemoveDebuffEvent.EncodedUtf8Bytes) ? RawEventType.RemoveDebuff
            : reader.ValueTextEquals(RawEventNames.RemoveDebuffStackEvent.EncodedUtf8Bytes) ? RawEventType.RemoveDebuffStack
            : reader.ValueTextEquals(RawEventNames.RefreshDebuffEvent.EncodedUtf8Bytes) ? RawEventType.RefreshDebuff
            : reader.ValueTextEquals(RawEventNames.BeginChannelEvent.EncodedUtf8Bytes) ? RawEventType.BeginChannel
            : reader.ValueTextEquals(RawEventNames.EndChannelEvent.EncodedUtf8Bytes) ? RawEventType.EndChannel
            : reader.ValueTextEquals(RawEventNames.DeathEvent.EncodedUtf8Bytes) ? RawEventType.Death
            : reader.ValueTextEquals(RawEventNames.ResurrectEvent.EncodedUtf8Bytes) ? RawEventType.Resurrect
            : reader.ValueTextEquals(RawEventNames.CombatantInfoEvent.EncodedUtf8Bytes) ? RawEventType.CombatantInfo
            : reader.ValueTextEquals(RawEventNames.DungeonStartEvent.EncodedUtf8Bytes) ? RawEventType.DungeonStart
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
