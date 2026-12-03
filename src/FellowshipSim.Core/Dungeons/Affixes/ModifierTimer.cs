namespace FellowshipSim.Core.Dungeons.Affixes;

internal sealed class ModifierTimer
{
    public const double BossWindowWaitSeconds = 12.4;

    private readonly AffixRun _run;
    private readonly double _min, _max;
    private readonly bool _paused;
    private readonly Action<SimulationContext> _trigger;
    private double _left;
    private SimTime _since;
    private ScheduledEvent? _due, _window;
    private bool _combatEnded;

    public ModifierTimer(AffixRun run, double min, double max, bool paused, Action<SimulationContext> trigger)
    {
        _run = run;
        _min = min;
        _max = max;
        _paused = paused;
        _trigger = trigger;
        run.CombatChanged += Changed;
        run.Ended += _ => Stop();
        Draw(run.Context);
        Resume(run.Context);
    }

    public bool Paused => _paused;

    private bool Stopped => _paused && _combatEnded && !_run.InCombat;

    private void Draw(SimulationContext ctx) => _left = _min + ctx.Outcomes.RollDelay(_max - _min, ctx);

    private void Changed(SimulationContext ctx)
    {
        if (!_run.InCombat) _combatEnded = true;
        if (!_paused) return;
        if (Stopped && _due is { } due)
        {
            due.Cancel();
            _due = null;
            _left -= (ctx.CurrentTime - _since).TotalSeconds;
        }
        else if (!Stopped && _due == null && _window == null) Resume(ctx);
    }

    private void Resume(SimulationContext ctx)
    {
        _since = ctx.CurrentTime;
        _due = ctx.Schedule(SimTime.FromSeconds(Math.Max(0, _left)), Due, "Dungeon modifier");
    }

    private void Due(SimulationContext ctx)
    {
        _due = null;
        if (!_run.BossFight)
        {
            Fire(ctx);
            return;
        }
        _window = ctx.Schedule(SimTime.FromSeconds(BossWindowWaitSeconds), c =>
        {
            _window = null;
            if (_run.BossFight) Fire(c);
            else Next(c);
        }, "Boss modifier window");
        _run.BossChanged += BossEnd;
    }

    private void BossEnd(SimulationContext ctx)
    {
        if (_window is not { } window || _run.BossFight) return;
        window.Cancel();
        _window = null;
        _run.BossChanged -= BossEnd;
        Next(ctx);
    }

    private void Fire(SimulationContext ctx)
    {
        _run.BossChanged -= BossEnd;
        _trigger(ctx);
        Next(ctx);
    }

    private void Next(SimulationContext ctx)
    {
        _run.BossChanged -= BossEnd;
        Draw(ctx);
        if (!Stopped) Resume(ctx);
    }

    private void Stop()
    {
        _due?.Cancel();
        _window?.Cancel();
    }
}
