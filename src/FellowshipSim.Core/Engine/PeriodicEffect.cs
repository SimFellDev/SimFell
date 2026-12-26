namespace FellowshipSim.Core.Engine;

public sealed class PeriodicEffect
{
    private const int EndEvents = 2;

    private const double LeastPartialTickSeconds = 1e-6;

    private readonly List<ScheduledEvent> _events;
    private readonly Action<SimulationContext, double> _onTick;
    private readonly Action<SimulationContext, bool>? _onEnd;
    private readonly Hero? _hastedBy;

    private PeriodicEffect(string name, SimTime start, SimTime end, double periodSeconds,
        Action<SimulationContext, double> onTick, Action<SimulationContext, bool>? onEnd, Hero source, int damageLogId,
        EnemyTarget? target, Hero? hastedBy, int events)
    {
        _events = new List<ScheduledEvent>(Math.Min(events, SimulationKernel.MostGuardedEvents));
        Name = name;
        Start = start;
        End = end;
        Period = periodSeconds;
        _onTick = onTick;
        _onEnd = onEnd;
        Source = source;
        DamageLogId = damageLogId;
        Target = target;
        _hastedBy = hastedBy;
        LastTickTime = start;
    }

    public string Name { get; }
    public SimTime Start { get; }
    public SimTime End { get; private set; }
    public double Period { get; private set; }
    public int TicksFired { get; private set; }
    public bool IsActive { get; private set; } = true;

    public Hero Source { get; }
    public int DamageLogId { get; }
    public EnemyTarget? Target { get; }
    public bool TicksAfterTargetDies { get; set; }
    public SimTime LastTickTime { get; private set; }

    public double PeriodSecondsAt(SimTime now) => _hastedBy == null ? Period : Period / (1.0 + _hastedBy.GetHaste(now));

    public event Action<SimulationContext, PeriodicEffect, SimTime>? TickPredicted;

    public event Action<SimulationContext, PeriodicEffect>? Ended;

    public const double ServerFrameSeconds = 1.0 / 30.0;

    public const double MinHastedPartialTickSeconds = 0.1;

    private HastedTimer? _nextHastedTick;

    public HastedTimer? PeriodTimer => _nextHastedTick;

    private int _slotCount;
    private int _slotOffset;
    private double _partialFraction;
    private int _nextSlot;
    private SimTime _lastScheduled;
    private Action<SimulationContext>? _fireSlot;

    private ScheduledEvent? _movedTick;

    private void Track(ScheduledEvent scheduledEvent)
    {
        if (_fireSlot == null && _events.Count == _events.Capacity) _events.RemoveAll(static e => !e.IsPending);
        _events.Add(scheduledEvent);
    }

    private void AddMovedTick(ScheduledEvent tick)
    {
        Track(tick);
        _movedTick = tick;
    }

    public static PeriodicEffect Begin(
        SimulationContext ctx,
        string name,
        double durationSeconds,
        double periodSeconds,
        bool tickOnStart,
        bool partialFinalTick,
        Action<SimulationContext, double> onTick,
        Action<SimulationContext, bool>? onEnd = null,
        double tickDelaySeconds = 0.0,
        int damageLogId = 0,
        EnemyTarget? target = null,
        double minPartialSeconds = ServerFrameSeconds)
    {
        if (periodSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(periodSeconds));

        var start = ctx.CurrentTime;
        var end = start + SimTime.FromSeconds(durationSeconds);
        var fullTicks = (int)Math.Floor((durationSeconds + Tolerance.Rounding) / periodSeconds);
        var firstTick = tickOnStart && tickDelaySeconds > 0 ? 0 : 1;
        var remainder = durationSeconds - fullTicks * periodSeconds;
        var partial = partialFinalTick && remainder >= Math.Max(minPartialSeconds, LeastPartialTickSeconds);
        var tickNow = tickOnStart && tickDelaySeconds <= 0;
        var events = Math.Max(0, fullTicks - firstTick + 1) + (partial ? 1 : 0) + 1 + (damageLogId != 0 ? 1 : 0);
        var effect = new PeriodicEffect(name, start, end, periodSeconds, onTick, onEnd, ctx.Player, damageLogId, target, hastedBy: null,
            events);
        if (damageLogId != 0)
        {
            effect.BeginSlots(ctx, fullTicks, firstTick, remainder, partial, tickNow, durationSeconds, tickDelaySeconds);
            return effect;
        }

        Action<SimulationContext> fullTick = c => effect.Tick(c, 1.0);
        for (var k = firstTick; k <= fullTicks; k++)
        {
            var at = start + SimTime.FromSeconds(Math.Min(k * periodSeconds + tickDelaySeconds, durationSeconds));
            effect._events.Add(ctx.Kernel.ScheduleAt(at, fullTick, name));
        }

        if (partial)
        {
            var fraction = remainder / periodSeconds;
            effect._events.Add(ctx.Kernel.ScheduleAt(end, c => effect.Tick(c, fraction), name));
        }

        effect._events.Add(ctx.Kernel.ScheduleAt(end, c => effect.Finish(c, clipped: false), name));

        if (tickNow)
        {
            effect.Tick(ctx, 1.0);
        }

        return effect;
    }

