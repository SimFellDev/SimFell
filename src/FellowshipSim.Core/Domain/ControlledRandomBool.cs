namespace FellowshipSim.Core.Domain;

public sealed class ControlledRandomBool
{
    public const int AlwaysIndex = 100;

    public const int HighestIndex = 99;

    private const double NearestPercentOffset = 0.5;

    private static readonly Dictionary<int, double> MissFactors = new()
    {
        [10] = 0.98435807,
        [15] = 0.96496630,
        [17] = 0.95513570,
        [20] = 0.93817538,
        [25] = 0.90424562,
        [33] = 0.83619034,
        [50] = 0.64523506,
        [99] = 0.01009510,
    };

    private double _missChance = 1.0;
    private double _chance = double.NaN;
    private int _index;

    public void Reset()
    {
        _missChance = 1.0;
        _chance = double.NaN;
        _index = 0;
    }

    public bool Roll(SimulationContext ctx, ProcKey procKey, double chance, EnemyTarget? target = null)
    {
        if (chance != _chance)
        {
            var isNew = double.IsNaN(_chance);
            _index = chance >= 1.0 && isNew ? AlwaysIndex : Math.Clamp((int)Math.Floor(Percentage.PerFraction * chance + NearestPercentOffset), 1, HighestIndex);
            _chance = chance;
        }
        _missChance = _index == AlwaysIndex ? 0.0 : _missChance * MissFactors[_index];
        var procced = ctx.Outcomes.RollProc(procKey, 1.0 - _missChance, ctx, target);
        if (procced) _missChance = 1.0;
        return procced;
    }
}
