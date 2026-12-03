namespace FellowshipSim.Engine.Replay;

public sealed class LogOutcomeSource : IOutcomeSource
{
    private readonly ReplayOptions _options;
    private readonly HitLedger _hits;
    private readonly ReplayVerifier _verifier;
    private readonly List<LogAura> _playerAuraEvents;
    private readonly HashSet<int> _playerAuraIds;
    private readonly HashSet<LogAura> _claimedAuraEvidence = new();
    private readonly HashSet<LogDamage> _claimedDamageEvidence = new();

    private (int LogId, UnitRef Enemy, double Time)? _proofEnemy;

    private readonly ReplayScript _script;
    private readonly Dictionary<int, LoggedApplications> _applications = new();

    public IReadOnlyList<EnemyTarget> SelectApplicationTargets(int effectLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx)
    {
        if (!_applications.TryGetValue(effectLogId, out var lines)) _applications[effectLogId] = lines = new LoggedApplications(_script, effectLogId);
        return lines.Enemies(ctx, _options);
    }

    public LogOutcomeSource(ReplayScript script, ReplayOptions options, HitLedger hits, ReplayVerifier verifier)
    {
        _script = script;
        _options = options;
        _hits = hits;
        _verifier = verifier;
        if (options.FreeDiceSeed.HasValue)
        {
            _playerAuraEvents = [];
            _playerAuraIds = [];
            return;
        }
        _playerAuraEvents = script.Observations.Auras
            .Where(a => a.Target.Id == script.Player.Id && a.Source.Id == script.Player.Id)
            .OrderBy(a => a.Time)
            .ToList();
        _playerAuraIds = _playerAuraEvents.Select(a => a.AbilityId).ToHashSet();
        _resourceReadings = script.Observations.Resources.OrderBy(r => r.Time).ToList();
        foreach (var group in script.Observations.Auras
                     .Where(a => a.Source.Id == script.Player.Id && a.Target.Id != script.Player.Id)
                     .GroupBy(a => (a.AbilityId, a.Target)))
        {
            _enemyDebuffApplications[group.Key] = group.Where(a => a.Type is "applydebuff" or "refreshdebuff").OrderBy(a => a.Time).ToList();
            (_enemyStackGains[group.Key], _enemyStackLosses[group.Key]) = ProcEvidence.StackChanges(group);
        }
        foreach (var group in script.Observations.Absorbs
                     .Where(a => a.Source == script.Player.Id && a.Type is "applybuff" or "refreshbuff")
                     .GroupBy(a => (a.AbilityId, a.Target)))
        {
            _absorbsByKey[group.Key] = group.Select(a => a.Time).OrderBy(t => t).ToList();
        }
        foreach (var c in script.Commands.Where(c => c.Kind == CommandKind.EnemyDemise && c.Enemy != null))
        {
            _demise[new UnitRef(c.Enemy!.Id, c.Enemy.Instance)] = c.Time;
        }
    }

    private readonly Dictionary<UnitRef, double> _demise = new();
    private readonly Dictionary<(int AbilityId, int Target), List<double>> _absorbsByKey = new();
    private readonly Dictionary<(int LogId, UnitRef Target), List<(LogAura Event, int Added)>> _enemyStackGains = new();
    private readonly Dictionary<(int LogId, UnitRef Target), List<LogAura>> _enemyDebuffApplications = new();
    private readonly HashSet<LogAura> _claimedDebuffApplications = new();

    private bool ClaimEnemyDebuffEvidence(ProcEvidence.Evidence evidence, double now, EnemyTarget? target)
    {
        if (target == null || !_enemyDebuffApplications.TryGetValue((evidence.LogId, new UnitRef(target.Id, target.InstanceId)), out var applied)) return false;
        double from = now + evidence.MinDelaySeconds - _options.SameTickSeconds, to = now + evidence.DelaySeconds + _options.SameTickSeconds;
        foreach (var a in applied)
        {
            if (a.Time < from || _claimedDebuffApplications.Contains(a)) continue;
            if (a.Time > to) break;
            _claimedDebuffApplications.Add(a);
            return true;
        }
        return false;
    }
    private readonly Dictionary<(int LogId, UnitRef Target), List<double>> _enemyStackLosses = new();

    private bool LostStackAt(int logId, UnitRef target, double time) =>
        _enemyStackLosses.TryGetValue((logId, target), out var losses) && losses.Any(t => Math.Abs(t - time) <= _options.SameTickSeconds);
    private readonly HashSet<LogAura> _claimedStackEvidence = new();
    private const double StackEvidenceWindowSeconds = 0.1;

    public int MissedHits { get; private set; }