    private void BeginSlots(SimulationContext ctx, int fullTicks, int firstTick, double remainder, bool partial, bool tickNow,
        double durationSeconds, double tickDelaySeconds)
    {
        _slotOffset = tickNow ? 1 : 0;
        _slotCount = _slotOffset + Math.Max(0, fullTicks - firstTick + 1) + (partial ? 1 : 0);
        _partialFraction = partial ? remainder / Period : 0.0;
        _lastScheduled = Start;
        _fireSlot = FireSlot;
        for (var k = firstTick; k <= fullTicks; k++)
        {
            var at = Start + SimTime.FromSeconds(Math.Min(k * Period + tickDelaySeconds, durationSeconds));
            _events.Add(ctx.Kernel.ScheduleAt(at, _fireSlot, Name));
        }
        if (partial) _events.Add(ctx.Kernel.ScheduleAt(End, _fireSlot, Name));
        _events.Add(ctx.Kernel.ScheduleAt(End, FinishAtEnd, Name));
        if (_slotCount > 0) AskSlot(ctx, 0);
    }

    private ScheduledEvent? SlotEvent(int slot) => slot < _slotOffset ? null : _events[slot - _slotOffset];

    private SimTime SlotTime(int slot) => SlotEvent(slot)?.Time ?? Start;

    private void AskSlot(SimulationContext ctx, int slot)
    {
        var scheduled = SlotTime(slot);
        var fraction = slot == _slotCount - 1 && _partialFraction > 0 ? _partialFraction : 1.0;
        var at = AskTick(ctx, scheduled, fraction);
        TickPredicted?.Invoke(ctx, this, SimTime.FromMilliseconds(scheduled.Milliseconds + LastTickTime.Milliseconds - _lastScheduled.Milliseconds));
        if (slot + 1 < _slotCount && at >= SlotTime(slot + 1)) at = scheduled;
        var original = SlotEvent(slot);
        if (at == scheduled)
        {
            if (original == null) FireSlot(ctx);
            return;
        }
        original?.Cancel();
        AddMovedTick(ctx.ScheduleAt(at, _fireSlot!, Name));
    }

    private void FireSlot(SimulationContext ctx)
    {
        if (!IsActive) return;
        var slot = _nextSlot++;
        LastTickTime = ctx.CurrentTime;
        _lastScheduled = SlotTime(slot);
        Tick(ctx, slot == _slotCount - 1 && _partialFraction > 0 ? _partialFraction : 1.0);
        if (IsActive && _nextSlot < _slotCount) AskSlot(ctx, _nextSlot);
    }

    private void FinishAtEnd(SimulationContext ctx)
    {
        if (_movedTick is { IsPending: true } moved && moved.Time >= ctx.CurrentTime)
        {
            _events.Add(ctx.ScheduleAt(moved.Time, FinishAtEnd, Name));
            return;
        }
        Finish(ctx, clipped: false);
    }

    private SimTime AskTick(SimulationContext ctx, SimTime scheduled, double fraction)
    {
        var outer = ctx.CurrentPeriodicEffect;
        ctx.CurrentPeriodicEffect = this;
        try { return ctx.Outcomes.TickAt(new TickRequest(Source, Target, DamageLogId, Name, scheduled, fraction), ctx); }
        finally { ctx.CurrentPeriodicEffect = outer; }
    }

