using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

[JsonConverter(typeof(CommandKindConverter))]
public enum CommandKind
{
    Other,
    EnemyArise,
    EnemyDemise,
    EnemyHealth,
    ExternalAura,
    Cast,
    BeginCast,
    CompleteCast,
    CancelCast,
    StopChannel,
    BeginChannel,
    EndChannel,
    PlayerDeath,
    PlayerRevive,
    MemberHealth,
    MemberDeath,
    MemberRevive,
}
