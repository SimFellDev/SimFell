namespace FellowshipSim.Core.Customization;

public sealed class GridChain
{
    private readonly Action<SimulationContext, double> _run;
    private readonly string _name;
    private readonly bool _runsAtWindowStart;
    private SimulationContext? _started;

    public GridChain(Hero hero, double periodSeconds, Action<SimulationContext, double> run, string name, bool runsAtWindowStart)
    {
        Period = periodSeconds;
        _run = run;
        _name = name;
        _runsAtWindowStart = runsAtWindowStart;
        hero.FightBegun += _ => _started = null;
    }

    public double Period { get; internal set; }

    public void Start(SimulationContext ctx)
    {
        if (ReferenceEquals(_started, ctx)) return;
        _started = ctx;
        var period = SimTime.FromSeconds(Period).Milliseconds;
        var now = ctx.CurrentTime.Milliseconds;
        var window = now / period * period;
        long next;
        if (_runsAtWindowStart)
        {
            _run(ctx, (now - window) / SimTime.MillisecondsPerSecond);
            next = window + period;
        }
        else next = now == window && now > 0 ? now : window + period;
        ctx.ScheduleAt(SimTime.FromMilliseconds(next), c => Run(c, ctx), _name);
    }

    private void Run(SimulationContext ctx, SimulationContext fight)
    {
        if (!ReferenceEquals(_started, fight)) return;
        _run(ctx, 0.0);
        ctx.ScheduleAt(ctx.CurrentTime + SimTime.FromSeconds(Period), x => Run(x, fight), _name);
    }
}
