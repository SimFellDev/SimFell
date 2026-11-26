namespace FellowshipSim.Core.Customization;

/// <summary>
/// A repeating effect on the hero that starts at the first event it can matter at, not at the fight's start. Each event on the
/// queue is a decision point of the hero's action list, so a gem power that heals or shields a hero that takes no damage would
/// move the hero's own rolls: this chain stays off the queue until the hero's health is in play (a hit, a loss). It runs on the
/// grid of the fight's start: <see cref="Period"/> after the start, twice that after it, and so on.
/// </summary>
public sealed class GridChain
{
    private readonly Action<SimulationContext, double> _run;
    private readonly string _name;
    private readonly bool _runsAtWindowStart;
    private SimulationContext? _started;

    /// <param name="periodSeconds">The seconds between runs.</param>
    /// <param name="run">The run, with the seconds into the window it is in (0 on the grid's time).</param>
    /// <param name="name">The queue's label of the events.</param>
    /// <param name="runsAtWindowStart">True when the window that holds the start has run at its start already (it runs at the start of the chain, with the seconds elapsed).</param>
    public GridChain(Hero hero, double periodSeconds, Action<SimulationContext, double> run, string name, bool runsAtWindowStart)
    {
        Period = periodSeconds;
        _run = run;
        _name = name;
        _runsAtWindowStart = runsAtWindowStart;
        hero.FightBegun += _ => _started = null;
    }

    public double Period { get; }

    /// <summary>Starts the chain in the fight of <paramref name="ctx"/>; a chain already started in it stays.</summary>
    public void Start(SimulationContext ctx)
    {
        if (ReferenceEquals(_started, ctx)) return;
        _started = ctx;
        long period = SimTime.FromSeconds(Period).Milliseconds;
        long now = ctx.CurrentTime.Milliseconds;
        long window = now / period * period;
        long next;
        if (_runsAtWindowStart)
        {
            _run(ctx, (now - window) / 1000.0);
            next = window + period;
        }
        else next = now == window && now > 0 ? now : window + period;
        ctx.ScheduleAt(SimTime.FromMilliseconds(next), c => Run(c, ctx), _name);
    }

    private void Run(SimulationContext c, SimulationContext fight)
    {
        if (!ReferenceEquals(_started, fight)) return;
        _run(c, 0.0);
        c.ScheduleAt(c.CurrentTime + SimTime.FromSeconds(Period), x => Run(x, fight), _name);
    }
}
