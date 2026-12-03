namespace FellowshipSim.Core.Domain;

public readonly record struct SlotTimer(SlotTimerKind Kind, double Minimum, double Maximum, string? Calculation = null)
{
    public static SlotTimer Disabled => default;

    public static SlotTimer Of(double seconds) => new(SlotTimerKind.Fixed, seconds, seconds);

    public static SlotTimer Between(double minimum, double maximum) => new(SlotTimerKind.Range, minimum, maximum);

    public static SlotTimer Calculated(string calculation) => new(SlotTimerKind.Calculation, 0, 0, calculation);

    public bool IsDisabled => Kind == SlotTimerKind.Disabled;
}
