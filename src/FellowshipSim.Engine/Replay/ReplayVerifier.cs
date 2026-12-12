namespace FellowshipSim.Engine.Replay;

public sealed class ReplayVerifier
{
    public const string TickTimeSubject = "tick time";

    private const double LogAuraLookBackSeconds = 0.001;

    private readonly ReplayOptions _options;
    private readonly ReplayScript _script;
    private readonly Hero _hero;
    private readonly LogAuraTimeline? _logAuras;
    private readonly Dictionary<int, RemovedAura> _engineRemoved = new();

    public ReplayVerifier(ReplayScript script, ReplayOptions options, Hero hero, LogAuraTimeline? logAuras = null)
    {
        _script = script;
        _options = options;
        _hero = hero;
        _logAuras = logAuras;
        if (logAuras != null) hero.Auras.OnRemoved += (aura, at) => { if (aura.LogId > 0 && IsOwn(aura)) _engineRemoved[aura.LogId] = new RemovedAura(at, aura.Stacks); };
    }

    public ReplayStep? CurrentStep { get; set; }

    public List<ReplayIssue> PendingIssues { get; } = new();

    public List<ReplayIssue> Issues { get; } = new();

    public List<HitPair> AllHits { get; } = new();

    public ExpectedRange HitDamageRange(double average, double tickFraction = 1.0, bool overkill = false)
    {
        var low = average * (1.0 - _options.DamageSpread) - _options.DamageAbsoluteTolerance;
        var high = average * (1.0 + _options.DamageSpread) * (1.0 + _options.UnexplainedHighMargin) + _options.DamageAbsoluteTolerance;
        if (tickFraction < 1.0 && tickFraction > 0.0)
        {
            var fullTick = average / tickFraction;
            low -= fullTick * _options.PartialTickFractionTolerance;
            high += fullTick * _options.PartialTickFractionTolerance;
        }
        return new ExpectedRange(overkill ? 0.0 : low, high, ExpectedRange.DamageUnit);
    }

    public HitPair CheckHit(SimulationContext ctx, in HitRequest landed, LogDamage log, double releasedAt)
    {
        var average = landed.BaseDamage * (log.Crit ? landed.CritMultiplier : 1.0);
        var range = HitDamageRange(average, landed.TickFraction, log.Overkill > 0);
        var state = EngineState.Capture(ctx, landed.Target, landed, releasedAt, ctx.CurrentTime.TotalSeconds);
        var target = landed.Target == null ? null : new UnitRef(landed.Target.Id, landed.Target.InstanceId);
        var pair = new HitPair(releasedAt, landed.AbilityName, landed.AbilityId, target, average, log, log.Crit, landed.CritChance,
            landed.Target?.HealthFraction ?? 1.0)
        {
            ExpectedLow = range.Low,
            ExpectedHigh = range.High,
            State = state,
            TickFraction = landed.TickFraction,
            LandedTime = ctx.CurrentTime.TotalSeconds,
        };
        Record(pair);

        var crit = new ExpectedRange(0, 0, ExpectedRange.CritUnit);
        if (log.Crit && !landed.CanCrit)
        {
            Report(ctx, IssueCategory.Hits, IssueEntity.Damage(landed.AbilityId, landed.AbilityName),
                $"Log hit {log.AbilityName} at {log.Time:F3} crit, but the engine says {landed.AbilityName} cannot crit",
                $"crit on non-critable: {landed.AbilityName}", crit, 1, state);
        }
        if (landed.ForcedCrit is { } forced && forced != log.Crit)
        {
            Report(ctx, IssueCategory.Hits, IssueEntity.Damage(landed.AbilityId, landed.AbilityName),
                $"{landed.AbilityName} at {log.Time:F3}: the engine forces {(forced ? "a crit" : "no crit")}, the log hit {(log.Crit ? "crit" : "did not crit")}",
                $"forced crit: {landed.AbilityName}", new ExpectedRange(forced ? 1 : 0, forced ? 1 : 0, ExpectedRange.CritUnit), log.Crit ? 1 : 0, state);
        }
        if (!range.Contains(log.UnblockedAmount))
        {
            Report(ctx, IssueCategory.Damage, IssueEntity.Damage(landed.AbilityId, landed.AbilityName),
                $"{landed.AbilityName} on {target} at {log.Time:F3}: log {log.ComparedAmountText()}{(log.Crit ? " (crit)" : "")} vs engine {average:F0}",
                $"damage {(log.UnblockedAmount < range.Low ? "too high" : "too low")}: {landed.AbilityName} ({landed.AbilityId})",
                range, log.UnblockedAmount, state);
        }
        return pair;
    }

