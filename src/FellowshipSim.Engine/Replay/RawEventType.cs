namespace FellowshipSim.Engine.Replay;

internal enum RawEventType : byte
{
    Other,
    DungeonStart,
    CombatantInfo,
    Death,
    Resurrect,
    Damage,
    Heal,
    Absorbed,
    BeginCast,
    Cast,
    BeginChannel,
    EndChannel,
    ApplyBuff,
    ApplyBuffStack,
    RemoveBuff,
    RemoveBuffStack,
    RefreshBuff,
    ApplyDebuff,
    ApplyDebuffStack,
    RemoveDebuff,
    RemoveDebuffStack,
    RefreshDebuff,
}
