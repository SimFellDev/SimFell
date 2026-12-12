using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

[JsonConverter(typeof(LogAuraTypeConverter))]
public enum LogAuraType
{
    Other,
    [JsonStringEnumMemberName(LogAuraTypes.ApplyBuff)] ApplyBuff,
    [JsonStringEnumMemberName(LogAuraTypes.ApplyBuffStack)] ApplyBuffStack,
    [JsonStringEnumMemberName(LogAuraTypes.ApplyDebuff)] ApplyDebuff,
    [JsonStringEnumMemberName(LogAuraTypes.ApplyDebuffStack)] ApplyDebuffStack,
    [JsonStringEnumMemberName(LogAuraTypes.RefreshBuff)] RefreshBuff,
    [JsonStringEnumMemberName(LogAuraTypes.RefreshDebuff)] RefreshDebuff,
    [JsonStringEnumMemberName(LogAuraTypes.RemoveBuff)] RemoveBuff,
    [JsonStringEnumMemberName(LogAuraTypes.RemoveBuffStack)] RemoveBuffStack,
    [JsonStringEnumMemberName(LogAuraTypes.RemoveDebuff)] RemoveDebuff,
    [JsonStringEnumMemberName(LogAuraTypes.RemoveDebuffStack)] RemoveDebuffStack,
}
