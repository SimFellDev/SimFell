namespace FellowshipSim.Engine.Replay;

public sealed class FreeDiceOutcomeSource : RandomOutcomeSource
{
    private readonly SimulationRng _rng;
    private readonly double[] _castTimes;
    private readonly HashSet<EnemyInstance>[] _engaged;
    private readonly ReplayOptions _options;
    private readonly HitLedger _groups;
    private readonly ReplayScript _script;

    private sealed record Engagement(double[] CastTimes, HashSet<EnemyInstance>[] Engaged);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, Engagement> Engagements = new();

    public FreeDiceOutcomeSource(ReplayScript script, SimulationRng rng, ReplayOptions options) : base(rng)
    {
        _rng = rng;
        _options = options;
        _script = script;
        _groups = new HitLedger(script.Observations.Damage);
        (_castTimes, _engaged) = Engagements.GetValue(script, BuildEngagement);
        _hitsByKey = HitsByKey.GetValue(script, s => s.Observations.Damage.OrderBy(d => d.Time)
            .GroupBy(d => new LogIdUnit(d.AbilityId, d.Target)).ToDictionary(g => g.Key, g => g.ToList()));
        _demise = Demises.GetValue(script, s => s.Commands.Where(c => c.Kind == CommandKind.EnemyDemise && c.Enemy != null)
            .GroupBy(c => new UnitRef(c.Enemy!.Id, c.Enemy.Instance)).ToDictionary(g => g.Key, g => g.Max(c => c.Time)));
        (_healsByKey, _absorbsByKey) = MemberEvents.GetValue(script, s => new MemberLog(
            s.Observations.Heals.Where(h => h.Source == s.Player.Id).GroupBy(h => new AbilityTarget(h.AbilityId, h.Target))
                .ToDictionary(g => g.Key, g => g.OrderBy(h => h.Time).ToList()),
            s.Observations.Absorbs.Where(a => a.Source == s.Player.Id && a.Type is LogAuraType.ApplyBuff or LogAuraType.RefreshBuff).GroupBy(a => new AbilityTarget(a.AbilityId, a.Target))
                .ToDictionary(g => g.Key, g => g.Select(a => a.Time).Order().ToList())));
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, MemberLog> MemberEvents = new();

    private sealed record MemberLog(Dictionary<AbilityTarget, List<LogHeal>> Heals, Dictionary<AbilityTarget, List<double>> Absorbs);
    private readonly Dictionary<AbilityTarget, List<LogHeal>> _healsByKey;
    private readonly Dictionary<AbilityTarget, List<double>> _absorbsByKey;
    private readonly HashSet<LogHeal> _claimedHeals = new(ReferenceEqualityComparer.Instance);

    internal IReadOnlyDictionary<PartyMember, int> MemberIds { get; set; } = new Dictionary<PartyMember, int>();

    public override IReadOnlyList<PartyMember> SelectMembers(int healLogId, IReadOnlyList<PartyMember> candidates, double members, SimulationContext ctx)
    {
        var selected = new List<PartyMember>();
        var now = ctx.CurrentTime.TotalSeconds;
        var window = _options.HealMatchSeconds;
        foreach (var member in candidates)
        {
            if (member.Health.IsDead || !MemberIds.TryGetValue(member, out var target)) continue;
            if (_healsByKey.TryGetValue(new AbilityTarget(healLogId, target), out var list))
            {
                foreach (var logged in list)
                {
                    if (logged.Time < now - window || _claimedHeals.Contains(logged)) continue;
                    if (logged.Time > now + window) break;
                    _claimedHeals.Add(logged);
                    selected.Add(member);
                    break;
                }
            }
            else if (_absorbsByKey.TryGetValue(new AbilityTarget(healLogId, target), out var applied) && applied.Any(t => t >= now - window && t <= now + window))
            {
                selected.Add(member);
            }
        }
        return selected.Count > 0 ? selected : base.SelectMembers(healLogId, candidates, members, ctx);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, Dictionary<UnitRef, double>> Demises = new();
    private readonly Dictionary<UnitRef, double> _demise;

    public override HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx)
    {
        if (hit.Target is { } enemy && HitsNothing(hit.AbilityId, new UnitRef(enemy.Id, enemy.InstanceId), ctx.CurrentTime.TotalSeconds))
        {
            return new HitOutcome(false, Missed: true);
        }
        return base.ResolveHit(hit, ctx);
    }

    private bool HitsNothing(int damageLogId, UnitRef target, double now)
    {
        if (_options.UnmatchedHitsMissIds.Contains(damageLogId))
        {
            return !ClaimLogHit(damageLogId, target, now - _options.HitEarlySeconds, now + _options.LateSecondsOf(damageLogId));
        }
        return _options.MissHitsOnDyingTargets && _demise.TryGetValue(target, out var died)
            && died >= now - _options.SameTickSeconds && died <= now + _options.DefaultTravelSeconds + PeriodicEffect.ServerFrameSeconds
            && !HasLogHit(damageLogId, target, now - _options.HitEarlySeconds, died + PeriodicEffect.ServerFrameSeconds);
    }

    private readonly HashSet<LogDamage> _landed = new();

    private bool ClaimLogHit(int damageLogId, UnitRef target, double from, double to)
    {
        if (!_hitsByKey.TryGetValue(new LogIdUnit(damageLogId, target), out var hits)) return false;
        foreach (var logged in hits)
        {
            if (logged.Time > to) return false;
            if (logged.Time >= from && _landed.Add(logged)) return true;
        }
        return false;
    }

    private bool HasLogHit(int damageLogId, UnitRef target, double from, double to)
    {
        if (!_hitsByKey.TryGetValue(new LogIdUnit(damageLogId, target), out var hits)) return false;
        foreach (var logged in hits)
        {
            if (logged.Time > to) return false;
            if (logged.Time >= from) return true;
        }
        return false;
    }

    private static Engagement BuildEngagement(ReplayScript script)
    {
        var castTimes = script.Commands.Where(c => c.IsPlayerAction).Select(c => c.Time).Distinct().Order().ToArray();
        var engaged = new HashSet<EnemyInstance>[Math.Max(1, castTimes.Length)];
        for (var i = 0; i < engaged.Length; i++) engaged[i] = new HashSet<EnemyInstance>();
        foreach (var hit in script.Observations.Damage)
        {
            engaged[Window(castTimes, engaged.Length, hit.Time)].Add(new EnemyInstance(hit.Target.Id, hit.Target.Instance));
        }
        return new Engagement(castTimes, engaged);
    }

    private int Window(double time) => Window(_castTimes, _engaged.Length, time);

    private static int Window(double[] castTimes, int windows, double time)
    {
        var window = Array.BinarySearch(castTimes, time);
        if (window < 0) window = ~window - 1;
        return Math.Clamp(window, 0, windows - 1);
    }

    private List<EnemyTarget> Engaged(IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx)
    {
        var engaged = _engaged[Window(ctx.CurrentTime.TotalSeconds)];
        var list = new List<EnemyTarget>(Math.Min(candidates.Count, engaged.Count));
        for (var i = 0; i < candidates.Count; i++)
        {
            if (engaged.Contains(new EnemyInstance(candidates[i].Id, candidates[i].InstanceId))) list.Add(candidates[i]);
        }
        return list;
    }

    public override IReadOnlyList<EnemyTarget> SelectTargets(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx)
    {
        if (_groups.ClaimGroup(damageLogId, ctx.CurrentTime.TotalSeconds, _options, ctx.CurrentTickFraction) is { } group)
        {
            var struck = new List<EnemyTarget>(group.Count);
            foreach (var unit in group)
            {
                if (ctx.FindEnemy(unit.Id, unit.Instance) is { } enemy) struck.Add(enemy);
            }
            if (struck.Count > 0) return struck;
        }
        return Engaged(candidates, ctx);
    }

    private readonly Dictionary<int, LoggedApplications> _applications = new();

    public override IReadOnlyList<EnemyTarget> SelectApplicationTargets(int effectLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx)
    {
        if (!_applications.TryGetValue(effectLogId, out var lines)) _applications[effectLogId] = lines = new LoggedApplications(_script, effectLogId);
        return lines.Enemies(ctx, _options);
    }

    public override EnemyTarget? ChooseTarget(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx, EnemyTarget? preferred = null)
    {
        if (preferred != null) return preferred;
        var engaged = Engaged(candidates, ctx);
        return engaged.Count == 0 ? null : engaged[(int)(_rng.NextDouble() * engaged.Count) % engaged.Count];
    }

    public const double LoggedHitWindowSeconds = 0.1;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, Dictionary<LogIdUnit, List<LogDamage>>> HitsByKey = new();
    private readonly Dictionary<LogIdUnit, List<LogDamage>> _hitsByKey;
    private readonly HashSet<LogDamage> _taken = new();

    public override double LoggedHitAmount(int damageLogId, EnemyTarget target, SimulationContext ctx)
    {
        if (!_hitsByKey.TryGetValue(new LogIdUnit(damageLogId, new UnitRef(target.Id, target.InstanceId)), out var hits)) return 0.0;
        var now = ctx.CurrentTime.TotalSeconds;
        LogDamage? best = null;
        foreach (var logged in hits)
        {
            if (logged.Time < now - LoggedHitWindowSeconds || _taken.Contains(logged)) continue;
            if (logged.Time > now + LoggedHitWindowSeconds) break;
            if (best == null || Math.Abs(logged.Time - now) < Math.Abs(best.Time - now)) best = logged;
        }
        if (best == null) return 0.0;
        _taken.Add(best);
        return best.UnblockedAmount;
    }
}