    public Dictionary<string, ProcRollStats> ProcStats { get; } = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<EnemyTarget> SelectTargets(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx)
    {
        IReadOnlyList<UnitRef>? group;
        if (LogTimedTick(damageLogId, ctx) is { } ticks)
        {
            group = ticks.Group;
            ticks.Group = null;
            if (group == null) return candidates;
        }
        else group = _hits.ClaimGroup(damageLogId, ctx.CurrentTime.TotalSeconds, _options, ctx.CurrentTickFraction);
        if (group == null)
        {
            _verifier.Report(ctx, IssueCategory.Hits, IssueEntity.Damage(damageLogId, damageLogId.ToString()), $"Engine multi-target hit {damageLogId} at {ctx.CurrentTime} has no log hits", $"extra engine multi-target hit: {damageLogId}");
            return Array.Empty<EnemyTarget>();
        }
        var targets = new List<EnemyTarget>();
        foreach (var unit in group)
        {
            var enemy = ctx.FindEnemy(unit.Id, unit.Instance);
            if (enemy != null) targets.Add(enemy);
        }
        return targets;
    }

    public EnemyTarget? ChooseTarget(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx, EnemyTarget? preferred = null)
    {
        if (LogTimedTick(damageLogId, ctx) is { } ticks)
        {
            var group = ticks.Group;
            ticks.Group = null;
            var fallback = preferred ?? (candidates.Count > 0 ? candidates[0] : null);
            return group is [var reserved, ..] ? ctx.FindEnemy(reserved.Id, reserved.Instance) ?? fallback : fallback;
        }
        if (_proofEnemy is { } proof)
        {
            _proofEnemy = null;
            if (proof.LogId == damageLogId && proof.Time == ctx.CurrentTime.TotalSeconds
                && ctx.FindEnemy(proof.Enemy.Id, proof.Enemy.Instance) is { } proven) return proven;
        }
        if (preferred != null)
        {
            double now = ctx.CurrentTime.TotalSeconds;
            var unitRef = new UnitRef(preferred.Id, preferred.InstanceId);
            if (_hits.HasUnclaimed(damageLogId, unitRef, now - PeriodicEffect.ServerFrameSeconds, now + PeriodicEffect.ServerFrameSeconds)) return preferred;
            var next = _hits.NextUnclaimedTarget(damageLogId, now, _options, prefer: unitRef);
            return (next == null ? null : ctx.FindEnemy(next.Id, next.Instance)) ?? preferred;
        }
        var current = ctx.Player.CurrentTarget;
        var avoid = current == null ? null : new UnitRef(current.Id, current.InstanceId);
        var unit = _hits.NextUnclaimedTarget(damageLogId, ctx.CurrentTime.TotalSeconds, _options, avoid);
        var enemy = unit == null ? null : ctx.FindEnemy(unit.Id, unit.Instance);
        return enemy ?? (candidates.Count > 0 ? candidates[0] : null);
    }

    private EffectTicks? LogTimedTick(int damageLogId, SimulationContext ctx) =>
        ctx.CurrentPeriodicEffect is { } effect && effect.DamageLogId == damageLogId && _ticks.TryGetValue(effect, out var ticks) ? ticks : null;

