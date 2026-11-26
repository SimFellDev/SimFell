namespace FellowshipSim.Core.Domain;

/// <summary>
/// One timer of a creature ability slot (<see cref="CreatureAbilitySlot.InitialCooldown"/>, <c>Cooldown</c>,
/// <c>InterruptCooldown</c>, <c>CcCooldown</c> and <c>Padding</c>). <c>default</c> is a disabled timer.
/// </summary>
/// <param name="Kind">Disabled, a fixed value, a range or a calculation.</param>
/// <param name="Minimum">Seconds of a fixed timer, and the low end of a range; 0 otherwise.</param>
/// <param name="Maximum">Seconds of a fixed timer, and the high end of a range; 0 otherwise.</param>
/// <param name="Calculation">Name of the curve of a <see cref="SlotTimerKind.Calculation"/> timer.</param>
public readonly record struct SlotTimer(SlotTimerKind Kind, double Minimum, double Maximum, string? Calculation = null)
{
    public static SlotTimer Disabled => default;

    public static SlotTimer Of(double seconds) => new(SlotTimerKind.Fixed, seconds, seconds);

    public static SlotTimer Between(double minimum, double maximum) => new(SlotTimerKind.Range, minimum, maximum);

    public static SlotTimer Calculated(string calculation) => new(SlotTimerKind.Calculation, 0, 0, calculation);

    public bool IsDisabled => Kind == SlotTimerKind.Disabled;
}
