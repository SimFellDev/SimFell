namespace FellowshipSim.Engine.Replay;

public static class CommandKindText
{
    public const string EnemyArise = "enemy_arise";
    public const string EnemyDemise = "enemy_demise";
    public const string EnemyHealth = "enemy_health";
    public const string ExternalAura = "external_aura";
    public const string Cast = "cast";
    public const string BeginCast = "begin_cast";
    public const string CompleteCast = "complete_cast";
    public const string CancelCast = "cancel_cast";
    public const string StopChannel = "stop_channel";
    public const string BeginChannel = "begin_channel";
    public const string EndChannel = "end_channel";
    public const string PlayerDeath = "player_death";
    public const string PlayerRevive = "player_revive";
    public const string MemberHealth = "member_health";
    public const string MemberDeath = "member_death";
    public const string MemberRevive = "member_revive";

    public static CommandKind Of(string? text) => text switch
    {
        EnemyArise => CommandKind.EnemyArise,
        EnemyDemise => CommandKind.EnemyDemise,
        EnemyHealth => CommandKind.EnemyHealth,
        ExternalAura => CommandKind.ExternalAura,
        Cast => CommandKind.Cast,
        BeginCast => CommandKind.BeginCast,
        CompleteCast => CommandKind.CompleteCast,
        CancelCast => CommandKind.CancelCast,
        StopChannel => CommandKind.StopChannel,
        BeginChannel => CommandKind.BeginChannel,
        EndChannel => CommandKind.EndChannel,
        PlayerDeath => CommandKind.PlayerDeath,
        PlayerRevive => CommandKind.PlayerRevive,
        MemberHealth => CommandKind.MemberHealth,
        MemberDeath => CommandKind.MemberDeath,
        MemberRevive => CommandKind.MemberRevive,
        _ => CommandKind.Other,
    };

    public static string LogText(this CommandKind kind) => kind switch
    {
        CommandKind.EnemyArise => EnemyArise,
        CommandKind.EnemyDemise => EnemyDemise,
        CommandKind.EnemyHealth => EnemyHealth,
        CommandKind.ExternalAura => ExternalAura,
        CommandKind.Cast => Cast,
        CommandKind.BeginCast => BeginCast,
        CommandKind.CompleteCast => CompleteCast,
        CommandKind.CancelCast => CancelCast,
        CommandKind.StopChannel => StopChannel,
        CommandKind.BeginChannel => BeginChannel,
        CommandKind.EndChannel => EndChannel,
        CommandKind.PlayerDeath => PlayerDeath,
        CommandKind.PlayerRevive => PlayerRevive,
        CommandKind.MemberHealth => MemberHealth,
        CommandKind.MemberDeath => MemberDeath,
        CommandKind.MemberRevive => MemberRevive,
        _ => "",
    };
}