    public HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx)
    {
        var target = hit.Target == null ? null : new UnitRef(hit.Target.Id, hit.Target.InstanceId);
        double now = ctx.CurrentTime.TotalSeconds;
        bool tickHit = LogTimedTick(hit.AbilityId, ctx) != null;
        var match = target == null ? null : _hits.Match(hit.AbilityId, target, now, _options, ctx.CurrentPeriodicEffect, reservedOnly: tickHit);
        if (match != null) _hits.RecordTravel(hit.AbilityId, match.Time - now);

        if (match == null && target != null && (_options.UnmatchedHitsMissIds.Contains(hit.AbilityId)
            || (_options.MissHitsOnDyingTargets && _demise.TryGetValue(target, out var died)
                && died >= now - _options.SameTickSeconds && died <= now + _hits.LongestTravelSeconds(hit.AbilityId, _options) + PeriodicEffect.ServerFrameSeconds)))
        {
            MissedHits++;
            return new HitOutcome(false, SimTime.Zero, 1.0, null, Missed: true);
        }

        if (match == null)
        {
            _verifier.EngineHitWithoutLogHit(ctx, hit);
            return new HitOutcome(false, SimTime.Zero, 1.0, null, Missed: true);
        }

        var delay = SimTime.FromSeconds(Math.Max(0.0, match.Time - now));
        return new HitOutcome(match.Crit, delay, 1.0, new LogMatch(now, match));
    }

    public double Land(in HitRequest landed, HitOutcome outcome, SimulationContext ctx)
    {
        var match = (LogMatch)outcome.Token!;
        _verifier.CheckHit(ctx, landed, match.Log, match.ReleasedAt);
        return match.Log.DealtAmount;
    }

    private sealed record LogMatch(double ReleasedAt, LogDamage Log);

    public void HitFinished(SimulationContext ctx) { }

    public SimTime ReactionDelay(ReactionHold hold, ReactionDelays reactions, SimulationContext ctx) => SimTime.Zero;

    public double LoggedHitAmount(int damageLogId, EnemyTarget target, SimulationContext ctx) =>
        _hits.Next(damageLogId, new UnitRef(target.Id, target.InstanceId), ctx.CurrentTime.TotalSeconds, _options)?.UnblockedAmount ?? 0.0;

    internal LogHitTaken? HitTaken { get; set; }

    public IncomingHitOutcome ResolveIncomingHit(in IncomingHit hit, PartyMember member, in IncomingHitChances chances, SimulationContext ctx) =>
        HitTaken is { } logged ? IncomingOutcomes.FromHitType(logged.HitType) : IncomingRolls.Outcome(ctx.PartyRng, chances);

    public double RollIncomingSpread(double spread, SimulationContext ctx) => HitTaken != null ? 1.0 : IncomingRolls.Spread(ctx.PartyRng, spread);

    internal IReadOnlyDictionary<PartyMember, int> HealTargetIds { get; set; } = new Dictionary<PartyMember, int>();

    internal IReadOnlyList<LogHeal> LogHeals
    {
        get => _logHeals;
        set
        {
            _logHeals = value;
            _healsByKey = value.GroupBy(h => (h.AbilityId, h.Target)).ToDictionary(g => g.Key, g => g.OrderBy(h => h.Time).ToList());
        }
    }

    private IReadOnlyList<LogHeal> _logHeals = [];
    private Dictionary<(int AbilityId, int Target), List<LogHeal>> _healsByKey = new();
    private readonly HashSet<LogHeal> _claimedHeals = new(ReferenceEqualityComparer.Instance);
    private (HealRequest Request, LogHeal? Log) _lastHeal;

    public HealOutcome ResolveHeal(in HealRequest heal, SimulationContext ctx)
    {
        LogHeal? match = null;
        if (heal.AbilityId > 0 && HealTargetIds.TryGetValue(heal.Member, out int target)
            && _healsByKey.TryGetValue((heal.AbilityId, target), out var list))
        {
            double now = ctx.CurrentTime.TotalSeconds;
            foreach (var h in list)
            {
                if (h.Time < now - _options.HealMatchSeconds || _claimedHeals.Contains(h)) continue;
                if (h.Time > now + _options.HealMatchSeconds) break;
                if (match == null || Math.Abs(h.Time - now) < Math.Abs(match.Time - now)) match = h;
            }
        }
        if (match != null) _claimedHeals.Add(match);
        _lastHeal = (heal, match);
        return new HealOutcome(heal.CanCrit && match?.Crit == true, 1.0);
    }

    public IReadOnlyList<PartyMember> SelectMembers(int healLogId, IReadOnlyList<PartyMember> candidates, double members, SimulationContext ctx)
    {
        var selected = new List<PartyMember>();
        double now = ctx.CurrentTime.TotalSeconds, window = _options.HealMatchSeconds;
        foreach (var member in candidates)
        {
            if (member.Health.IsDead || !HealTargetIds.TryGetValue(member, out int target)) continue;
            if (_healsByKey.TryGetValue((healLogId, target), out var list))
            {
                foreach (var h in list)
                {
                    if (h.Time < now - window || _claimedHeals.Contains(h)) continue;
                    if (h.Time > now + window) break;
                    selected.Add(member);
                    break;
                }
            }
            else if (_absorbsByKey.TryGetValue((healLogId, target), out var applied)
                     && applied.Any(t => t >= now - window && t <= now + window))
            {
                selected.Add(member);
            }
        }
        return selected;
    }

    internal (HealRequest Request, LogHeal? Log) TakeHeal()
    {
        var last = _lastHeal;
        _lastHeal = default;
        return last;
    }

    internal Dictionary<int, bool>? AbsorbCrits { get; set; }

    public bool RollAbsorbCrit(Absorb absorb, double chance, SimulationContext ctx) =>
        AbsorbCrits != null && AbsorbCrits.TryGetValue(LogIds.Effect(absorb.EffectId), out bool crit)
            ? crit
            : chance > 0 && ctx.PartyRng.Roll(chance);

    private sealed class EffectTicks
    {
        public readonly LinkedList<double?> Reserved = new();
        public readonly Queue<SimTime> Predicted = new();
        public IReadOnlyList<UnitRef>? Group;
        public int ReservedCount;
        public int TicksFiredAtLastAsk = -1;
        public double? LastAt;
        public IReadOnlyList<UnitRef>? LastGroup;
    }

    private readonly Dictionary<PeriodicEffect, EffectTicks> _ticks = new(ReferenceEqualityComparer.Instance);

    public SimTime TickAt(in TickRequest tick, SimulationContext ctx)
    {
        if (ctx.CurrentPeriodicEffect is not { } effect) return tick.Scheduled;
        if (!_ticks.TryGetValue(effect, out var ticks))
        {
            _ticks[effect] = ticks = new EffectTicks();
            effect.TickPredicted += OnTickPredicted;
            effect.Ended += OnEffectEnded;
        }
        if (ticks.TicksFiredAtLastAsk == effect.TicksFired)
        {
            if (ticks.LastAt is { } later && tick.Target != null && tick.Fraction < 1.0 && later > tick.Scheduled.TotalSeconds + _options.TickTimeToleranceSeconds)
            {
                _hits.ReleaseTick(effect, later);
                ticks.ReservedCount--;
                ticks.LastAt = null;
            }
            if (ticks.LastAt is { } reservedAt)
            {
                ticks.Group = ticks.LastGroup;
                return SimTime.FromSeconds(reservedAt);
            }
            if (ticks.Reserved.Count > 0) ticks.Reserved.RemoveLast();
        }
        double scheduled = tick.Scheduled.TotalSeconds;
        double half = effect.PeriodSecondsAt(ctx.CurrentTime) / 2.0;
        double? at;
        if (tick.Target is { } enemy)
        {
            at = _hits.ReserveTick(tick.DamageLogId, new UnitRef(enemy.Id, enemy.InstanceId), scheduled, half, effect)?.Time;
            ticks.LastGroup = null;
        }
        else
        {
            var group = _hits.ReserveTickGroup(tick.DamageLogId, scheduled, half, _options, effect, tick.Fraction);
            ticks.Group = ticks.LastGroup = group?.Select(h => h.Target).Distinct().ToList();
            at = group?[0].Time;
        }
        ticks.TicksFiredAtLastAsk = effect.TicksFired;
        ticks.LastAt = at;
        if (at.HasValue) ticks.ReservedCount++;
        ticks.Reserved.AddLast(at);
        PairTicks(ctx, effect, ticks);
        return at is { } time ? SimTime.FromSeconds(time) : tick.Scheduled;
    }

    public double RollDuration(in EffectDurationRequest application, SimulationContext ctx)
    {
        double now = ctx.CurrentTime.TotalSeconds;
        if (_enemyDebuffApplications.TryGetValue((application.EffectLogId, new UnitRef(application.Target.Id, application.Target.InstanceId)), out var applied))
        {
            foreach (var a in applied)
            {
                if (a.Time < now - _options.SameTickSeconds || _claimedDurations.Contains(a)) continue;
                if (a.Time > now + _options.SameTickSeconds) break;
                if (a.DurationMs is not { } ms) continue;
                _claimedDurations.Add(a);
                return ms / 1000.0;
            }
        }
        return (application.MinSeconds + application.MaxSeconds) / 2.0;
    }

    private readonly HashSet<LogAura> _claimedDurations = new();

    public double RollDelay(double maxSeconds, SimulationContext ctx) => 0.0;

    private void OnTickPredicted(SimulationContext ctx, PeriodicEffect effect, SimTime predicted)
    {
        if (!_ticks.TryGetValue(effect, out var ticks)) return;
        ticks.Predicted.Enqueue(predicted);
        PairTicks(ctx, effect, ticks);
    }

    private void PairTicks(SimulationContext ctx, PeriodicEffect effect, EffectTicks ticks)
    {
        while (ticks.Reserved.Count > 0 && ticks.Predicted.Count > 0)
        {
            var reserved = ticks.Reserved.First!.Value;
            ticks.Reserved.RemoveFirst();
            var predicted = ticks.Predicted.Dequeue();
            if (reserved is { } logTime) _verifier.CheckTickTime(ctx, effect, predicted, logTime);
        }
    }

    private void OnEffectEnded(SimulationContext ctx, PeriodicEffect effect)
    {
        if (!_ticks.Remove(effect, out var ticks)) return;
        _hits.Release(effect);
        int reserved = ticks.ReservedCount - (ticks.TicksFiredAtLastAsk == effect.TicksFired && ticks.LastAt.HasValue ? 1 : 0);
        _verifier.CheckTickCount(ctx, effect, reserved);
    }

    public bool RollProc(string procKey, double chance, SimulationContext ctx, EnemyTarget? target = null)
    {
        if (!ProcStats.TryGetValue(procKey, out var stats))
        {
            stats = new ProcRollStats(procKey);
            ProcStats[procKey] = stats;
        }
        stats.Rolls++;
        stats.ExpectedProcs += Math.Clamp(chance, 0.0, 1.0);

        var evidence = ProcEvidence.For(procKey);
        if (evidence == null)
        {
            _verifier.Report(ctx, IssueCategory.Procs, IssueEntity.Proc(procKey), $"Proc '{procKey}' has no evidence listed in ProcEvidence; treated as not procced", $"proc without evidence: {procKey}");
            return false;
        }

        double now = ctx.CurrentTime.TotalSeconds;
        bool procced = evidence.Resource != null
            ? ClaimResourceEvidence(evidence, ctx)
            : evidence.EnemyDebuffApplied
            ? ClaimEnemyDebuffEvidence(evidence, now, target)
            : evidence.StackJump > 0
            ? ClaimStackEvidence(evidence.LogId, evidence.StackJump, now, target)
            : _playerAuraIds.Contains(evidence.LogId)
            ? ClaimAuraEvidence(evidence.LogId, now, evidence.NotCausedByAbilityId)
            : ClaimDamageEvidence(evidence, now, target);
        if (procced) stats.Procs++;
        _verifier.CheckProc(ctx, procKey, chance, procced, target);
        return procced;
    }

    private bool ClaimResourceEvidence(ProcEvidence.Evidence evidence, SimulationContext ctx)
    {
        if (!_resourceRises.TryGetValue(evidence, out var rises))
        {
            rises = ProcEvidence.ResourceRises(_resourceReadings, evidence, ctx.Player);
            _resourceRises[evidence] = rises;
        }
        double now = ctx.CurrentTime.TotalSeconds;
        double regenPerSecond = evidence.ResourceRegen?.Invoke(ctx.Player, ctx.CurrentTime) ?? 0.0;
        for (int i = 0; i < rises.Count; i++)
        {
            var rise = rises[i];
            if (rise.To < now - _options.SameTickSeconds) continue;
            if (rise.From > now + PeriodicEffect.ServerFrameSeconds) break;
            if (rise.FromCast && rise.From >= now) continue;
            int gains = ProcEvidence.ResourceGains(rise, evidence, regenPerSecond);
            int claimed = _claimedResourceRises.GetValueOrDefault((evidence, i));
            if (claimed >= gains) continue;
            _claimedResourceRises[(evidence, i)] = claimed + 1;
            return true;
        }
        return false;
    }

    private readonly List<LogResourceSnapshot> _resourceReadings = [];
    private readonly Dictionary<ProcEvidence.Evidence, List<ProcEvidence.ResourceRise>> _resourceRises = new();
    private readonly Dictionary<(ProcEvidence.Evidence, int), int> _claimedResourceRises = new();

    private bool ClaimStackEvidence(int logId, int jump, double now, EnemyTarget? target)
    {
        if (target == null || !_enemyStackGains.TryGetValue((logId, new UnitRef(target.Id, target.InstanceId)), out var gains)) return false;
        var gain = gains
            .Where(g => Math.Abs(g.Event.Time - now) <= StackEvidenceWindowSeconds && !_claimedStackEvidence.Contains(g.Event))
            .OrderBy(g => Math.Abs(g.Event.Time - now))
            .FirstOrDefault();
        if (gain.Event == null) return false;
        _claimedStackEvidence.Add(gain.Event);
        int added = gain.Added;
        if (added < jump)
        {
            foreach (var g in gains)
            {
                if (g.Event.Time != gain.Event.Time || _claimedStackEvidence.Contains(g.Event)) continue;
                _claimedStackEvidence.Add(g.Event);
                added += g.Added;
            }
        }
        return added >= jump;
    }

    private bool ClaimAuraEvidence(int logId, double now, int notCausedBy = 0)
    {
        foreach (var ev in _playerAuraEvents)
        {
            if (ev.Time < now - _options.ProcEarlySeconds) continue;
            if (ev.Time > now + _options.ProcAuraWindowSeconds) break;
            if (ev.AbilityId != logId || !ev.IsGain || _claimedAuraEvidence.Contains(ev)) continue;
            if (notCausedBy != 0 && ev.ExtraAbilityId == notCausedBy) continue;
            _claimedAuraEvidence.Add(ev);
            return true;
        }
        return false;
    }

    private bool ClaimDamageEvidence(ProcEvidence.Evidence evidence, double now, EnemyTarget? target)
    {
        bool Free(LogDamage h) => !_claimedDamageEvidence.Contains(h) && (evidence.HitTypes != null || !_hits.IsAccountedFor(h));
        int logId = evidence.LogId;
        var hit = _hits.Peek(logId, now + evidence.MinDelaySeconds - _options.SameTickSeconds, now + _options.SameTickSeconds + evidence.DelaySeconds,
            h => Free(h) && (evidence.HitTypes == null || (h.HitType is { } type && evidence.HitTypes.Contains(type)))
                 && (target == null || evidence.AnyEnemy || (h.Target.Id == target.Id && h.Target.Instance == target.InstanceId))
                 && (evidence.StackLossLogId == 0 || LostStackAt(evidence.StackLossLogId, h.Target, h.Time) == evidence.StackLoss)
                 && (evidence.QuietBeforeSeconds == 0.0 || _hits.Peek(logId, h.Time - evidence.QuietBeforeSeconds, h.Time - _options.SameTickSeconds, _ => true) == null));
        if (hit == null) return false;
        if (evidence.ReservesHit)
        {
            _hits.ReserveForMatch(hit);
            _claimedDamageEvidence.Add(hit);
            if (evidence.StrikesProofEnemy) _proofEnemy = (logId, hit.Target, now);
            return true;
        }
        if (evidence.EachHitProves)
        {
            _claimedDamageEvidence.Add(hit);
            return true;
        }
        foreach (var h in _hits.GroupOf(hit, _options)) _claimedDamageEvidence.Add(h);
        double previous = hit.Time;
        for (int k = 1; k <= evidence.FollowingHits; k++)
        {
            var following = _hits.Peek(logId, previous + 0.75 * evidence.FollowingSpacingSeconds - evidence.FollowingSlackSeconds,
                previous + 1.5 * evidence.FollowingSpacingSeconds + evidence.FollowingSlackSeconds, Free);
            if (following == null) break;
            _claimedDamageEvidence.Add(following);
            previous = following.Time;
        }
        return true;
    }
}

