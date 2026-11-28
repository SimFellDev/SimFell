namespace FellowshipSim.Engine.Replay;

/// <summary>
/// Free dice for a replay: the engine rolls its own crits, procs and damage spread, but where everyone stands comes from
/// the log. A hit that strikes several enemies strikes the enemies of the log's group of its damage ID that an exact
/// replay would pair it with (<see cref="HitLedger.ClaimGroup"/>), as an exact replay strikes them. Without such a group,
/// and for a hit that picks its own target, it reaches the enemies the player was fighting: those the log shows the
/// player hitting (with anything) between the latest cast and the next one.
/// </summary>
public sealed class FreeDiceOutcomeSource : RandomOutcomeSource
{
    private readonly SimulationRng _rng;
    private readonly double[] _castTimes;
    private readonly HashSet<(int Id, int Instance)>[] _engaged;
    private readonly ReplayOptions _options;
    private readonly HitLedger _groups;
    private readonly ReplayScript _script;

    /// <summary>The script's cast times and the enemies engaged in each window between them. Runs only read it.</summary>
    private sealed record Engagement(double[] CastTimes, HashSet<(int Id, int Instance)>[] Engaged);

    // Built once per script: free dice runs one script many times, on several threads.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, Engagement> Engagements = new();

    public FreeDiceOutcomeSource(ReplayScript script, SimulationRng rng, ReplayOptions options) : base(rng)
    {
        _rng = rng;
        _options = options;
        _script = script;
        // Each run claims the log's groups afresh.
        _groups = new HitLedger(script.Observations.Damage);
        (_castTimes, _engaged) = Engagements.GetValue(script, BuildEngagement);
        _hitsByKey = HitsByKey.GetValue(script, s => s.Observations.Damage.OrderBy(d => d.Time)
            .GroupBy(d => (d.AbilityId, d.Target)).ToDictionary(g => g.Key, g => g.ToList()));
        _demise = Demises.GetValue(script, s => s.Commands.Where(c => c.Kind == CommandKind.EnemyDemise && c.Enemy != null)
            .GroupBy(c => new UnitRef(c.Enemy!.Id, c.Enemy.Instance)).ToDictionary(g => g.Key, g => g.Max(c => c.Time)));
        (_healsByKey, _absorbsByKey) = MemberEvents.GetValue(script, s => new MemberLog(
            s.Observations.Heals.Where(h => h.Source == s.Player.Id).GroupBy(h => (h.AbilityId, h.Target))
                .ToDictionary(g => g.Key, g => g.OrderBy(h => h.Time).ToList()),
            s.Observations.Absorbs.Where(a => a.Source == s.Player.Id && a.Type is "applybuff" or "refreshbuff").GroupBy(a => (a.AbilityId, a.Target))
                .ToDictionary(g => g.Key, g => g.Select(a => a.Time).Order().ToList())));
    }

    // The hero's heals and absorb applications by ID and member, built once per script.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, MemberLog> MemberEvents = new();

    private sealed record MemberLog(Dictionary<(int AbilityId, int Target), List<LogHeal>> Heals, Dictionary<(int AbilityId, int Target), List<double>> Absorbs);
    private readonly Dictionary<(int AbilityId, int Target), List<LogHeal>> _healsByKey;
    private readonly Dictionary<(int AbilityId, int Target), List<double>> _absorbsByKey;
    private readonly HashSet<LogHeal> _claimedHeals = new(ReferenceEqualityComparer.Instance);

    /// <summary>The actor ID of each party member (the replay's party).</summary>
    internal IReadOnlyDictionary<PartyMember, int> MemberIds { get; set; } = new Dictionary<PartyMember, int>();

    /// <summary>
    /// The members of an area heal or absorb are the members the log's events of its ID name now, as in an exact replay
    /// (<see cref="LogOutcomeSource.SelectMembers"/>): who stands in the heal is a position, not a roll. Each member takes one
    /// unclaimed log heal. With no log event of the ID now, the members are a sim's draw.
    /// </summary>
    public override IReadOnlyList<PartyMember> SelectMembers(int healLogId, IReadOnlyList<PartyMember> candidates, double members, SimulationContext ctx)
    {
        var selected = new List<PartyMember>();
        double now = ctx.CurrentTime.TotalSeconds, window = _options.HealMatchSeconds;
        foreach (var member in candidates)
        {
            if (member.Health.IsDead || !MemberIds.TryGetValue(member, out int target)) continue;
            if (_healsByKey.TryGetValue((healLogId, target), out var list))
            {
                foreach (var h in list)
                {
                    if (h.Time < now - window || _claimedHeals.Contains(h)) continue;
                    if (h.Time > now + window) break;
                    _claimedHeals.Add(h);
                    selected.Add(member);
                    break;
                }
            }
            else if (_absorbsByKey.TryGetValue((healLogId, target), out var applied) && applied.Any(t => t >= now - window && t <= now + window))
            {
                selected.Add(member);
            }
        }
        return selected.Count > 0 ? selected : base.SelectMembers(healLogId, candidates, members, ctx);
    }

    // Each enemy's demise in the log, built once per script.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, Dictionary<UnitRef, double>> Demises = new();
    private readonly Dictionary<UnitRef, double> _demise;

