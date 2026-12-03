namespace FellowshipSim.Core.Domain;

public static class LogIds
{
    public const int EffectOffset = 1_000_000;
    public const int TalentOffset = 2_000_000;
    public const int AugmentationOffset = 3_000_000;

    public static int Effect(int effectId) => effectId + EffectOffset;
}