public sealed class HitLedger
{
    private readonly Dictionary<(int AbilityId, int TargetId, int Instance), List<LogDamage>> _byKey = new();
    private readonly Dictionary<int, List<LogDamage>> _byAbility = new();
    private readonly List<LogDamage> _all;
    private readonly HashSet<LogDamage> _matched = new();
    private readonly HashSet<LogDamage> _dealt = new();

    public HitLedger(IEnumerable<LogDamage> hits)
    {
        _all = hits.OrderBy(h => h.Time).ToList();
        foreach (var h in _all)
        {
            var key = (h.AbilityId, h.Target.Id, h.Target.Instance);
            if (!_byKey.TryGetValue(key, out var list)) _byKey[key] = list = new List<LogDamage>();
            list.Add(h);
            if (!_byAbility.TryGetValue(h.AbilityId, out var byAbility)) _byAbility[h.AbilityId] = byAbility = new List<LogDamage>();
            byAbility.Add(h);
        }
    }

    public IReadOnlyList<LogDamage> All => _all;

    public LogDamage? Next(int logId, UnitRef target, double engineTime, ReplayOptions options)
    {
        if (!_byKey.TryGetValue((logId, target.Id, target.Instance), out var list)) return null;
        foreach (var h in list)
        {
            if (h.Time < engineTime - options.HitEarlySeconds) continue;
            if (h.Time > engineTime + options.LateSecondsOf(logId)) break;
            if (_matched.Contains(h) || _dealt.Contains(h) || OwnedByOther(h, null)) continue;
            return h;
        }
        return null;
    }

