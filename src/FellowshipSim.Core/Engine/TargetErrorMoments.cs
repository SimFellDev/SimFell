namespace FellowshipSim.Core.Engine;

public readonly record struct TargetErrorMoments(DpsMoments Fights, double UnmitigatedDamage = 0, double Seconds = 0)
{
    public double MarginFloor => Seconds > 0 ? ExternalHealing.MarginFloorShare * UnmitigatedDamage / Seconds : 0;

    public double MarginPercent =>
        DpsMoments.MarginPercentOf(Fights.StandardDeviation, Fights.Count, Math.Max(Fights.Mean, MarginFloor));

    public bool Reached(double targetError) =>
        targetError > 0 && Fights.Count >= DpsMoments.TargetErrorMinimumFights && MarginPercent < targetError;

    public TargetErrorMoments Merge(TargetErrorMoments other) =>
        new(Fights.Merge(other.Fights), UnmitigatedDamage + other.UnmitigatedDamage, Seconds + other.Seconds);

    public static implicit operator TargetErrorMoments(DpsMoments fights) => new(fights);
}
