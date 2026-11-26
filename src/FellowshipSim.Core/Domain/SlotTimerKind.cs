namespace FellowshipSim.Core.Domain;

/// <summary>The type of a <see cref="SlotTimer"/>: the game data's <c>PhaseCooldown</c> types.</summary>
public enum SlotTimerKind
{
    /// <summary>The slot has no such timer: the export has no field for it.</summary>
    Disabled,
    /// <summary><c>FixedValue</c>: <see cref="SlotTimer.Minimum"/> seconds.</summary>
    Fixed,
    /// <summary><c>RandomRange</c>: a uniform roll from <see cref="SlotTimer.Minimum"/> to <see cref="SlotTimer.Maximum"/> seconds.</summary>
    Range,
    /// <summary><c>CustomCalculation</c>: the curve named <see cref="SlotTimer.Calculation"/> gives the seconds.</summary>
    Calculation,
}