    public HitPair EngineHitWithoutLogHit(SimulationContext ctx, in HitRequest released)
    {
        var average = released.BaseDamage * (released.ForcedCrit == true ? released.CritMultiplier : 1.0);
        var range = HitDamageRange(average, released.TickFraction);
        var state = EngineState.Capture(ctx, released.Target, released);
        var target = released.Target == null ? null : new UnitRef(released.Target.Id, released.Target.InstanceId);
        var pair = new HitPair(ctx.CurrentTime.TotalSeconds, released.AbilityName, released.AbilityId, target, average, null,
            released.ForcedCrit ?? (released.CanCrit && released.CritChance >= 1.0), released.CritChance, released.Target?.HealthFraction ?? 1.0)
        {
            ExpectedLow = range.Low,
            ExpectedHigh = range.High,
            State = state,
            TickFraction = released.TickFraction,
        };
        Record(pair);
        Report(ctx, IssueCategory.Hits, IssueEntity.Damage(released.AbilityId, released.AbilityName),
            $"Engine hit {released.AbilityName} ({released.AbilityId}) on {target?.ToString() ?? "no target"} has no matching log hit",
            $"extra engine hit: {released.AbilityName} ({released.AbilityId})", range, 0, state);
        return pair;
    }

    public HitPair LogHitWithoutEngineHit(SimulationContext ctx, LogDamage log, EnemyTarget? target)
    {
        var state = EngineState.Capture(ctx, target);
        var pair = new HitPair(log.Time, log.AbilityName, log.AbilityId, log.Target, 0.0, log, log.Crit, 0.0, target?.HealthFraction ?? 1.0)
        {
            ExpectedLow = 0,
            ExpectedHigh = 0,
            State = state,
        };
        Record(pair);
        Report(ctx, IssueCategory.Hits, IssueEntity.Damage(log.AbilityId, log.AbilityName),
            $"Log hit {log.AbilityName} ({log.AbilityId}) on {log.Target} at {log.Time:F3} for {log.ComparedAmountText()}{(log.Crit ? " (crit)" : "")} was never produced by the engine",
            $"missing engine hit: {log.AbilityName} ({log.AbilityId})", new ExpectedRange(0, 0, ExpectedRange.DamageUnit), log.UnblockedAmount, state);
        return pair;
    }

    public void CheckCastTime(SimulationContext ctx, Ability ability, double engineSeconds, double logSeconds)
    {
        var range = CastTimeRange(engineSeconds);
        if (range.Contains(logSeconds)) return;
        Report(ctx, IssueCategory.Casts, IssueEntity.Ability(ability.Name), $"{ability.Name} cast takes {engineSeconds:F3}s in the engine and {logSeconds:F3}s in the log",
            $"cast time: {ability.Name}", range, logSeconds, EngineState.Capture(ctx, _hero.CurrentTarget, cast: ability));
    }

    public void CheckInstantOrCast(SimulationContext ctx, Ability ability, double engineSeconds, double? logSeconds, CommandKind kind)
    {
        var range = logSeconds.HasValue ? CastTimeRange(engineSeconds) : null;
        if (logSeconds is { } logged && range!.Contains(logged)) return;
        var message = kind == CommandKind.Cast
            ? $"Log cast {ability.Name} instantly, but the engine expects a {engineSeconds:F3}s cast"
            : $"Log shows a cast time for {ability.Name}, but the engine resolves it in {engineSeconds:F3}s";
        Report(ctx, IssueCategory.Casts, IssueEntity.Ability(ability.Name), message,
            kind == CommandKind.Cast ? $"engine has cast time: {ability.Name}" : $"engine instant: {ability.Name}",
            range, logSeconds, EngineState.Capture(ctx, _hero.CurrentTarget, cast: ability));
    }

    private ExpectedRange CastTimeRange(double engineSeconds) =>
        new(Math.Max(0.0, engineSeconds - _options.CastTimeToleranceSeconds), engineSeconds + _options.CastTimeToleranceSeconds, ExpectedRange.SecondsUnit);

    public ReplayIssue? StillCasting(SimulationContext ctx, Ability next)
    {
        if (_hero.CurrentCast is not { } cast || next.IgnoresGcd) return null;
        var range = new ExpectedRange(cast.EndTime.TotalSeconds, double.PositiveInfinity, ExpectedRange.SecondsUnit);
        var now = ctx.CurrentTime.TotalSeconds;
        if (range.Contains(now)) return null;
        return Issue(ctx, IssueCategory.Casts, IssueEntity.Ability(cast.Ability.Name),
            $"Engine is still casting {cast.Ability.Name} (ends {cast.EndTime}) when the log casts {next.Name}",
            $"still casting: {cast.Ability.Name}", range, now, EngineState.Capture(ctx, cast.Target, cast: cast.Ability));
    }

