using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Engine;

public sealed class DamagePatternRun
{
    private readonly SimulationContext _ctx;
    private readonly DamagePattern _pattern;
    private readonly DifficultyLevel _difficulty;
    private readonly Func<IncomingHitPhase, bool> _active;
    private readonly Func<IncomingHitPhase, EnemyTarget?> _enemy;
    private readonly List<Line> _lines;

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

    public int Kinds => _lines.Count;

    public void Update()
    {
        foreach (var line in _lines) line.Update();
    }

    private double SpreadOf(IncomingHitKind kind) => kind.Spread ?? _pattern.Spread;

    private SimTime RolledInterval(IncomingHitKind kind) =>
        SimTime.FromSeconds(kind.Interval * (kind.IntervalSigma is { } sigma
            ? IncomingRolls.LogNormal(_ctx.PartyRng, sigma)
            : IncomingRolls.Spread(_ctx.PartyRng, kind.IntervalSpread ?? _pattern.IntervalSpread)));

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
        var raw = kind.Amount * _difficulty.Damage * _pattern.Scale * enemy.DamageScale(_ctx.CurrentTime)
            * _ctx.Outcomes.RollIncomingSpread(SpreadOf(kind), _ctx);
        _ctx.DealDamageTo(member, new IncomingHit(enemy, DamagePattern.AbilityId, kind.Name, raw, kind.School, kind.Flags, periodic, kind.TallyName));
    }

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
                for (var i = 0; i < kind.Count && pool.Count > 0; i++)
                {
                    var pick = Math.Min(pool.Count - 1, (int)(_ctx.PartyRng.NextDouble() * pool.Count));
                    picked.Add(pool[pick]);
                    pool.RemoveAt(pick);
                }
                break;
        }
        return picked;
    }

    private sealed class Line(DamagePatternRun run, IncomingHitKind kind)
    {
        private readonly record struct MemberDot(SimTime Ends, ScheduledEvent Tick);

        public readonly IncomingHitKind Kind = kind;
        private ScheduledEvent? _due;
        private SimTime? _left;
        private readonly Dictionary<PartyMember, MemberDot> _dots = new(ReferenceEqualityComparer.Instance);

        public void Update()
        {
            var ctx = run._ctx;
            var active = run._active(Kind.Phase);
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

        private void Event(SimulationContext ctx)
        {
            run.Cast(this);
            for (var i = 1; i < Kind.Burst; i++) ctx.Schedule(SimTime.FromSeconds(i * Kind.BurstGap), _ => run.Cast(this), Kind.Name);
            var next = run.RolledInterval(Kind);
            if (run._active(Kind.Phase)) _due = ctx.Schedule(next, Event, Kind.Name);
            else
            {
                _due = null;
                _left = next;
            }
        }

        public void Apply(PartyMember member)
        {
            var ctx = run._ctx;
            var ends = ctx.CurrentTime + SimTime.FromSeconds(Kind.Duration);
            if (_dots.TryGetValue(member, out var dot) && dot.Tick.IsPending)
            {
                _dots[member] = new MemberDot(ends, dot.Tick);
                return;
            }
            _dots[member] = new MemberDot(ends, ctx.Schedule(SimTime.FromSeconds(Kind.Period), c => Tick(c, member), Kind.Name));
        }

        private void Tick(SimulationContext ctx, PartyMember member)
        {
            var (ends, _) = _dots[member];
            if (member.Health.IsDead || ctx.CurrentTime > ends + SimTime.FromMilliseconds(1))
            {
                _dots.Remove(member);
                return;
            }
            if (run._enemy(Kind.Phase) is { } enemy) run.Hit(Kind, enemy, member, periodic: true);
            var next = ctx.CurrentTime + SimTime.FromSeconds(Kind.Period);
            if (next > ends + SimTime.FromMilliseconds(1) || member.Health.IsDead) _dots.Remove(member);
            else _dots[member] = new MemberDot(ends, ctx.ScheduleAt(next, c => Tick(c, member), Kind.Name));
        }
    }
}
