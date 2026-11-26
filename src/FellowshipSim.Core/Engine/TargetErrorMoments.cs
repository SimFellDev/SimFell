namespace FellowshipSim.Core.Engine;

/// <summary>
/// The fights' values <c>target_error</c> reads: their DPS (<see cref="DpsMoments"/>), or in a sim of a hero with role
/// <see cref="Domain.Role.Tank"/> and incoming damage their external healing required a second (<see cref="ExternalHealing"/>),
/// with the hero's unmitigated damage taken and the fights' seconds, added up. The margin of external healing required is
/// over the larger of its mean and <see cref="ExternalHealing.MarginFloorShare"/> of the unmitigated damage taken a second
/// (<see cref="MarginFloor"/>), so a run with a mean of 0 ends at its margin. Moments of DPS have no unmitigated damage, and
/// their margin is <see cref="DpsMoments.MarginPercent"/>'s. Chunks merge in chunk order (<see cref="Merge"/>).
/// </summary>
public readonly record struct TargetErrorMoments(DpsMoments Fights, double UnmitigatedDamage = 0, double Seconds = 0)
{
    /// <summary>The least denominator of the margin: <see cref="ExternalHealing.MarginFloorShare"/> of the unmitigated damage taken a second; 0 for DPS.</summary>
    public double MarginFloor => Seconds > 0 ? ExternalHealing.MarginFloorShare * UnmitigatedDamage / Seconds : 0;

    /// <summary>The margin of error of the mean at 95% confidence, in percent of the larger of the mean and <see cref="MarginFloor"/>; infinite when both are 0.</summary>
    public double MarginPercent =>
        DpsMoments.MarginPercentOf(Fights.StandardDeviation, Fights.Count, Math.Max(Fights.Mean, MarginFloor));

    /// <summary>
    /// True when a run with <paramref name="targetError"/> (percent; 0 for none) ends at these fights: at least
    /// <see cref="DpsMoments.TargetErrorMinimumFights"/>, with a margin of error below the target.
    /// </summary>
    public bool Reached(double targetError) =>
        targetError > 0 && Fights.Count >= DpsMoments.TargetErrorMinimumFights && MarginPercent < targetError;

    /// <summary>These fights and <paramref name="other"/>'s, after them.</summary>
    public TargetErrorMoments Merge(TargetErrorMoments other) =>
        new(Fights.Merge(other.Fights), UnmitigatedDamage + other.UnmitigatedDamage, Seconds + other.Seconds);

    /// <summary>The moments of a sim's DPS.</summary>
    public static implicit operator TargetErrorMoments(DpsMoments fights) => new(fights);
}