    public LogDamage? Match(int logId, UnitRef target, double engineTime, ReplayOptions options, PeriodicEffect? owner = null,
        bool reservedOnly = false)
    {
        if (owner != null && _owned.TryGetValue(owner, out var owned))
        {
            LogDamage? best = null;
            foreach (var h in owned)
            {
                if (h.AbilityId != logId || h.Target != target || _matched.Contains(h) || _dealt.Contains(h)) continue;
                if (best == null || Math.Abs(h.Time - engineTime) < Math.Abs(best.Time - engineTime)) best = h;
            }
            if (best != null)
            {
                _matched.Add(best);
                return best;
            }
        }
        if (reservedOnly) return null;
        if (_reserved.TryGetValue((logId, target), out var queue))
        {
            while (queue.Count > 0)
            {
                var reserved = queue.Dequeue();
                if (reserved.Time < engineTime - options.HitEarlySeconds) continue;
                if (!_dealt.Contains(reserved) && _matched.Add(reserved)) return reserved;
            }
        }
        if (!_byKey.TryGetValue((logId, target.Id, target.Instance), out var list)) return null;
        foreach (var h in list)
        {
            if (h.Time < engineTime - options.HitEarlySeconds) continue;
            if (h.Time > engineTime + options.LateSecondsOf(logId)) break;
            if (_matched.Contains(h) || _dealt.Contains(h) || OwnedByOther(h, owner)) continue;
            _matched.Add(h);
            return h;
        }
        return null;
    }

