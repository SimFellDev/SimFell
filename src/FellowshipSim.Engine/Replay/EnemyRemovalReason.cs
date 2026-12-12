using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

[JsonConverter(typeof(EnemyRemovalReasonConverter))]
public enum EnemyRemovalReason
{
    Other,
    Death,
    LastSeen,
}