    public static PeriodicEffect BeginHasted(
        SimulationContext ctx,
        Hero hero,
        string name,
        double durationSeconds,
        double basePeriodSeconds,
        bool tickOnStart,
        bool partialFinalTick,
        Action<SimulationContext, double> onTick,
        Action<SimulationContext, bool>? onEnd = null,
        bool retimeOnHasteChange = true,
        int damageLogId = 0,
        EnemyTarget? target = null,
        bool damageOverTime = false)
    {
        if (damageOverTime && damageLogId == 0) throw new ArgumentException("A damage over time needs its damage log ID.", nameof(damageLogId));
        if (basePeriodSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(basePeriodSeconds));

        var start = ctx.CurrentTime;
        var nominalEnd = start + SimTime.FromSeconds(durationSeconds);
        var end = nominalEnd + SimTime.FromSeconds(AuraContainer.ExpiryLagSeconds);
        var events = EndEvents + (retimeOnHasteChange || damageOverTime ? 0 : (int)Math.Ceiling(durationSeconds / basePeriodSeconds));
        var effect = new PeriodicEffect(name, start, end, basePeriodSeconds, onTick, onEnd, hero, damageLogId, target, hastedBy: hero,
            events);
        var lastTick = start;
        Action<SimulationContext>? fire = null;
        Action<SimulationContext>? fireMoved = null;
        Action<SimulationContext>? predict = null;
        Action<SimulationContext>? periodTick = null;
        Action<SimulationContext>? askPeriodTick = null;

        void Fire(SimulationContext context)
        {
            if (context.CurrentTime > nominalEnd || !effect.IsActive) return;
            effect.TickPredicted?.Invoke(context, effect, context.CurrentTime);
            FireTick(context);
        }

        void FireTick(SimulationContext context)
        {
            if (context.CurrentTime > nominalEnd || !effect.IsActive) return;
            lastTick = context.CurrentTime;
            effect.LastTickTime = lastTick;
            effect.Tick(context, 1.0);
            if (effect.IsActive) ScheduleNext(context);
        }

        void Predict(SimulationContext context)
        {
            if (effect.IsActive) effect.TickPredicted?.Invoke(context, effect, context.CurrentTime);
        }

        var tickMoved = false;
        HastedTimer? predictor = null;
        void PeriodTick(SimulationContext context)
        {
            if (context.CurrentTime > nominalEnd || !effect.IsActive) return;
            if (!tickMoved) effect.TickPredicted?.Invoke(context, effect, context.CurrentTime);
            tickMoved = false;
            lastTick = context.CurrentTime;
            effect.LastTickTime = lastTick;
            effect.Tick(context, 1.0);
        }

        void AskPeriodTick(SimulationContext context)
        {
            if (!effect.IsActive || effect._nextHastedTick is not { IsActive: true } timer) return;
            var due = timer.DueTime;
            var at = effect.AskTick(context, due, 1.0);
            if (at == due) return;
            tickMoved = true;
            if (timer.RepeatPending) effect.TickPredicted?.Invoke(context, effect, due);
            else predictor = HastedTimer.Start(context, hero, basePeriodSeconds, predict ??= Predict, name);
            timer.MoveNextTick(at);
        }

        void ScheduleNext(SimulationContext context)
        {
            fire ??= Fire;
            if (damageOverTime)
            {
                if (effect._nextHastedTick is { IsActive: true }) return;
                effect._nextHastedTick = HastedTimer.StartPeriod(context, hero, basePeriodSeconds, periodTick ??= PeriodTick, name, damageLogId,
                    askPeriodTick ??= AskPeriodTick);
                AskPeriodTick(context);
                return;
            }
            if (retimeOnHasteChange)
            {
                var timer = HastedTimer.Start(context, hero, basePeriodSeconds, fire, name);
                effect._nextHastedTick = timer;
                if (damageLogId == 0) return;
                var due = timer.DueTime;
                var at = effect.AskTick(context, due, 1.0);
                if (at == due) return;
                timer.Cancel();
                effect._nextHastedTick = HastedTimer.Start(context, hero, basePeriodSeconds, predict ??= Predict, name);
                effect.AddMovedTick(context.ScheduleAt(at, fireMoved ??= FireTick, name));
                return;
            }
            var next = context.CurrentTime + SimTime.FromSeconds(basePeriodSeconds / (1.0 + hero.GetHaste(context.CurrentTime)));
            if (damageLogId != 0)
            {
                var at = effect.AskTick(context, next, 1.0);
                if (at != next)
                {
                    effect.Track(context.Kernel.ScheduleAt(next, predict ??= Predict, name));
                    effect.AddMovedTick(context.ScheduleAt(at, fireMoved ??= FireTick, name));
                    return;
                }
            }
            effect.Track(context.Kernel.ScheduleAt(next, fire, name));
        }

        var partial = 0.0;
        var deferred = false;
        ScheduledEvent? durationEvent = null;
        ScheduledEvent? endEvent = null;
        void DurationRunsOut(SimulationContext context)
        {
            if (!effect.IsActive) return;
            var timer = effect._nextHastedTick;
            if (!deferred && timer is { IsActive: true } && timer.DueTime <= context.CurrentTime)
            {
                deferred = true;
                durationEvent = context.Kernel.ScheduleAt(context.CurrentTime, DurationRunsOut, name);
                effect.Track(durationEvent.Value);
                return;
            }
            deferred = false;
            var fraction = timer is { IsActive: true } ? timer.ElapsedBaseSeconds / basePeriodSeconds : 0.0;
            var elapsed = damageOverTime && timer is { IsActive: true }
                ? timer.ElapsedBaseSeconds / (1.0 + hero.GetHaste(context.CurrentTime))
                : (context.CurrentTime - lastTick).TotalSeconds;
            timer?.Cancel();
            if (partialFinalTick && fraction > 0 && elapsed >= MinHastedPartialTickSeconds - Tolerance.Comparison)
            {
                partial = Math.Min(fraction, 1.0);
            }
        }
        Action<SimulationContext>? finishAfterPartial = null;
        void EndFrame(SimulationContext context)
        {
            if (!effect.IsActive) return;
            if (partial > 0)
            {
                var fraction = partial;
                partial = 0.0;
                if (damageLogId != 0)
                {
                    var at = effect.AskTick(context, context.CurrentTime, fraction);
                    effect.TickPredicted?.Invoke(context, effect, context.CurrentTime);
                    if (at != context.CurrentTime)
                    {
                        finishAfterPartial = cc =>
                        {
                            if (!effect.IsActive) return;
                            effect.LastTickTime = cc.CurrentTime;
                            effect.Tick(cc, fraction);
                            effect.Finish(cc, clipped: false);
                        };
                        effect.Track(context.ScheduleAt(at, finishAfterPartial, name));
                        return;
                    }
                }
                effect.LastTickTime = context.CurrentTime;
                effect.Tick(context, fraction);
            }
            if (effect._movedTick is { IsPending: true } moved && moved.Time >= context.CurrentTime)
            {
                effect.Track(context.ScheduleAt(moved.Time, cc => effect.Finish(cc, clipped: false), name));
                return;
            }
            effect.Finish(context, clipped: false);
        }
        void ScheduleEnd(SimulationContext context)
        {
            durationEvent?.Cancel();
            endEvent?.Cancel();
            deferred = false;
            durationEvent = context.Kernel.ScheduleAt(nominalEnd, DurationRunsOut, name);
            effect.Track(durationEvent.Value);
            endEvent = context.Kernel.ScheduleAt(end, EndFrame, name);
            effect.Track(endEvent.Value);
        }
        ScheduleEnd(ctx);
        effect._refresh = (c, seconds) =>
        {
            nominalEnd = c.CurrentTime + SimTime.FromSeconds(seconds);
            end = nominalEnd + SimTime.FromSeconds(AuraContainer.ExpiryLagSeconds);
            effect.End = end;
            ScheduleEnd(c);
        };
        effect._changePeriod = seconds =>
        {
            basePeriodSeconds = seconds;
            effect.Period = seconds;
            effect._nextHastedTick?.ChangeBaseSeconds(seconds);
            predictor?.ChangeBaseSeconds(seconds);
        };

        if (tickOnStart)
        {
            var at = damageLogId == 0 ? start : effect.AskTick(ctx, start, 1.0);
            if (at == start)
            {
                effect.TickPredicted?.Invoke(ctx, effect, start);
                effect.Tick(ctx, 1.0);
            }
            else
            {
                effect.TickPredicted?.Invoke(ctx, effect, start);
                effect.AddMovedTick(ctx.ScheduleAt(at, fireMoved ??= FireTick, name));
                return effect;
            }
        }
        if (effect.IsActive) ScheduleNext(ctx);
        return effect;
    }