    private readonly Dictionary<LogDamage, PeriodicEffect> _ownerOf = new();
    private readonly Dictionary<PeriodicEffect, List<LogDamage>> _owned = new(ReferenceEqualityComparer.Instance);

    private bool OwnedByOther(LogDamage h, PeriodicEffect? owner) =>
        _ownerOf.TryGetValue(h, out var o) && o != owner && o.IsActive;

    private bool FreeForTick(LogDamage h, PeriodicEffect owner) =>
        !_matched.Contains(h) && !_dealt.Contains(h) && !OwnedByOther(h, owner) && !(_ownerOf.TryGetValue(h, out var o) && o == owner);

    private void Own(LogDamage h, PeriodicEffect owner)
    {
        _ownerOf[h] = owner;
        if (!_owned.TryGetValue(owner, out var list)) _owned[owner] = list = new List<LogDamage>();
        list.Add(h);
    }

    public LogDamage? ReserveTick(int logId, UnitRef target, double scheduled, double halfWindow, PeriodicEffect owner)
    {
        if (!_byKey.TryGetValue((logId, target.Id, target.Instance), out var list)) return null;
        LogDamage? best = null;
        foreach (var h in list)
        {
            if (h.Time < scheduled - halfWindow) continue;
            if (h.Time > scheduled + halfWindow) break;
            if (!FreeForTick(h, owner)) continue;
            if (best == null || Math.Abs(h.Time - scheduled) < Math.Abs(best.Time - scheduled)) best = h;
        }
        if (best != null) Own(best, owner);
        return best;
    }

