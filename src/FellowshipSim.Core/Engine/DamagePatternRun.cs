using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// A fight's <see cref="DamagePattern"/> in progress (<see cref="DamagePatternHits.BeginTraining"/>, or a dungeon fight's): each kind's events, its casts on
/// the members of its target, and its damage over time on each member.
/// <list type="bullet">
/// <item>A kind's events run while its phase is active (<see cref="Update"/>). Outside it, the time to its next event waits:
/// the event comes that much later in the kind's next active time, so a kind has one event an interval of active time. The
/// first event is <see cref="IncomingHitKind.First"/> seconds of active time in, or one rolled interval.</item>
/// <item>A burst's casts after its first and a damage over time's ticks come at their times; a cast outside the kind's
/// phase hits no one.</item>
/// <item>A pick of members, every spread roll and every log-normal interval roll is on <see cref="SimulationContext.PartyRng"/>.</item>
/// <item>A hit goes to a picked member that takes damage (<see cref="PartyMember.TakesDamage"/>), so in a tank's sim a pick
/// of another member hits no one.</item>
/// </list>
/// </summary>
public sealed class DamagePatternRun
{
    private readonly SimulationContext _ctx;
    private readonly DamagePattern _pattern;
    private readonly DifficultyLevel _difficulty;
    private readonly Func<IncomingHitPhase, bool> _active;
    private readonly Func<IncomingHitPhase, EnemyTarget?> _enemy;
    private readonly List<Line> _lines;

    /// <summary>
    /// The run of <paramref name="pattern"/> at <paramref name="difficulty"/>: <paramref name="active"/> tells whether a phase is
    /// active now, and <paramref name="enemy"/> gives the enemy of a hit of a phase (null for none, which leaves the hit out).
    /// </summary>
    public DamagePatternRun(SimulationContext ctx, DamagePattern pattern, DifficultyLevel difficulty, Func<IncomingHitPhase, bool> active,
        Func<IncomingHitPhase, EnemyTarget?> enemy)
    {
        _ctx = ctx;
        _pattern = pattern;
        _difficulty = difficulty;
        _active = active;
        _enemy = enemy;
        _lines = [.. pattern.Kinds.Where(k => k.Amount * pattern.Scale > 0 && k.Interval > 0).Select(k => new Line(this, k))];
    }

    /// <summary>The kinds that hit: those with an amount, a scale and an interval above 0.</summary>
    public int Kinds => _lines.Count;

    /// <summary>Starts each kind whose phase is now active and pauses each whose phase is not.</summary>
    public void Update()
    {
        foreach (var line in _lines) line.Update();
    }

    private double SpreadOf(IncomingHitKind kind) => kind.Spread ?? _pattern.Spread;

    private SimTime RolledInterval(IncomingHitKind kind) =>
        SimTime.FromSeconds(kind.Interval * (kind.IntervalSigma is { } sigma
            ? IncomingRolls.LogNormal(_ctx.PartyRng, sigma)
            : IncomingRolls.Spread(_ctx.PartyRng, kind.IntervalSpread ?? _pattern.IntervalSpread)));

    // One cast of the kind: its members, then each one's hit or damage over time.
    private void Cast(Line line)
    {
        var kind = line.Kind;
        if (!_active(kind.Phase) || _enemy(kind.Phase) is not { } enemy) return;
        foreach (var member in Members(kind))
        {
            if (!member.TakesDamage || member.Health.IsDead) continue;
            if (kind.Periodic) line.Apply(member);
            else Hit(kind, enemy, member, periodic: false);
        }
    }

    private void Hit(IncomingHitKind kind, EnemyTarget enemy, PartyMember member, bool periodic)
    {
        double raw = kind.Amount * _difficulty.Damage * _pattern.Scale * enemy.DamageScale(_ctx.CurrentTime)
            * _ctx.Outcomes.RollIncomingSpread(SpreadOf(kind), _ctx);
        _ctx.DealDamageTo(member, new IncomingHit(enemy, DamagePattern.AbilityId, kind.Name, raw, kind.School, kind.Flags, periodic));
    }

