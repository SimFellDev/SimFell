namespace FellowshipSim.Engine.Replay;

public static class LogActorTypes
{
    public const string Player = "Player";
    public const string Npc = "NPC";

    public static LogActorType Of(string text) => text switch
    {
        Player => LogActorType.Player,
        Npc => LogActorType.Npc,
        _ => LogActorType.Other,
    };
}