    public IReadOnlyList<LogDamage>? ReserveTickGroup(int logId, double scheduled, double halfWindow, ReplayOptions options, PeriodicEffect owner,
        double tickFraction = 1.0)
    {
        List<LogDamage>? best = null;
        double bestDistance = double.MaxValue;
        foreach (var group in Groups(logId, options))
        {
            var first = group[0];
            if (first.Time < scheduled - halfWindow) continue;
            if (first.Time > scheduled + halfWindow) break;
            if (_claimedGroups.Contains(first) || !group.All(h => FreeForTick(h, owner))) continue;
            double distance = Math.Abs(first.Time - scheduled);
            bool looksPartial = GroupRatio(group, options) < options.PartialTickRatio;
            if (looksPartial != tickFraction < 1.0) distance += options.PartialMismatchPenaltySeconds;
            if (distance < bestDistance)
            {
                best = group;
                bestDistance = distance;
            }
        }
        if (best == null) return null;
        _claimedGroups.Add(best[0]);
        foreach (var h in best) Own(h, owner);
        return best;
    }

    public void ReleaseTick(PeriodicEffect owner, double time)
    {
        if (!_owned.TryGetValue(owner, out var list)) return;
        int at = list.FindLastIndex(h => h.Time == time && !_matched.Contains(h));
        if (at < 0) return;
        _ownerOf.Remove(list[at]);
        list.RemoveAt(at);
    }

    public void Release(PeriodicEffect owner)
    {
        if (!_owned.Remove(owner, out var list)) return;
        foreach (var h in list)
        {
            _ownerOf.Remove(h);
            if (!_matched.Contains(h) && _groupOf.TryGetValue(h, out var group) && group[0] == h) _claimedGroups.Remove(h);
        }
    }

    private readonly HashSet<LogDamage> _claimedGroups = new();
    private readonly HashSet<LogDamage> _claimedGroupHits = new();

    public bool IsAccountedFor(LogDamage hit) => _matched.Contains(hit) || _claimedGroupHits.Contains(hit) || _ownerOf.ContainsKey(hit);

    public bool IsMatched(LogDamage hit) => _matched.Contains(hit);

    public void MarkDealt(LogDamage hit) => _dealt.Add(hit);

    private readonly HashSet<LogDamage> _targetChoices = new();
    private readonly Dictionary<(int LogId, UnitRef Unit), Queue<LogDamage>> _reserved = new();

    public void ReserveForMatch(LogDamage h) => Reserve(h);

    private void Reserve(LogDamage h)
    {
        _targetChoices.Add(h);
        var key = (h.AbilityId, h.Target);
        if (!_reserved.TryGetValue(key, out var queue)) _reserved[key] = queue = new Queue<LogDamage>();
        queue.Enqueue(h);
    }

    public bool HasUnclaimed(int logId, UnitRef unit, double from, double to)
    {
        if (!_byKey.TryGetValue((logId, unit.Id, unit.Instance), out var list)) return false;
        foreach (var h in list)
        {
            if (h.Time < from) continue;
            if (h.Time > to) break;
            if (!_matched.Contains(h) && !_targetChoices.Contains(h) && !_dealt.Contains(h)) return true;
        }
        return false;
    }

    private readonly Dictionary<int, List<double>> _travel = new();

    public void RecordTravel(int logId, double seconds)
    {
        if (!_travel.TryGetValue(logId, out var list)) _travel[logId] = list = new List<double>();
        list.Add(seconds);
    }

    public double TypicalTravelSeconds(int logId, ReplayOptions options) => TypicalTravel(logId, options);

    public double LongestTravelSeconds(int logId, ReplayOptions options) =>
        _travel.TryGetValue(logId, out var list) && list.Count > 0 ? Math.Max(options.DefaultTravelSeconds, list.Skip(Math.Max(0, list.Count - 50)).Max()) : options.DefaultTravelSeconds;

    private double TypicalTravel(int logId, ReplayOptions options)
    {
        if (!_travel.TryGetValue(logId, out var list) || list.Count == 0) return options.DefaultTravelSeconds;
        var recent = list.Skip(Math.Max(0, list.Count - 50)).OrderBy(x => x).ToList();
        return recent[recent.Count / 2];
    }

    public UnitRef? NextUnclaimedTarget(int logId, double engineTime, ReplayOptions options, UnitRef? avoid = null, UnitRef? prefer = null)
    {
        if (!_byAbility.TryGetValue(logId, out var list)) return null;
        double expected = engineTime + (options.HitLateSecondsById.ContainsKey(logId) ? 0.0 : TypicalTravel(logId, options));
        LogDamage? best = null;
        double bestScore = double.MaxValue;
        foreach (var h in list)
        {
            if (h.Time < engineTime - options.HitEarlySeconds) continue;
            if (h.Time > engineTime + options.LateSecondsOf(logId)) break;
            if (_matched.Contains(h) || _targetChoices.Contains(h) || _dealt.Contains(h) || OwnedByOther(h, null)) continue;
            double score = Math.Abs(h.Time - expected) + (avoid != null && h.Target == avoid ? options.AvoidedTargetPenaltySeconds : 0.0)
                           - (prefer != null && h.Target == prefer ? options.SameTickSeconds : 0.0);
            if (score < bestScore)
            {
                best = h;
                bestScore = score;
            }
        }
        if (best == null) return null;
        Reserve(best);
        return best.Target;
    }