    public List<ReplayIssue> CastRefusals(SimulationContext ctx, Ability ability)
    {
        var refusals = new List<ReplayIssue>();
        var now = ctx.CurrentTime;
        var time = now.TotalSeconds;
        var canCast = ability.CanCast(ctx, out var refusal);
        var state = EngineState.Capture(ctx, _hero.CurrentTarget, cast: ability, refusal: refusal.Reason);

        if (!ability.IgnoresGcd && !ability.UsableDuringGcd)
        {
            var gcd =new ExpectedRange(_hero.GlobalCooldownEndTime.TotalSeconds - _options.GlobalCooldownToleranceSeconds, double.PositiveInfinity, ExpectedRange.SecondsUnit);
            if (!gcd.Contains(time))
            {
                refusals.Add(Issue(ctx, IssueCategory.GlobalCooldown, IssueEntity.Ability(ability.Name),
                    $"Log casts {ability.Name} on the engine's global cooldown ({(_hero.GlobalCooldownEndTime - now).TotalSeconds:F2}s remaining)",
                    $"on global cooldown: {ability.Name}", gcd, time, state));
            }
        }

        var onCooldown = false;
        if (ability.Cooldown > SimTime.Zero && _hero.FindCooldown(ability) is { } cooldown && cooldown.ChargesAt(now) == 0)
        {
            onCooldown = true;
            var range = new ExpectedRange(time + _hero.GetCooldownRemains(ability, now), double.PositiveInfinity, ExpectedRange.SecondsUnit);
            refusals.Add(Issue(ctx, IssueCategory.Cooldown, IssueEntity.Ability(ability.Name),
                $"Log casts {ability.Name} on the engine's cooldown ({range.Low - time:F2}s remaining)",
                $"on cooldown: {ability.Name}", range, time, state));
        }

        if (!canCast && !onCooldown)
        {
            refusals.Add(Issue(ctx, IssueCategory.Casts, IssueEntity.Ability(ability.Name), $"Engine refuses {ability.Name}: {refusal.Reason}", $"refused: {ability.Name}", null, null, state));
        }
        return refusals;
    }

    public void CheckTickTime(SimulationContext ctx, PeriodicEffect effect, SimTime predicted, double logTime)
    {
        var tolerance = _options.TickTimeToleranceSeconds;
        var range = new ExpectedRange(predicted.TotalSeconds - tolerance, predicted.TotalSeconds + tolerance, ExpectedRange.SecondsUnit);
        if (range.Contains(logTime)) return;
        Report(ctx, IssueCategory.Ticks, IssueEntity.Damage(effect.DamageLogId, effect.Name), $"{effect.Name} ticks at {logTime:F3} in the log; the engine predicts {predicted}",
            $"{TickTimeSubject}: {effect.Name}", range, logTime, EngineState.Capture(ctx, effect.Target));
    }

    public void CheckTickCount(SimulationContext ctx, PeriodicEffect effect, int reserved)
    {
        var range = new ExpectedRange(effect.TicksFired, effect.TicksFired, ExpectedRange.TicksUnit);
        if (range.Contains(reserved)) return;
        Report(ctx, IssueCategory.Ticks, IssueEntity.Damage(effect.DamageLogId, effect.Name), $"{effect.Name} (from {effect.Start}) fired {effect.TicksFired} ticks; the log has {reserved} of them",
            $"tick count: {effect.Name}", range, reserved, EngineState.Capture(ctx, effect.Target));
    }

    public void CheckProc(SimulationContext ctx, ProcKey procKey, double chance, bool procced, EnemyTarget? target)
    {
        if (!procced || chance > 0.0) return;
        Report(ctx, IssueCategory.Procs, IssueEntity.Proc(procKey), $"Log shows '{procKey}' procced at {ctx.CurrentTime.TotalSeconds:F3} but the engine's chance was {chance:P1}",
            $"proc with zero chance: {procKey}", new ExpectedRange(0, 0, ExpectedRange.ProcsUnit), 1, EngineState.Capture(ctx, target));
    }

    private bool? _activationMarked;

