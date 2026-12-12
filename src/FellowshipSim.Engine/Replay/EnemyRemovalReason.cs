using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

[JsonConverter(typeof(JsonStringEnumConverter<EnemyRemovalReason>))]
public enum EnemyRemovalReason
{
    [JsonStringEnumMemberName(EnemyRemovalReasonText.Death)] Death,
    [JsonStringEnumMemberName(EnemyRemovalReasonText.LastSeen)] LastSeen,
}