    private readonly Dictionary<int, List<List<LogDamage>>> _groups = new();
    private readonly Dictionary<LogDamage, List<LogDamage>> _groupOf = new();

    private List<List<LogDamage>> Groups(int logId, ReplayOptions options)
    {
        if (_groups.TryGetValue(logId, out var groups)) return groups;
        groups = new List<List<LogDamage>>();
        if (_byAbility.TryGetValue(logId, out var list))
        {
            List<LogDamage>? current = null;
            bool single = options.SingleTargetHitIds.Contains(logId);
            foreach (var h in list)
            {
                if (single)
                {
                    groups.Add(current = [h]);
                    _groupOf[h] = current;
                    continue;
                }
                if (current == null || h.Time - current[0].Time > options.GroupSecondsOf(logId) || current.Any(x => x.Target == h.Target))
                {
                    current = groups.Count > 0 && h.Time - groups[^1][0].Time <= options.GroupSecondsOf(logId)
                              && current != null && current != groups[^1] && !groups[^1].Any(x => x.Target == h.Target)
                        ? groups[^1]
                        : null;
                    if (current == null)
                    {
                        current = new List<LogDamage>();
                        groups.Add(current);
                    }
                }
                current.Add(h);
                _groupOf[h] = current;
            }
        }
        _groups[logId] = groups;
        return groups;
    }

    public IReadOnlyList<UnitRef>? ClaimGroup(int logId, double engineTime, ReplayOptions options, double tickFraction = 1.0)
    {
        List<LogDamage>? best = null;
        double bestDistance = double.MaxValue;
        foreach (var group in Groups(logId, options))
        {
            var first = group[0];
            if (first.Time < engineTime - options.HitEarlySeconds) continue;
            if (first.Time > engineTime + options.LateSecondsOf(logId)) break;
            if (_claimedGroups.Contains(first) || group.Any(h => OwnedByOther(h, null) || _dealt.Contains(h))) continue;
            double distance = Math.Abs(first.Time - engineTime);
            bool looksPartial = GroupRatio(group, options) < options.PartialTickRatio;
            if (looksPartial != tickFraction < 1.0) distance += options.PartialMismatchPenaltySeconds;
            if (distance < bestDistance)
            {
                best = group;
                bestDistance = distance;
            }
        }
        if (best == null) return null;
        _claimedGroups.Add(best[0]);
        foreach (var h in best)
        {
            _claimedGroupHits.Add(h);
            Reserve(h);
        }
        return best.Select(h => h.Target).Distinct().ToList();
    }

    private double GroupRatio(List<LogDamage> group, ReplayOptions options)
    {
        var list = _byAbility[group[0].AbilityId];
        var ratios = new List<double>();
        foreach (var h in group)
        {
            var prev = list.LastOrDefault(p => p.Time < group[0].Time - options.GroupSecondsOf(group[0].AbilityId) && p.Time > h.Time - 3.0
                                               && p.Target == h.Target && p.Crit == h.Crit && p.TotalAmount > 0);
            if (prev != null) ratios.Add(h.TotalAmount / prev.TotalAmount);
        }
        if (ratios.Count == 0) return 1.0;
        ratios.Sort();
        return ratios[ratios.Count / 2];
    }

    public IEnumerable<LogDamage> GroupOf(LogDamage hit, ReplayOptions options)
    {
        Groups(hit.AbilityId, options);
        return _groupOf.TryGetValue(hit, out var group) ? group : new List<LogDamage> { hit };
    }

    public LogDamage? Peek(int logId, double from, double to, Func<LogDamage, bool> filter)
    {
        if (!_byAbility.TryGetValue(logId, out var list)) return null;
        foreach (var h in list)
        {
            if (h.Time < from) continue;
            if (h.Time > to) break;
            if (filter(h)) return h;
        }
        return null;
    }

    public int TotalHits => _all.Count;
    public int MatchedHits => _matched.Count;
}

public sealed record HitPair(
    double EngineTime,
    string AbilityName,
    int AbilityId,
    UnitRef? Target,
    double EngineAmount,
    LogDamage? Log,
    bool Crit,
    double CritChance,
    double TargetHealthFraction)
{
    public double ExpectedLow { get; init; }
    public double ExpectedHigh { get; init; }

    public EngineState? State { get; init; }

    public double TickFraction { get; init; } = 1.0;

    public double? LandedTime { get; init; }

    public double? Ratio => Log == null || EngineAmount <= 0 ? null : Log.UnblockedAmount / EngineAmount;

    public double Deviation
    {
        get
        {
            double observed = Log?.UnblockedAmount ?? 0.0;
            return observed < ExpectedLow ? observed - ExpectedLow : observed > ExpectedHigh ? observed - ExpectedHigh : 0.0;
        }
    }

    public bool WithinRange => Log != null && Deviation == 0.0;
}

public sealed class ProcRollStats
{
    public ProcRollStats(string key) => Key = key;
    public string Key { get; }
    public int Rolls { get; set; }
    public double ExpectedProcs { get; set; }
    public int Procs { get; set; }
}