    // The members a cast picks.
    private List<PartyMember> Members(IncomingHitKind kind)
    {
        var party = _ctx.Party;
        var picked = new List<PartyMember>();
        switch (kind.Target)
        {
            case IncomingHitTarget.Tank:
                if (_ctx.HeroMember.Spec.Role == Role.Tank)
                {
                    if (!_ctx.HeroMember.Health.IsDead) picked.Add(_ctx.HeroMember);
                    break;
                }
                foreach (var member in party)
                {
                    if (member.IsHero || member.Health.IsDead || member.Spec.Role != Role.Tank) continue;
                    picked.Add(member);
                    break;
                }
                break;
            case IncomingHitTarget.All:
                foreach (var member in party) if (!member.Health.IsDead) picked.Add(member);
                break;
            default:
                var pool = new List<PartyMember>();
                foreach (var member in party)
                {
                    if (member.Health.IsDead || (kind.Target == IncomingHitTarget.NotTank && member.Spec.Role == Role.Tank)) continue;
                    pool.Add(member);
                }
                for (int i = 0; i < kind.Count && pool.Count > 0; i++)
                {
                    int pick = Math.Min(pool.Count - 1, (int)(_ctx.PartyRng.NextDouble() * pool.Count));
                    picked.Add(pool[pick]);
                    pool.RemoveAt(pick);
                }
                break;
        }
        return picked;
    }

    /// <summary>One kind's schedule: its next event, the active time to it while paused, and its damage over time on each member.</summary>
    private sealed class Line(DamagePatternRun run, IncomingHitKind kind)
    {
        public readonly IncomingHitKind Kind = kind;
        private ScheduledEvent? _due;
        // The active time to the next event while the kind is paused; null before its first.
        private SimTime? _left;
        private readonly Dictionary<PartyMember, (SimTime Ends, ScheduledEvent Tick)> _dots = new(ReferenceEqualityComparer.Instance);

        public void Update()
        {
            var ctx = run._ctx;
            bool active = run._active(Kind.Phase);
            if (active && _due is not { IsPending: true })
            {
                var wait = _left ?? (Kind.First is { } first ? SimTime.FromSeconds(first) : run.RolledInterval(Kind));
                _left = null;
                _due = ctx.Schedule(wait, Event, Kind.Name);
            }
            else if (!active && _due is { IsPending: true } due)
            {
                _left = due.Time - ctx.CurrentTime;
                due.Cancel();
                _due = null;
            }
        }

        // An event: its burst of casts, then the next event one rolled interval of active time later.
        private void Event(SimulationContext ctx)
        {
            run.Cast(this);
            for (int i = 1; i < Kind.Burst; i++) ctx.Schedule(SimTime.FromSeconds(i * Kind.BurstGap), _ => run.Cast(this), Kind.Name);
            var next = run.RolledInterval(Kind);
            // A cast that ended the phase (a wipe) leaves the next event waiting.
            if (run._active(Kind.Phase)) _due = ctx.Schedule(next, Event, Kind.Name);
            else
            {
                _due = null;
                _left = next;
            }
        }

        // The damage over time on a member: a new one ticks from now, one the member has runs a duration from now.
        public void Apply(PartyMember member)
        {
            var ctx = run._ctx;
            var ends = ctx.CurrentTime + SimTime.FromSeconds(Kind.Duration);
            if (_dots.TryGetValue(member, out var dot) && dot.Tick.IsPending)
            {
                _dots[member] = (ends, dot.Tick);
                return;
            }
            _dots[member] = (ends, ctx.Schedule(SimTime.FromSeconds(Kind.Period), c => Tick(c, member), Kind.Name));
        }

        private void Tick(SimulationContext ctx, PartyMember member)
        {
            var (ends, _) = _dots[member];
            // A tick a millisecond past the end is the last: SimTime has whole milliseconds.
            if (member.Health.IsDead || ctx.CurrentTime > ends + SimTime.FromMilliseconds(1))
            {
                _dots.Remove(member);
                return;
            }
            if (run._enemy(Kind.Phase) is { } enemy) run.Hit(Kind, enemy, member, periodic: true);
            var next = ctx.CurrentTime + SimTime.FromSeconds(Kind.Period);
            if (next > ends + SimTime.FromMilliseconds(1) || member.Health.IsDead) _dots.Remove(member);
            else _dots[member] = (ends, ctx.ScheduleAt(next, c => Tick(c, member), Kind.Name));
        }
    }
}
