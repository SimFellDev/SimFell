namespace FellowshipSim.Engine.Replay;

public static class LogAuraTypes
{
    public const string ApplyBuff = "applybuff";
    public const string ApplyBuffStack = "applybuffstack";
    public const string ApplyDebuff = "applydebuff";
    public const string ApplyDebuffStack = "applydebuffstack";
    public const string RefreshBuff = "refreshbuff";
    public const string RefreshDebuff = "refreshdebuff";
    public const string RemoveBuff = "removebuff";
    public const string RemoveBuffStack = "removebuffstack";
    public const string RemoveDebuff = "removedebuff";
    public const string RemoveDebuffStack = "removedebuffstack";

    public static LogAuraType Of(string? text) => text switch
    {
        ApplyBuff => LogAuraType.ApplyBuff,
        ApplyBuffStack => LogAuraType.ApplyBuffStack,
        ApplyDebuff => LogAuraType.ApplyDebuff,
        ApplyDebuffStack => LogAuraType.ApplyDebuffStack,
        RefreshBuff => LogAuraType.RefreshBuff,
        RefreshDebuff => LogAuraType.RefreshDebuff,
        RemoveBuff => LogAuraType.RemoveBuff,
        RemoveBuffStack => LogAuraType.RemoveBuffStack,
        RemoveDebuff => LogAuraType.RemoveDebuff,
        RemoveDebuffStack => LogAuraType.RemoveDebuffStack,
        _ => LogAuraType.Other,
    };

    public static string? LogText(this LogAuraType type) => type switch
    {
        LogAuraType.ApplyBuff => ApplyBuff,
        LogAuraType.ApplyBuffStack => ApplyBuffStack,
        LogAuraType.ApplyDebuff => ApplyDebuff,
        LogAuraType.ApplyDebuffStack => ApplyDebuffStack,
        LogAuraType.RefreshBuff => RefreshBuff,
        LogAuraType.RefreshDebuff => RefreshDebuff,
        LogAuraType.RemoveBuff => RemoveBuff,
        LogAuraType.RemoveBuffStack => RemoveBuffStack,
        LogAuraType.RemoveDebuff => RemoveDebuff,
        LogAuraType.RemoveDebuffStack => RemoveDebuffStack,
        _ => null,
    };
}
