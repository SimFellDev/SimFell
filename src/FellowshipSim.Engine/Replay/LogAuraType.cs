using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

[JsonConverter(typeof(LogAuraTypeConverter))]
public enum LogAuraType
{
    Other,
    ApplyBuff,
    ApplyBuffStack,
    ApplyDebuff,
    ApplyDebuffStack,
    RefreshBuff,
    RefreshDebuff,
    RemoveBuff,
    RemoveBuffStack,
    RemoveDebuff,
    RemoveDebuffStack,
}