    public void CheckState(SimulationContext ctx, ReplayStep step, ReplayCommand cmd)
    {
        _activationMarked ??= _script.Observations.Resources.Any(r => r.Activation);
        var snapshot = _script.Observations.Resources.FirstOrDefault(r =>
            Math.Abs(r.Time - cmd.Time) <= _options.ResourceSnapshotWindowSeconds && r.AbilityId == cmd.AbilityId
            && (r.Activation || _activationMarked == false));
        if (snapshot != null)
        {
            foreach (var logged in LogResources.All.Where(l => _hero.ResourceDefs.Contains(l.Resource)))
            {
                if (!snapshot.Resources.TryGetValue(logged.LogResourceType.ToString(), out var value)) continue;
                CheckResource(ctx, step, logged.Resource.Name, _hero.ResourceAmount(logged.Resource), logged.EngineAmount(value), logged.Tolerance);
            }
        }

        if (_logAuras == null) return;
        var engineState = _hero.Auras.Active(ctx.CurrentTime)
            .Where(a => _logAuras.IsTracked(a.LogId) && IsOwn(a))
            .GroupBy(a => a.LogId)
            .ToDictionary(g => g.Key, g => g.Max(a => a.Stacks));

        var tol = _options.AuraToleranceSeconds;
        var shown = _logAuras.TrackedStateAt(cmd.Time - LogAuraLookBackSeconds);
        var window = _logAuras.ChangeTimesBetween(cmd.Time - tol, cmd.Time + tol)
            .Prepend(cmd.Time - tol)
            .Select(t => _logAuras.TrackedStateAt(t)).ToList();
        foreach (var id in engineState.Keys.Union(shown.Keys).OrderBy(id => _logAuras.NameOf(id)))
        {
            var engine = engineState.GetValueOrDefault(id);
            if (engine == 0 && _engineRemoved.TryGetValue(id, out var removed)
                && (ctx.CurrentTime - removed.Time).TotalSeconds <= tol && shown.GetValueOrDefault(id) == removed.Stacks)
            {
                engine = removed.Stacks;
            }
            var log = window.Any(w => w.GetValueOrDefault(id) == engine) ? engine : shown.GetValueOrDefault(id);
            CheckAura(ctx, step, _logAuras.NameOf(id), engine, log, id);
        }

        step.UntrackedLogAuras = _logAuras.UntrackedActiveAt(cmd.Time - LogAuraLookBackSeconds);
        step.EngineHaste = _hero.GetHaste(ctx.CurrentTime);
        step.HasteSources = _hero.Auras.Active(ctx.CurrentTime)
            .SelectMany(a => a.Modifiers.Where(m => m.Type is StatType.Haste or StatType.HasteRating)
                .Select(m => $"{a.Name} x{a.Stacks}: {m.Type} {m.Operation} {m.Value:0.####}"))
            .ToList();
    }

    private static bool IsOwn(Aura aura) => aura.Def.SourceId == 0;

    public void CheckResource(SimulationContext ctx, ReplayStep step, string resource, double engine, double log, double tolerance)
    {
        var check = new ResourceCheck(resource, engine, log, tolerance);
        step.Resources.Add(check);
        var range = new ExpectedRange(engine - tolerance - Tolerance.Comparison, engine + tolerance + Tolerance.Comparison, resource);
        if (range.Contains(log)) return;
        Report(ctx, IssueCategory.Resources, IssueEntity.Resource(resource), $"Pre-cast {resource}: engine {engine:0.##} vs log {log:0.##}",
            $"{resource} {(engine > log ? "too high" : "too low")}", range, log, EngineState.Capture(ctx, _hero.CurrentTarget));
    }

    public void CheckAura(SimulationContext ctx, ReplayStep step, string aura, int engine, int log, int logId = 0)
    {
        var check = new AuraCheck(aura, engine, log, logId);
        step.Auras.Add(check);
        if (check.Matches) return;
        var how = engine == 0 ? "missing in engine" : log == 0 ? "extra in engine" : "wrong stacks";
        Report(ctx, IssueCategory.Auras, IssueEntity.Aura(logId, aura), $"Pre-cast {aura}: engine {engine} stacks vs log {log}", $"{aura} {how}",
            new ExpectedRange(engine, engine, ExpectedRange.StacksUnit), log, EngineState.Capture(ctx, _hero.CurrentTarget));
    }

    public ReplayIssue Report(SimulationContext ctx, IssueCategory category, IssueEntity entity, string message, string? subject = null,
        ExpectedRange? expected = null, double? observed = null, EngineState? state = null) =>
        Report(Issue(ctx, category, entity, message, subject, expected, observed, state ?? EngineState.Capture(ctx, _hero.CurrentTarget)));

    public ReplayIssue Report(ReplayIssue issue)
    {
        PendingIssues.Add(issue);
        Issues.Add(issue);
        CurrentStep?.Issues.Add(issue);
        return issue;
    }

    private ReplayIssue Issue(SimulationContext ctx, IssueCategory category, IssueEntity entity, string message, string? subject, ExpectedRange? expected,
        double? observed, EngineState? state) =>
        new(ctx.CurrentTime.TotalSeconds, CurrentStep?.Index ?? 0, category, entity, message, subject)
        {
            Expected = expected,
            Observed = observed,
            State = state,
        };

    private void Record(HitPair pair)
    {
        AllHits.Add(pair);
        CurrentStep?.Hits.Add(pair);
    }

    private readonly record struct RemovedAura(SimTime Time, int Stacks);
}
