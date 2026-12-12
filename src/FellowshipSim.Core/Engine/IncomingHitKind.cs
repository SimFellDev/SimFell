namespace FellowshipSim.Core.Engine;

public sealed record IncomingHitKind(string Name, IncomingHitTarget Target, DamageSchool School, string Preset, double Amount, double Interval,
    int Count = 1, double? First = null, int Burst = 1, double BurstGap = 0, double Period = 0, double Duration = 0,
    IncomingHitPhase Phase = IncomingHitPhase.Any, double? Spread = null, double? IntervalSpread = null, double? IntervalSigma = null)
{
    internal TallyName TallyName { get; private init; } = TallyName.Of(Name);

    public string Name { get; init { field = value; TallyName = TallyName.Of(value); } } = Name;

    public EffectCalculationFlags Flags { get; private init; } = FlagsOf(Preset);

    public string Preset { get; init { field = value; Flags = FlagsOf(value); } } = Preset;

    public bool Periodic => Period > 0 && Duration > 0;

    public double HitsAnEvent => Burst * (Periodic ? Math.Floor(Duration / Period + Tolerance.CountRounding) : 1);

    private static EffectCalculationFlags FlagsOf(string preset) => EffectCalculationPresets.ByName(preset)?.Flags ?? EffectCalculationFlags.None;
}
