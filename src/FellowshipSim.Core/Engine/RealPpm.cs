namespace FellowshipSim.Core.Engine;

public class RealPpm
{
    public const double DroughtSlope = 0.05;
    public const double DroughtOffset = 3.5;

    public const double LongestDroughtSeconds = 1000.0;

    public const double FirstProcFloorDivisor = 8.0;

    public double BasePpm { get; }
    public SimTime LastProcAttemptTime { get; private set; } = SimTime.Zero;

    public ProcKey ProcKey { get; }

    private readonly bool _usesHaste;
    private readonly Func<SimTime, double>? _rateScale;
    private SimTime _lastProc = SimTime.Zero;
    private bool _procced;

    public RealPpm(ProcKey procKey, double basePpm, bool usesHaste = true, Func<SimTime, double>? rateScale = null)
    {
        ProcKey = procKey;
        BasePpm = basePpm;
        _usesHaste = usesHaste;
        _rateScale = rateScale;
    }

    private SimulationContext? _fight;

    public bool Roll(Hero hero, SimulationContext ctx, EnemyTarget? target = null)
    {
        if (_fight != ctx)
        {
            LastProcAttemptTime = SimTime.Zero;
            _lastProc = SimTime.Zero;
            _procced = false;
            _fight = ctx;
        }
        var now = ctx.CurrentTime;
        var secondsSinceRoll = (now - LastProcAttemptTime).TotalSeconds;
        var secondsSinceProc = Math.Min((now - _lastProc).TotalSeconds, LongestDroughtSeconds);
        LastProcAttemptTime = now;

        var rate = BasePpm * (_rateScale?.Invoke(now) ?? 1.0) * (_usesHaste ? 1.0 + hero.GetHaste(now) : 1.0);
        var drought = Math.Max(1.0, DroughtSlope * rate * secondsSinceProc - DroughtOffset);
        var chance = drought * secondsSinceRoll / SimTime.SecondsPerMinute * rate;
        if (!_procced) chance = Math.Max(chance, rate / FirstProcFloorDivisor);

        var procced = ctx.Outcomes.RollProc(ProcKey, Math.Clamp(chance, 0.0, 1.0), ctx, target);
        if (procced)
        {
            _lastProc = now;
            _procced = true;
        }
        return procced;
    }
}