    /// <summary>
    /// A hit the log shows landing nowhere hits nothing, as in an exact replay (<see cref="LogOutcomeSource.ResolveHit"/>):
    /// a hit with an ID of <see cref="ReplayOptions.UnmatchedHitsMissIds"/> with no log hit of its ID on its target from
    /// <see cref="ReplayOptions.HitEarlySeconds"/> before to its late window after, and a hit at an enemy that dies in the
    /// log within <see cref="ReplayOptions.DefaultTravelSeconds"/> with no log hit of its ID on it from
    /// <see cref="ReplayOptions.HitEarlySeconds"/> before to the demise. Free dice lands a hit at its release, so the log's
    /// travel is the window. Combat logs (WcTBrQNX46m9axqP fight 7 @ 87.646, Aeona): a Time Shard cast at an enemy that dies
    /// 0.467 s later has no hit, and The Vehement's counter does not count it.
    /// </summary>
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
            // Each landing takes its log hit, so one log hit lands one cast.
            return !ClaimLogHit(damageLogId, target, now - _options.HitEarlySeconds, now + _options.LateSecondsOf(damageLogId));
        }
        return _options.MissHitsOnDyingTargets && _demise.TryGetValue(target, out double died)
            && died >= now - _options.SameTickSeconds && died <= now + _options.DefaultTravelSeconds + PeriodicEffect.ServerFrameSeconds
            && !HasLogHit(damageLogId, target, now - _options.HitEarlySeconds, died + PeriodicEffect.ServerFrameSeconds);
    }

    private readonly HashSet<LogDamage> _landed = new();

    private bool ClaimLogHit(int damageLogId, UnitRef target, double from, double to)
    {
        if (!_hitsByKey.TryGetValue((damageLogId, target), out var hits)) return false;
        foreach (var h in hits)
        {
            if (h.Time > to) return false;
            if (h.Time >= from && _landed.Add(h)) return true;
        }
        return false;
    }

    private bool HasLogHit(int damageLogId, UnitRef target, double from, double to)
    {
        if (!_hitsByKey.TryGetValue((damageLogId, target), out var hits)) return false;
        foreach (var h in hits)
        {
            if (h.Time > to) return false;
            if (h.Time >= from) return true;
        }
        return false;
    }

    private static Engagement BuildEngagement(ReplayScript script)
    {
        var castTimes = script.Commands.Where(c => c.IsPlayerAction).Select(c => c.Time).Distinct().Order().ToArray();
        // Window i runs from cast i to cast i + 1; window 0 also covers anything before the first cast.
        var engaged = new HashSet<(int Id, int Instance)>[Math.Max(1, castTimes.Length)];
        for (int i = 0; i < engaged.Length; i++) engaged[i] = new HashSet<(int Id, int Instance)>();
        foreach (var hit in script.Observations.Damage)
        {
            engaged[Window(castTimes, engaged.Length, hit.Time)].Add((hit.Target.Id, hit.Target.Instance));
        }
        return new Engagement(castTimes, engaged);
    }

    private int Window(double time) => Window(_castTimes, _engaged.Length, time);

    private static int Window(double[] castTimes, int windows, double time)
    {
        int i = Array.BinarySearch(castTimes, time);
        if (i < 0) i = ~i - 1;
        return Math.Clamp(i, 0, windows - 1);
    }

    private List<EnemyTarget> Engaged(IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx)
    {
        var engaged = _engaged[Window(ctx.CurrentTime.TotalSeconds)];
        var list = new List<EnemyTarget>(Math.Min(candidates.Count, engaged.Count));
        for (int i = 0; i < candidates.Count; i++)
        {
            if (engaged.Contains((candidates[i].Id, candidates[i].InstanceId))) list.Add(candidates[i]);
        }
        return list;
    }

    public override IReadOnlyList<EnemyTarget> SelectTargets(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx)
    {
        // Combat logs (3ZFzwxmn4JaYqR12 fight 3 @ 43.322, Aeona): The Vehement's eruption lands with Time Shard, 0.2 s after
        // the cast in the log and at the cast in free dice. The next cast follows 1 ms later, so the cast's window has 6
        // enemies engaged and the log's eruption 23.
        if (_groups.ClaimGroup(damageLogId, ctx.CurrentTime.TotalSeconds, _options, ctx.CurrentTickFraction) is { } group)
        {
            // The group's enemies, as an exact replay strikes them (LogOutcomeSource.SelectTargets): the engine's candidates
            // can leave out enemies the log's hit struck (3ZFzwxmn4JaYqR12 fight 3 @ 17.29, Xavian: Omnistrike's area
            // holds 17 of the log's 20).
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

    /// <summary>
    /// The enemies the log's application lines of the effect name now, as in an exact replay
    /// (<see cref="LogOutcomeSource.SelectApplicationTargets"/>): where the enemies stand is the log's.
    /// </summary>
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

    /// <summary>How far from now a defensive proc's log hit may be (a defensive proc fires at its log proof).</summary>
    public const double LoggedHitWindowSeconds = 0.1;

    // The script's hits by damage ID and enemy, in time order, built once per script.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, Dictionary<(int Id, UnitRef Target), List<LogDamage>>> HitsByKey = new();
    private readonly Dictionary<(int Id, UnitRef Target), List<LogDamage>> _hitsByKey;
    private readonly HashSet<LogDamage> _taken = new();

    /// <summary>The amount of the nearest log hit with the ID on the enemy, untaken, within <see cref="LoggedHitWindowSeconds"/> (0 without one).</summary>
    public override double LoggedHitAmount(int damageLogId, EnemyTarget target, SimulationContext ctx)
    {
        if (!_hitsByKey.TryGetValue((damageLogId, new UnitRef(target.Id, target.InstanceId)), out var hits)) return 0.0;
        double now = ctx.CurrentTime.TotalSeconds;
        LogDamage? best = null;
        foreach (var h in hits)
        {
            if (h.Time < now - LoggedHitWindowSeconds || _taken.Contains(h)) continue;
            if (h.Time > now + LoggedHitWindowSeconds) break;
            if (best == null || Math.Abs(h.Time - now) < Math.Abs(best.Time - now)) best = h;
        }
        if (best == null) return 0.0;
        _taken.Add(best);
        return best.UnblockedAmount;
    }
}