    private Action<SimulationContext, double>? _refresh;
    private Action<double>? _changePeriod;

    public void ChangePeriod(double basePeriodSeconds) => _changePeriod?.Invoke(basePeriodSeconds);

    public bool Refresh(SimulationContext ctx, double durationSeconds)
    {
        if (!IsActive || _refresh == null || ctx.CurrentTime >= End - SimTime.FromSeconds(AuraContainer.ExpiryLagSeconds)) return false;
        _refresh(ctx, durationSeconds);
        return true;
    }

    public void Stop(SimulationContext ctx)
    {
        if (!IsActive) return;
        Finish(ctx, clipped: true);
    }

    private void Tick(SimulationContext ctx, double fraction)
    {
        if (!IsActive) return;
        TicksFired++;
        ctx.CurrentTickFraction = fraction;
        var outer = ctx.CurrentPeriodicEffect;
        ctx.CurrentPeriodicEffect = this;
        try { _onTick(ctx, fraction); }
        finally
        {
            ctx.CurrentTickFraction = 1.0;
            ctx.CurrentPeriodicEffect = outer;
        }
    }

    private void Finish(SimulationContext ctx, bool clipped)
    {
        if (!IsActive) return;
        IsActive = false;
        _nextHastedTick?.Cancel();
        foreach (var scheduledEvent in _events) scheduledEvent.Cancel();
        _onEnd?.Invoke(ctx, clipped);
        Ended?.Invoke(ctx, this);
    }
}
