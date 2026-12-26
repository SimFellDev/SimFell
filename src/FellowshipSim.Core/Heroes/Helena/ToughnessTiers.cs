using FellowshipSim.Core.Heroes.Helena.Talents;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Helena;

internal sealed class ToughnessTiers
{
    private readonly double[] _thresholds;

    public ToughnessTiers(Tunings tunings)
    {
        var tuned = tunings.Of<SecondWind.Tuning>();
        _thresholds = [tuned.LowerThresholdLevel1, tuned.LowerThresholdLevel2, tuned.LowerThresholdLevel3, tuned.LowerThresholdLevel4];
        Reductions = [tuned.PhysicalDamageReductionLevel1, tuned.PhysicalDamageReductionLevel2, tuned.PhysicalDamageReductionLevel3, tuned.PhysicalDamageReductionLevel4];
    }

    public double[] Reductions { get; }

    public int TierAt(double share)
    {
        var tier = 0;
        while (tier < _thresholds.Length && share >= _thresholds[tier]) tier++;
        return tier;
    }

    public double ReductionOf(int tier) => tier == 0 ? 0.0 : Reductions[tier - 1];
}
