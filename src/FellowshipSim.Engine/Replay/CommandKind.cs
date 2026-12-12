using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

[JsonConverter(typeof(JsonStringEnumConverter<CommandKind>))]
public enum CommandKind
{
    None,
    [JsonStringEnumMemberName(CommandKindText.EnemyArise)] EnemyArise,
    [JsonStringEnumMemberName(CommandKindText.EnemyDemise)] EnemyDemise,
    [JsonStringEnumMemberName(CommandKindText.EnemyHealth)] EnemyHealth,
    [JsonStringEnumMemberName(CommandKindText.ExternalAura)] ExternalAura,
    [JsonStringEnumMemberName(CommandKindText.Cast)] Cast,
    [JsonStringEnumMemberName(CommandKindText.BeginCast)] BeginCast,
    [JsonStringEnumMemberName(CommandKindText.CompleteCast)] CompleteCast,
    [JsonStringEnumMemberName(CommandKindText.CancelCast)] CancelCast,
    [JsonStringEnumMemberName(CommandKindText.StopChannel)] StopChannel,
    [JsonStringEnumMemberName(CommandKindText.BeginChannel)] BeginChannel,
    [JsonStringEnumMemberName(CommandKindText.EndChannel)] EndChannel,
    [JsonStringEnumMemberName(CommandKindText.PlayerDeath)] PlayerDeath,
    [JsonStringEnumMemberName(CommandKindText.PlayerRevive)] PlayerRevive,
    [JsonStringEnumMemberName(CommandKindText.MemberHealth)] MemberHealth,
    [JsonStringEnumMemberName(CommandKindText.MemberDeath)] MemberDeath,
    [JsonStringEnumMemberName(CommandKindText.MemberRevive)] MemberRevive,
}
