namespace FellowshipSim.Engine.Replay;

public static class EnemyRemovalReasonText
{
    public const string Death = "death";
    public const string LastSeen = "last_seen";

    public static EnemyRemovalReason Of(string? text) => text switch
    {
        Death => EnemyRemovalReason.Death,
        LastSeen => EnemyRemovalReason.LastSeen,
        _ => EnemyRemovalReason.Other,
    };

    public static string? LogText(this EnemyRemovalReason reason) => reason switch
    {
        EnemyRemovalReason.Death => Death,
        EnemyRemovalReason.LastSeen => LastSeen,
        _ => null,
    };
}
