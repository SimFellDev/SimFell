namespace FellowshipSim.Core.Engine;

public sealed record IncomingHitKind(string Name, IncomingHitTarget Target, DamageSchool School, string Preset, double Amount, double Interval,
    int Count = 1, double? First = null, int Burst = 1, double BurstGap = 0, double Period = 0, double Duration = 0,
    IncomingHitPhase Phase = IncomingHitPhase.Any, double? Spread = null, double? IntervalSpread = null, double? IntervalSigma = null)
{
    public bool Periodic => Period > 0 && Duration > 0;

    public EffectCalculationFlags Flags => EffectCalculationPresets.ByName(Preset)?.Flags ?? EffectCalculationFlags.None;

    public double HitsAnEvent => Burst * (Periodic ? Math.Floor(Duration / Period + Tolerance.CountRounding) : 1);
}
