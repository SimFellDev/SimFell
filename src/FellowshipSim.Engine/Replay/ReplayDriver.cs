using System.Runtime.InteropServices;
using FellowshipSim.Core;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

public sealed class ReplayDriver
{
    private const double CompletedCastWindowSeconds = 3.0;

    private const int ExternalAuraMaxStacks = 99;

    private const double FirstReadingLeadSeconds = 0.001;

    private readonly Hero _hero;
    private readonly ReplayScript _script;
    private readonly ReplayOptions _options;
    private readonly SimulationContext _ctx;
    private readonly HitLedger _ledger;
    private readonly LogOutcomeSource _oracle;
    private readonly ReplayVerifier _verifier;
    private readonly Dictionary<int, string> _externalAurasOnPlayer = new();
    private readonly HashSet<ReplayCommand> _handledCommands = new();
    private CompletedCast? _lastCompletedCast;

    public ReplayDriver(Hero hero, ReplayScript script, ReplayOptions? options = null)
    {
        _hero = hero;
        _script = script;
        _options = options ?? new ReplayOptions();
        _replaysHealth = hero.TakesLoggedHealth;
        if (_replaysHealth && script.Character is { MaxHealth: > 0 } character) hero.Stats.LoggedMaxHealth = character.MaxHealth;
        _ctx = new SimulationContext(hero)
        {
            GlobalCooldownToleranceSeconds = _options.GlobalCooldownToleranceSeconds,
            AbilityQueueWindowSeconds = _options.SameTickSeconds,
        };
        _ledger = new HitLedger(_options.FreeDiceSeed.HasValue ? [] : script.Observations.Damage);
        _logAuras = FreeDice ? null : new LogAuraTimeline(script.Observations.Auras.Where(a => a.Target.Id == script.Player.Id), ModeledAuras.LogIds(hero),
            logId => hero.Auras.Active(_ctx.CurrentTime).FirstOrDefault(a => a.LogId == logId)?.Stacks ?? 0,
            script.Observations.Heals.Where(h => h.Tick && h.Target == script.Player.Id).Select(h => new PlayerTick(h.AbilityId, h.Source, h.Time))
                .Concat(script.Observations.HitsTaken.Where(h => h.Tick).Select(h => new PlayerTick(h.AbilityId, h.Source.Id, h.Time))));
        _verifier = new ReplayVerifier(script, _options, hero, _logAuras);
        _oracle = new LogOutcomeSource(script, _options, _ledger, _verifier);
        _ctx.Outcomes = _options.FreeDiceSeed is { } seed
            ? new FreeDiceOutcomeSource(script, new SimulationRng(seed), _options)
            : _oracle;
        if (_options.FreeDiceSeed is { } partySeed) _ctx.PartyRng.Seed(SimulationRng.SeedHash(partySeed));
        _hero.OnCastCompleted += (ability, _, now) => _lastCompletedCast = new CompletedCast(ability, now.TotalSeconds);
        _hero.PulsesFollowLog = true;
        if (_replaysHealth)
        {
            _hero.FollowsLog = true;
            _ctx.Deaths = false;
            _health = new HealthReplay(script, _ctx, hero, _options, FreeDice ? null : _oracle);
        }
        if (_health != null && _ctx.Outcomes is FreeDiceOutcomeSource freeDice)
        {
            var ids = new Dictionary<PartyMember, int>(ReferenceEqualityComparer.Instance);
            foreach (var key in script.Players.Keys)
            {
                if (int.TryParse(key, out var id) && _health.Member(id) is { } member) ids[member] = id;
            }
            freeDice.MemberIds = ids;
        }
        _loggedMaxHealth = hero.Stats.LoggedMaxHealth;
    }

    private readonly bool _replaysHealth;

    private readonly HealthReplay? _health;

    private readonly double? _loggedMaxHealth;

    private void StartFromLoggedMaxHealth()
    {
        if (_loggedMaxHealth is not { } logged) return;
        var factor = _hero.Auras.Fold(StatType.MaxHealth, 1.0);
        logged /= factor;
        var fixedPart = _hero.PassiveAuras.Contains(Core.Customization.Legendaries.LegendaryStats.BloodOfTheUndying)
            ? _hero.Stats.BaseHealth / Core.Customization.Legendaries.LegendaryStats.BloodOfTheUndyingMaxHealth
            : _hero.Stats.BaseHealth;
        if (_carriedStaminaFactor != 1.0) logged = fixedPart + (logged - fixedPart) / _carriedStaminaFactor;
        _hero.Stats.LoggedMaxHealth = logged;
        _hero.Stats.LoggedBaseHealth = fixedPart;
        var health = _ctx.HeroMember.Health;
        if (health.Current > health.Max) health.Set(health.Max, _ctx);
    }


    public SimulationContext Context => _ctx;

    private bool FreeDice => _options.FreeDiceSeed.HasValue;

    private bool KeepsIssues => !FreeDice || _options.StopOnFirstFailure;

    public static IReadOnlyList<string> SupportedHeroes => Catalog.Heroes.Keys.ToList();

    public static bool SupportsHero(string hero) => Catalog.HasHero(hero);

    public static Hero CreateHero(ReplayScript script)
    {
        var build = script.Character ?? throw new InvalidOperationException("Replay script has no character.");
        var hero = HeroImporter.Import(build);
        ClassTuningHistory.Apply(hero, script.FightDate);
        foreach (var id in script.DungeonModifierIds) DungeonAffix.ById(id)?.ApplyToHero(hero);
        return hero;
    }

    public ReplayResult Run(CancellationToken cancellationToken = default)
    {
        _hero.ResetForIteration();
        StartFromLoggedResources();
        _hero.BeginFight(_ctx);
        FollowSituationalAuras();
        FireDefensiveProcs();
        CarryOverAuras();
        if (_health != null)
        {
            CarryOverExternalAuras();
            StartFromLoggedMaxHealth();
            _health.Begin();
            FollowTranquilResolve();
            FollowMemberAuras();
            FollowMemberAbsorbed();
            _hero.OnMemberEffect += (id, member, amount, c) =>
            {
                if (member != c.HeroMember) return;
                var (sum, count) = _memberEffects.GetValueOrDefault(id);
                _memberEffects[id] = new MemberEffectTally(sum + amount, count + 1);
            };
        }

        double When(ReplayCommand command) => command.Kind switch
        {
            CommandKind.EnemyArise => command.Time - _options.EnemyAriseLeadSeconds,
            CommandKind.StopChannel => command.Time - _options.ChannelStopLeadSeconds,
            _ => command.Time,
        };
        var order = OrderOf(_script, new CommandLeads(_options.EnemyAriseLeadSeconds, _options.ChannelStopLeadSeconds), When);
        var commands = order.Commands;
        var result = new ReplayResult
        {
            ReportCode = _script.ReportCode,
            FightId = _script.FightId,
            FightName = _script.FightName,
            PlayerName = _script.Player.Name,
            Hero = _script.Player.Hero,
            PlayerId = _script.Player.Id,
            TotalSteps = order.PlayerActions,
            DurationSeconds = _script.DurationSeconds,
            Options = _options,
        };
        if (!FreeDice) result.LogDamage.AddRange(_script.Observations.Damage);
        foreach (var (name, count) in order.LogCasts) result.LogCasts[name] = count;
        var engineCasts = new Dictionary<Ability, int>();
        _hero.OnCastCompleted += (ability, _, _) => CollectionsMarshal.GetValueRefOrAddDefault(engineCasts, ability, out _)++;

        var cancelFor = order.CastEnds;
        ReplayStep? step = null;
        if (!FreeDice) DealUnmatchedLogHits(result);

        foreach (var cmd in commands)
        {
            if (_handledCommands.Contains(cmd)) continue;
            DealLoggedHealth(When(cmd));
            var time = SimTime.FromSeconds(When(cmd));
            _ctx.RunUntil(time);

            if (cmd.IsPlayerAction)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Halt(result)) break;
                if (_options.MaxSteps.HasValue && result.Steps.Count >= _options.MaxSteps.Value) break;

                step = BeginStep(cmd, result.Steps.Count + 1);
                result.Steps.Add(step);
                _verifier.CurrentStep = step;
                if (!FreeDice)
                {
                    _hero.RegenerateResources(_ctx.CurrentTime);
                    _verifier.CheckState(_ctx, step, cmd);
                    SyncToLog(step, cmd);
                }
            }

            Execute(cmd, step, cancelFor, result);

            if (KeepsIssues && _verifier.PendingIssues.Any(i => i.Category is IssueCategory.Casts or IssueCategory.GlobalCooldown or IssueCategory.Cooldown)
                && Halt(result)) break;
        }

        if (result.HaltedAt == null)
        {
            DealLoggedHealth(_script.DurationSeconds + _options.SettleSeconds);
            _ctx.RunUntil(SimTime.FromSeconds(_script.DurationSeconds + _options.SettleSeconds));
            Halt(result);
        }

        result.EngineTotalDamage = FreeDice ? _ctx.TotalDamage : _verifier.AllHits.Sum(h => h.EngineAmount);
        result.DamageDealt = _ctx.TotalDamage;
        result.MissedHits = _oracle.MissedHits;
        result.LogHits = _ledger.TotalHits;
        result.MatchedLogHits = _ledger.MatchedHits;
        foreach (var (ability, count) in engineCasts) result.EngineCasts[ability.Name] = result.EngineCasts.GetValueOrDefault(ability.Name) + count;
        result.ProcStats.AddRange(_oracle.ProcStats.Values.OrderBy(p => p.Key));
        result.AllHits.AddRange(_verifier.AllHits);
        result.Issues.AddRange(_verifier.Issues);
        result.UnmodeledCustomizations.AddRange(_hero.UnmodeledFeatures);
        if (_health != null)
        {
            result.HitsTaken.AddRange(_health.HitsTaken);
            result.ExpectedOutcomes = _health.ExpectedOutcomes;
            result.Heals.AddRange(_health.Heals);
            result.AbsorbApplications.AddRange(_health.AbsorbApplications);
            foreach (var (id, amount) in _health.EngineAbsorbed) result.EngineAbsorbed[id] = amount;
            foreach (var (id, amount) in _health.ExternalAbsorbed) result.ExternalAbsorbed[id] = amount;
            result.HealthReadings.AddRange(_health.Readings);
        }
        result.MemberEffectIds.AddRange(_hero.MemberEffectLogIds);
        foreach (var (id, tally) in _memberEffects) result.EngineMemberEffects[id] = tally;
        if (!FreeDice)
        {
            var player = _script.Player.Id;
            result.LogHeals.AddRange(_script.Observations.Heals.Where(h => h.Source == player));
            result.LogAbsorbs.AddRange(_script.Observations.Absorbs);
            result.LogAbsorbed.AddRange(_script.Observations.Absorbed);
            if (_script.Observations.SelfDamage is { } self) result.LogSelfDamage.AddRange(self);
        }
        foreach (var resultStep in result.Steps)
        {
            foreach (var name in resultStep.UntrackedLogAuras) result.UntrackedLogAuras[name] = result.UntrackedLogAuras.GetValueOrDefault(name) + 1;
        }
        return result;
    }

    private sealed record CommandOrder(CommandLeads Leads, List<ReplayCommand> Commands, Dictionary<ReplayCommand, ReplayCommand> CastEnds,
        int PlayerActions, Dictionary<string, int> LogCasts);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, CommandOrder> _orders = new();

    private static CommandOrder OrderOf(ReplayScript script, CommandLeads leads, Func<ReplayCommand, double> when)
    {
        if (_orders.TryGetValue(script, out var cached) && cached.Leads == leads) return cached;
        var commands = script.Commands.OrderBy(when).ToList();
        var logCasts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cast in commands.Where(c => c.Kind is CommandKind.Cast or CommandKind.CompleteCast))
        {
            logCasts[cast.AbilityName] = logCasts.GetValueOrDefault(cast.AbilityName) + 1;
        }
        var order = new CommandOrder(leads, commands, MatchCastEnds(commands), commands.Count(c => c.IsPlayerAction), logCasts);
        _orders.AddOrUpdate(script, order);
        return order;
    }

    private void DealLoggedHealth(double seconds)
    {
        if (_health == null) return;
        while (_health.NextTime <= seconds)
        {
            _ctx.RunUntil(SimTime.FromSeconds(_health.NextTime));
            _health.DealNext();
        }
    }

    private void Execute(ReplayCommand cmd, ReplayStep? step, Dictionary<ReplayCommand, ReplayCommand> cancelFor, ReplayResult result)
    {
        switch (cmd.Kind)
        {
            case CommandKind.EnemyArise:
                var arisen = _ctx.AddEnemy(cmd.Enemy!.Id, cmd.Enemy.Instance, cmd.Name ?? "Enemy", cmd.MaxHp);
                if (_script.Difficulty is { } difficulty) arisen.Difficulty = Core.Dungeons.DifficultyScaling.WithDifficulty(difficulty);
                break;

            case CommandKind.EnemyHealth:
                var hurt = _ctx.FindEnemy(cmd.Enemy!.Id, cmd.Enemy.Instance);
                if (hurt != null && cmd.MaxHp > 0)
                {
                    hurt.MaxHealth = cmd.MaxHp;
                    hurt.CurrentHealth = cmd.Hp;
                    if (_loggedEnemyHealth.TryGetValue(hurt, out var loggedBefore) && hurt.HealthFraction > loggedBefore) hurt.HealedTo(hurt.HealthFraction);
                    _loggedEnemyHealth[hurt] = hurt.HealthFraction;
                    _hero.EarnSpiritPoints(hurt, hurt.HealthFraction, _ctx);
                }
                break;

            case CommandKind.EnemyDemise:
                var enemy = _ctx.FindEnemy(cmd.Enemy!.Id, cmd.Enemy.Instance);
                if (enemy != null) _ctx.RemoveEnemy(enemy, defeated: cmd.Reason == EnemyRemovalReason.Death, died: cmd.Reason == EnemyRemovalReason.Death);
                break;

            case CommandKind.ExternalAura:
                ApplyExternalAura(cmd, result);
                break;

            case CommandKind.PlayerDeath:
                Die();
                break;

            case CommandKind.PlayerRevive:
                Revive(cmd.Time);
                break;

            case CommandKind.MemberHealth:
            case CommandKind.MemberDeath:
            case CommandKind.MemberRevive:
                _health?.Execute(cmd);
                break;

            case CommandKind.Cast:
            case CommandKind.BeginCast:
                if (QueueFlushingTimer(cmd) is { } timer) timer.RunInLastTick(() => StartCast(cmd, step!, cancelFor, result));
                else StartCast(cmd, step!, cancelFor, result);
                break;

            case CommandKind.CompleteCast:
                CompleteCast(cmd);
                break;

            case CommandKind.CancelCast:
                if (_hero.CurrentCast?.Ability.IsAbility(cmd.AbilityId) == true) _ctx.CancelCast(_hero);
                break;

            case CommandKind.StopChannel:
                if (FindAbility(cmd) == null) break;
                if (_hero.CurrentChannel?.Ability.IsAbility(cmd.AbilityId) == true)
                {
                    _ctx.StopChannel(_hero);
                }
                else
                {
                    if (KeepsIssues) _verifier.Report(_ctx, IssueCategory.Casts, IssueEntity.Ability(cmd.AbilityName), $"Log stopped channeling {cmd.AbilityName}, but the engine was not channeling it (engine channel already ended or never started)", $"stop channel while not channeling: {cmd.AbilityName}");
                }
                break;
        }
    }

    private void DealUnmatchedLogHits(ReplayResult result)
    {
        foreach (var log in _ledger.All)
        {
            _ctx.ScheduleAt(SimTime.FromSeconds(log.Time + _options.HitEarlySeconds), c =>
            {
                if (_ledger.IsMatched(log)) return;
                _ledger.MarkDealt(log);
                var enemy = c.FindEnemy(log.Target.Id, log.Target.Instance);
                if (enemy == null)
                {
                    enemy = c.GetOrSpawnEnemy(log.Target.Id, log.Target.Instance);
                    enemy.Demise(c);
                }
                _verifier.LogHitWithoutEngineHit(c, log, enemy);
                result.LoggedHitsDealt++;
                c.DealLoggedHit(_hero, enemy, log.AbilityId, TallyName.Of(log.AbilityName), log.DealtAmount, log.Crit);
            }, log.AbilityName);
        }
    }

    private void StartCast(ReplayCommand cmd, ReplayStep step, Dictionary<ReplayCommand, ReplayCommand> cancelFor, ReplayResult result)
    {
        var ability = FindAbility(cmd);
        if (ability == null)
        {
            step.Modeled = false;
            step.Note = "No engine model for this ability; skipped";
            result.UnmodeledAbilities[cmd.AbilityName] = result.UnmodeledAbilities.GetValueOrDefault(cmd.AbilityName) + 1;
            return;
        }

        ability.Held = cmd.Kind == CommandKind.BeginCast;
        var target = ResolveTarget(cmd.Target);
        if (target != null) _hero.CurrentTarget = target;
        else if (_hero.CurrentTarget is null or { IsSleeping: true }) _hero.CurrentTarget = _ctx.ActiveEnemies.FirstOrDefault()!;
        if (target == null && cmd.Target is null or { Id: <= 0 }) target = _hero.CurrentTarget;

        cancelFor.TryGetValue(cmd, out var end);
        var member = ability.TargetKind != AbilityTargetKind.Enemy && cmd.Target is { Id: > 0 } logged ? _health?.Member(logged.Id) : null;
        if (ability.HealsAnAlly && cmd.Target is null or { Id: <= 0 }
            && LoggedHealCasts.HealedPlayer(_script, cmd, _options.SameTickSeconds) is { } healed) member = _health?.Member(healed);

        if (_hero.CurrentCast != null && !ability.IgnoresGcd)
        {
            var still = KeepsIssues ? _verifier.StillCasting(_ctx, ability) : null;
            if (still != null) _verifier.Report(still);
            if (!_options.ForceCasts) return;
            Force(step, result, cmd, $"Engine is still casting {_hero.CurrentCast.Ability.Name} (ends {_hero.CurrentCast.EndTime}) when the log casts {cmd.AbilityName}");
            _ctx.CompleteCast(_hero);
        }

        ReadyEarlySwing(ability);
        if ((KeepsIssues ? CheckedCast(cmd, ability, target, member, end, step, result) : UncheckedCast(cmd, ability, target, member, end, step, result))
            is not { } attempt) return;
        if (!attempt.Succeeded)
        {
            if (KeepsIssues) _verifier.Report(_ctx, IssueCategory.Casts, IssueEntity.Ability(cmd.AbilityName), $"Engine refused {cmd.AbilityName}: {attempt.Reason}", $"refused: {cmd.AbilityName}");
            return;
        }

        var engineCast = attempt.CastTime.TotalSeconds;
        double? logCast = end == null ? null : end.Time - cmd.Time;
        if (cmd.Kind == CommandKind.BeginCast && attempt.Status == CastStatus.Resolved)
        {
            if (KeepsIssues) _verifier.CheckInstantOrCast(_ctx, ability, 0.0, logCast, cmd.Kind);
        }
        else if (cmd.Kind == CommandKind.Cast && attempt.Status == CastStatus.Casting)
        {
            if (KeepsIssues) _verifier.CheckInstantOrCast(_ctx, ability, engineCast, 0.0, cmd.Kind);
            _ctx.CompleteCast(_hero);
        }

        if (attempt.Status != CastStatus.Casting || end == null) return;
        var cast = _hero.CurrentCast!;
        if (end.Kind == CommandKind.CancelCast)
        {
            _handledCommands.Add(end);
            _ctx.SetCastCompletion(_hero, SimTime.Infinite);
            _ctx.ScheduleAt(SimTime.FromSeconds(end.Time), c => { if (_hero.CurrentCast == cast) c.CancelCast(_hero); }, cmd.AbilityName);
            return;
        }

        if (_options.CastProofDebuffIds.TryGetValue(cmd.AbilityId, out var proof) && !AppliedDebuff(proof, end.Time))
        {
            _handledCommands.Add(end);
            var at = SimTime.FromSeconds(end.Time);
            if (at >= cast.EndTime) at = SimTime.FromMilliseconds(cast.EndTime.Milliseconds - 1);
            _ctx.ScheduleAt(at, c => { if (_hero.CurrentCast == cast) c.CancelCast(_hero); }, cmd.AbilityName);
            step.Note = (step.Note == null ? "" : step.Note + "; ") + $"The log completes {cmd.AbilityName} with no debuff: cancelled at its completion";
            return;
        }

        if (KeepsIssues) _verifier.CheckCastTime(_ctx, ability, engineCast, logCast!.Value);
        _ctx.SetCastCompletion(_hero, SimTime.FromSeconds(end.Time));
    }

    private void ReadyEarlySwing(Ability ability)
    {
        if (!ability.IsAutoAttack) return;
        var now = _ctx.CurrentTime;
        var cooldown = _hero.CooldownOf(ability);
        if (cooldown.ChargesAt(now) == 0 && cooldown.NextChargeAt - now <= SimTime.FromSeconds(_options.SwingToleranceSeconds)) cooldown.ResetAll();
    }

    private CastAttempt? CheckedCast(ReplayCommand cmd, Ability ability, EnemyTarget? target, PartyMember? member, ReplayCommand? end, ReplayStep step, ReplayResult result)
    {
        var refusals = _verifier.CastRefusals(_ctx, ability);
        if (refusals.Count > 0 && cmd.Kind == CommandKind.BeginCast && end?.Kind == CommandKind.CancelCast
            && refusals.All(r => r.Category is IssueCategory.GlobalCooldown or IssueCategory.Cooldown))
        {
            _handledCommands.Add(end);
            step.Note = $"Press while not ready ({string.Join("; ", refusals.Select(r => r.Message))}); the log never completed it";
            return null;
        }
        if (refusals.Count == 0) return _ctx.BeginCast(_hero, ability, target, member: member);
        foreach (var refusal in refusals) _verifier.Report(refusal);
        if (!_options.ForceCasts) return null;
        Force(step, result, cmd, $"Engine would refuse {cmd.AbilityName}: {string.Join("; ", refusals.Select(r => r.Message))}");
        return _ctx.BeginCast(_hero, ability, target, force: true, member: member);
    }

    private CastAttempt? UncheckedCast(ReplayCommand cmd, Ability ability, EnemyTarget? target, PartyMember? member, ReplayCommand? end, ReplayStep step, ReplayResult result)
    {
        var attempt = _ctx.BeginCast(_hero, ability, target, member: member);
        if (attempt.Succeeded) return attempt;
        if (cmd.Kind == CommandKind.BeginCast && end?.Kind == CommandKind.CancelCast && attempt.Refusal.Kind is CastRefusalKind.Cooldown or CastRefusalKind.GlobalCooldown)
        {
            _handledCommands.Add(end);
            step.Note = $"Press while not ready ({attempt.Reason}); the log never completed it";
            return null;
        }
        if (!_options.ForceCasts) return null;
        Force(step, result, cmd, $"Engine would refuse {cmd.AbilityName}: {attempt.Reason}");
        return _ctx.BeginCast(_hero, ability, target, force: true, member: member);
    }

    private HastedTimer? QueueFlushingTimer(ReplayCommand cmd)
    {
        if (_hero.QueueFlushingTick is not { } tick || !tick.Timer.IsActive) return null;
        var since = cmd.Time - tick.Timer.LastTick.TotalSeconds;
        if (since < 0 || since > PeriodicEffect.ServerFrameSeconds + _options.SameTickSeconds) return null;
        var times = LogHitTimes(tick.DamageLogId);
        var at = Array.BinarySearch(times, cmd.Time);
        if (at < 0) at = ~at - 1;
        return at >= 0 && cmd.Time - times[at] <= _options.SameTickSeconds ? tick.Timer : null;
    }

    private readonly Dictionary<int, double[]> _logHitTimes = new();

    private double[] LogHitTimes(int damageLogId)
    {
        if (_logHitTimes.TryGetValue(damageLogId, out var times)) return times;
        times = _script.Observations.Damage.Where(d => d.AbilityId == damageLogId).Select(d => d.Time).Order().ToArray();
        _logHitTimes[damageLogId] = times;
        return times;
    }

    private bool AppliedDebuff(int logId, double time) => _script.Observations.Auras.Any(a => a.AbilityId == logId
        && a.Source.Id == _script.Player.Id && a.Type is LogAuraType.ApplyDebuff or LogAuraType.RefreshDebuff
        && a.Time >= time - _options.SameTickSeconds && a.Time <= time + PeriodicEffect.ServerFrameSeconds);

    private static void Force(ReplayStep? step, ReplayResult result, ReplayCommand cmd, string why)
    {
        result.ForcedCasts.Add($"{cmd.Time:F3}s {why}");
        if (step != null) step.Note = (step.Note == null ? "" : step.Note + "; ") + "FORCED: " + why;
    }

    private void CompleteCast(ReplayCommand cmd)
    {
        if (FindAbility(cmd) == null) return;

        var current = _hero.CurrentCast;
        if (current != null && current.Ability.IsAbility(cmd.AbilityId))
        {
            _ctx.CompleteCast(_hero);
            return;
        }

        if (_lastCompletedCast is { } done && done.Ability.IsAbility(cmd.AbilityId) && cmd.Time - done.Time < CompletedCastWindowSeconds)
        {
            return;
        }

        if (KeepsIssues) _verifier.Report(_ctx, IssueCategory.Casts, IssueEntity.Ability(cmd.AbilityName), $"Log completed {cmd.AbilityName}, but the engine was not casting it", $"completed but not casting: {cmd.AbilityName}");
    }

    private void ApplyExternalAura(ReplayCommand cmd, ReplayResult result)
    {
        var onPlayer = cmd.Target?.Id == _script.Player.Id;
        Actor? actor = onPlayer ? _hero : cmd.Target == null ? null : _ctx.FindEnemy(cmd.Target.Id, cmd.Target.Instance);
        if (actor == null) return;

        var removed = cmd.AuraEventType is LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff;
        if (onPlayer && AnomalousResidue.ColourByLogId.TryGetValue(cmd.AbilityId, out var colour))
        {
            ChangeResidue(colour, removed ? 0 : cmd.Stack ?? (cmd.AuraEventType is LogAuraType.RefreshBuff ? null : 1));
            return;
        }

        var def = ExternalAuraDef(cmd.AbilityId, cmd.Source?.Id ?? 0);
        if (removed)
        {
            if (def != null) actor.Auras.Remove(def, _ctx.CurrentTime);
            if (onPlayer) _externalAurasOnPlayer.Remove(cmd.AbilityId);
            return;
        }

        if (def != null) actor.Auras.Apply(def, _ctx.CurrentTime, setStacks: cmd.Stack ?? 1);
        if (!onPlayer) return;
        _externalAurasOnPlayer[cmd.AbilityId] = cmd.AbilityName;
        if (def == null || def.Modifiers.Count == 0)
        {
            result.UnmodeledExternalAuras[cmd.AbilityName] = result.UnmodeledExternalAuras.GetValueOrDefault(cmd.AbilityName) + 1;
        }
    }

    private void ChangeResidue(Core.Customization.Gems.GemColor colour, int? stacks)
    {
        if (stacks is not { } count) return;
        Core.Dungeons.Affixes.AnomalousOrbs.SetResidue(_hero, colour, count, _ctx.CurrentTime);
    }

    private readonly Dictionary<AuraSource, AuraDef?> _externalDefs = new();

    private AuraDef? ExternalAuraDef(int logId, int sourceId)
    {
        if (_externalDefs.TryGetValue(new AuraSource(logId, sourceId), out var cached)) return cached;
        AuraDef? def = null;
        if (PartyBuffs.Find(logId) is { } buff
            && (buff.GiverTalentId is not { } talent || _script.Players.TryGetValue(sourceId.ToString(), out var giver) && giver.Talents.Contains(talent)))
        {
            def = buff.Aura with { Duration = SimTime.Infinite, MaxStacks = ExternalAuraMaxStacks, SourceId = sourceId };
            if (buff.ValueByGiverRank is { } byRank && _script.Players.TryGetValue(sourceId.ToString(), out var source))
            {
                var rank = source.GearTraits.GetValueOrDefault(buff.SigilName!)
                           + source.WeaponTraits.GetValueOrDefault((LogIds.AugmentationOffset + buff.SigilId).ToString());
                var value = byRank[Math.Clamp(rank, 1, byRank.Count) - 1];
                def = def with { Modifiers = def.Modifiers.Select(m => m with { Value = value }).ToArray() };
            }
        }
        _externalDefs[new AuraSource(logId, sourceId)] = def;
        return def;
    }

    private void StartFromLoggedResources()
    {
        foreach (var logged in LogResources.All.Where(l => l.StartsFromLog && _hero.ResourceDefs.Contains(l.Resource)))
        {
            SetFromFirstReading(logged, 0.0);
        }
    }

    private void SetFromFirstReading(LogResources.LogResource logged, double from)
    {
        var first = _script.Observations.Resources
            .Where(r => r.Time >= from && r.Resources.ContainsKey(logged.LogResourceType.ToString()))
            .OrderBy(r => r.Time).FirstOrDefault();
        if (first == null) return;
        var value = logged.EngineAmount(first.Resources[logged.LogResourceType.ToString()]);
        var resource = logged.Resource;
        _ctx.ScheduleAt(SimTime.FromSeconds(Math.Max(from, first.Time - FirstReadingLeadSeconds)), c =>
        {
            _hero.RegenerateResources(c.CurrentTime);
            var state = _hero.Resources.Get(resource);
            state.Current = Math.Min(state.Max, value);
        }, $"{resource.Name} from the log");
    }

    private void Die()
    {
        if (_replaysHealth)
        {
            _ctx.Kill(_ctx.HeroMember);
            return;
        }
        if (_hero.CurrentCast != null) _ctx.CancelCast(_hero);
        if (_hero.CurrentChannel != null) _ctx.StopChannel(_hero);
        _hero.TriggerDied(_ctx);
        var now = _ctx.CurrentTime;
        foreach (var aura in _hero.Auras.Active(now).ToList())
        {
            if (aura.LogId <= 0 || aura.Def.KeepsOnDeath || _hero.PassiveAuras.Contains(aura.Def) || _hero.SituationalAuras.Contains(aura.Def)) continue;
            _hero.Auras.Remove(aura.Def, now);
        }
    }

    private void Revive(double time)
    {
        if (_replaysHealth) _ctx.Revive(_ctx.HeroMember, Core.Customization.CommonAbilities.Revive.HealthShare);
        foreach (var logged in LogResources.All.Where(l => _hero.ResourceDefs.Contains(l.Resource)))
        {
            SetFromFirstReading(logged, time);
        }
    }

    private void FireDefensiveProcs()
    {
        foreach (var proc in _hero.DefensiveProcs)
        {
            if (proc.SimTriggered) continue;
            if (ProcEvidence.For(proc.ProcKey) is not { } evidence)
            {
                _verifier.Report(_ctx, IssueCategory.Procs, IssueEntity.Proc(proc.ProcKey), $"Defensive proc '{proc.ProcKey}' has no evidence listed in ProcEvidence; it never fires",
                    $"proc without evidence: {proc.ProcKey}");
                continue;
            }
            foreach (var (time, target) in ProcEvidence.Times(_script, evidence, _hero))
            {
                _ctx.Schedule(SimTime.FromSeconds(Math.Max(0.0, time - evidence.MinDelaySeconds)), c =>
                {
                    var enemy = target == null ? _hero.CurrentTarget : c.FindEnemy(target.Id, target.Instance) ?? _hero.CurrentTarget;
                    if (c.Outcomes.RollProc(proc.ProcKey, 1.0, c, enemy)) proc.Fire(c, enemy);
                }, proc.ProcKey.Name);
            }
        }
    }

    private void FollowSituationalAuras()
    {
        var otherRanks = Core.Customization.Gems.Ruby.SituationalNodeAuras.Where(a => !_hero.SituationalAuras.Contains(a));
        foreach (var aura in _hero.SituationalAuras.Concat(otherRanks).Concat(_replaysHealth ? _hero.LoggedSituationalAuras : []))
        {
            var events = _script.Observations.Auras
                .Where(a => a.AbilityId == aura.LogId && a.Target.Id == _script.Player.Id)
                .OrderBy(a => a.Time).ToList();
            _hero.Auras.Remove(aura, SimTime.Zero);
            var bound = _hero.SituationalAuras.Contains(aura);
            if (events.FirstOrDefault() is { IsLoss: true }
                || (bound && events.Count == 0 && aura.Changes(AuraDef.MaskOf(StatType.PrimaryAttributeMultiplier))))
            {
                _hero.Auras.Apply(aura, SimTime.Zero);
            }
            foreach (var auraEvent in events)
            {
                _ctx.Schedule(SimTime.FromSeconds(Math.Max(0.0, auraEvent.Time)), c =>
                {
                    if (auraEvent.Type is LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff) c.Player.Auras.Remove(aura, c.CurrentTime);
                    else if (auraEvent.IsGain || auraEvent.Stack != null)
                    {
                        var held = c.Player.Auras.GetStacks(aura, c.CurrentTime);
                        var refresh = auraEvent.Type is LogAuraType.RefreshBuff or LogAuraType.RefreshDebuff;
                        c.Player.Auras.Apply(aura, c.CurrentTime, setStacks: auraEvent.Stack ?? (refresh && held > 0 ? held : 1));
                    }
                }, $"{aura.Name} (log)");
            }
        }
    }

    private void FollowTranquilResolve()
    {
        foreach (var aura in Core.Customization.Gems.Diamond.TranquilResolveAuras)
        {
            var held = aura with { Duration = SimTime.Infinite };
            var events = _script.Observations.Auras
                .Where(a => a.AbilityId == aura.LogId && a.Target.Id == _script.Player.Id)
                .OrderBy(a => a.Time).ToList();
            if (events.FirstOrDefault() is { IsLoss: true }) _hero.Auras.Apply(held, SimTime.Zero);
            foreach (var auraEvent in events)
            {
                _ctx.Schedule(SimTime.FromSeconds(auraEvent.Time + _options.SameTickSeconds), c =>
                {
                    if (auraEvent.IsLoss) c.Player.Auras.Remove(held, c.CurrentTime);
                    else if (auraEvent.IsGain) c.Player.Auras.Apply(held, c.CurrentTime);
                }, $"{aura.Name} (log)");
            }
        }
    }

    private void FollowMemberAuras()
    {
        foreach (var aura in _hero.MemberAuras)
        {
            foreach (var events in _script.Observations.Auras
                         .Where(a => a.AbilityId == aura.LogId && a.Source.Id == _script.Player.Id)
                         .GroupBy(a => a.Target.Id))
            {
                if (_health!.Member(events.Key) is not { } member) continue;
                var ordered = events.OrderBy(a => a.Time).ToList();
                var unbounded = aura with { Duration = SimTime.Infinite };
                if (ordered[0].IsLoss) member.Actor.Auras.Apply(unbounded, SimTime.Zero);
                foreach (var auraEvent in ordered)
                {
                    _ctx.Schedule(SimTime.FromSeconds(Math.Max(0.0, auraEvent.Time)), c =>
                    {
                        if (auraEvent.IsLoss) member.Actor.Auras.Remove(unbounded, c.CurrentTime);
                        else if (auraEvent.IsGain) member.Actor.Auras.Apply(unbounded, c.CurrentTime);
                    }, $"{aura.Name} (log)");
                }
            }
        }
    }

    private readonly Dictionary<int, MemberEffectTally> _memberEffects = new();

    private void FollowMemberAbsorbed()
    {
        var player = _script.Player.Id;
        foreach (var part in _script.Observations.Absorbed)
        {
            if (part.Source != player || part.Target == player || part.Amount <= 0 || _health!.Member(part.Target) is not { } member) continue;
            _ctx.Schedule(SimTime.FromSeconds(Math.Max(0.0, part.Time)),
                c => _hero.TakeLoggedMemberAbsorbed(c, member, part.AbilityId, part.Amount), "Absorbed (log)");
        }
    }

    private double _carriedStaminaFactor = 1.0;

    private void CarryOverExternalAuras()
    {
        var before = _hero.Auras.Fold(StatType.Stamina, 1.0);
        foreach (var events in _script.Commands.Where(c => c.Kind == CommandKind.ExternalAura && c.Target?.Id == _script.Player.Id)
                     .GroupBy(c => new AuraSource(c.AbilityId, c.Source?.Id ?? 0)))
        {
            var first = events.OrderBy(c => c.Time).First();
            if (first.AuraEventType is not (LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff)) continue;
            if (ExternalAuraDef(first.AbilityId, events.Key.Source) is not { } def || _hero.Auras.HasAura(def, SimTime.Zero)) continue;
            _hero.Auras.Apply(def, SimTime.Zero);
        }
        _carriedStaminaFactor = _hero.Auras.Fold(StatType.Stamina, 1.0) / before;
    }

    private void CarryOverAuras()
    {
        var defs = ModeledAuras.Defs(_hero);
        foreach (var events in _script.Observations.Auras.Where(a => a.Target.Id == _script.Player.Id).GroupBy(a => a.AbilityId))
        {
            var first = events.OrderBy(a => a.Time).First();
            if (first.Type != LogAuraType.RemoveBuff || !defs.TryGetValue(first.AbilityId, out var def)) continue;
            if (_hero.SituationalAuras.Contains(def) || _hero.Auras.HasAura(def, SimTime.Zero)) continue;
            var carried = def with { Duration = SimTime.Infinite };
            _hero.Auras.Apply(carried, SimTime.Zero);
            _ctx.ScheduleAt(SimTime.FromSeconds(first.Time), c =>
            {
                if (_hero.Auras.Get(carried, c.CurrentTime) is { } aura && ReferenceEquals(aura.Def, carried)) _hero.Auras.Remove(carried, c.CurrentTime);
            }, $"{def.Name} carried over");
        }
    }

    private ReplayStep BeginStep(ReplayCommand cmd, int index) => new()
    {
        Index = index,
        Time = cmd.Time,
        Kind = cmd.Kind.LogText(),
        AbilityId = cmd.AbilityId,
        AbilityName = cmd.AbilityName,
        Target = cmd.Target is { Id: > 0 } target ? target.ToString() : null,
        ActiveEnemies = _ctx.ActiveEnemies.Count(),
        ExternalAurasOnPlayer = FreeDice ? [] : _externalAurasOnPlayer.Values.Distinct().OrderBy(n => n).ToList(),
    };

    private readonly Dictionary<EnemyTarget, double> _loggedEnemyHealth = new();

    private readonly LogAuraTimeline? _logAuras;
    private Dictionary<int, AuraDef>? _modeledAuras;
    private HashSet<int>? _sharedAuraIds;

    private void SyncToLog(ReplayStep step, ReplayCommand cmd)
    {
        var now = _ctx.CurrentTime;
        var changes = new List<string>();
        foreach (var check in step.Resources.Where(c => !c.Matches))
        {
            var resource = _hero.ResourceDefs.FirstOrDefault(r => r.Name == check.Resource);
            if (resource == null) continue;
            var state = _hero.Resources.Get(resource);
            state.Current = Math.Clamp(check.Log, 0.0, state.Max);
            changes.Add($"{check.Resource} {check.Engine:0.##} -> {state.Current:0.##}");
        }
        _modeledAuras ??= ModeledAuras.Defs(_hero);
        _sharedAuraIds ??= _script.Observations.Auras
            .Where(a => a.Target.Id == _script.Player.Id)
            .GroupBy(a => a.AbilityId)
            .Where(g => g.Select(a => a.Source.Id).Distinct().Count() > 1)
            .Select(g => g.Key)
            .ToHashSet();
        foreach (var check in step.Auras.Where(c => !c.Matches))
        {
            if (_sharedAuraIds.Contains(check.LogId) || !_modeledAuras.TryGetValue(check.LogId, out var def)) continue;
            if (check.LogStacks == 0) _hero.Auras.Remove(def, now);
            else _hero.Auras.Apply(def, now, setStacks: check.LogStacks);
            changes.Add($"{check.Aura} {check.EngineStacks} -> {check.LogStacks} stacks");
        }
        if (FindAbility(cmd)?.RecastEnds is { } toggled && _hero.Auras.HasAura(toggled, now)
            && _logAuras!.GainedAfterAbsence(toggled.LogId, cmd.Time, _options.AuraToleranceSeconds))
        {
            _hero.Auras.Remove(toggled, now);
            changes.Add($"{toggled.Name} 1 -> 0 stacks");
        }
        if (changes.Count > 0) step.Note = (step.Note == null ? "" : step.Note + "; ") + "Synced to the log: " + string.Join(", ", changes);
    }

    private bool Halt(ReplayResult result)
    {
        if (_verifier.PendingIssues.Count == 0 || !_options.StopOnFirstFailure)
        {
            _verifier.PendingIssues.Clear();
            return false;
        }
        var firstStep = _verifier.PendingIssues.Min(i => i.Step);
        result.HaltedAt = result.Steps.FirstOrDefault(s => s.Index == firstStep) ?? result.Steps.LastOrDefault();
        result.HaltIssues.AddRange(_verifier.PendingIssues);
        return true;
    }


    private Ability? FindAbility(ReplayCommand cmd) =>
        _hero.Abilities.FirstOrDefault(a => a.IsAbility(cmd.AbilityId))
        ?? _hero.Abilities.FirstOrDefault(a => a.Name.Equals(cmd.AbilityName, StringComparison.OrdinalIgnoreCase));

    private EnemyTarget? ResolveTarget(UnitRef? target)
    {
        if (target == null || target.Id <= 0) return null;
        var enemy = _ctx.FindEnemy(target.Id, target.Instance);
        return enemy is { IsSleeping: false } ? enemy : null;
    }

    private static Dictionary<ReplayCommand, ReplayCommand> MatchCastEnds(List<ReplayCommand> commands)
    {
        var result = new Dictionary<ReplayCommand, ReplayCommand>();
        ReplayCommand? open = null;
        foreach (var cmd in commands)
        {
            if (cmd.Kind == CommandKind.BeginCast) open = cmd;
            else if (cmd.Kind is CommandKind.CompleteCast or CommandKind.CancelCast && open?.AbilityId == cmd.AbilityId)
            {
                result[open] = cmd;
                open = null;
            }
        }
        return result;
    }

    private readonly record struct CompletedCast(Ability Ability, double Time);

    private readonly record struct CommandLeads(double Arise, double ChannelStop);

    private readonly record struct AuraSource(int LogId, int Source);
}

public sealed class LogAuraTimeline
{
    private readonly List<LogAura> _events;
    private readonly HashSet<int> _tracked;
    private readonly Dictionary<int, string> _names = new();

    public LogAuraTimeline(IEnumerable<LogAura> playerAuraEvents, IEnumerable<int> modeledLogIds, Func<int, int> engineStacks,
        IEnumerable<PlayerTick>? playerTicks = null)
    {
        _engineStacks = engineStacks;
        _events = WithoutReplacedRemovals(InhibitedAuras.Read(playerAuraEvents.OrderBy(e => e.Time).ToList()), playerTicks ?? []);
        _tracked = modeledLogIds.ToHashSet();
        foreach (var auraEvent in _events)
        {
            if (_names.TryAdd(auraEvent.AbilityId, auraEvent.AbilityName) && auraEvent.Type is LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff) _initial[auraEvent.AbilityId] = 1;
        }
    }

    private readonly Dictionary<int, int> _initial = new();
    private readonly Func<int, int> _engineStacks;

    public const double ReplacedRemovalSeconds = 0.005;

    private static List<LogAura> WithoutReplacedRemovals(List<LogAura> events, IEnumerable<PlayerTick> playerTicks)
    {
        var ticks = playerTicks.GroupBy(t => new TickSource(t.AbilityId, t.Source)).ToDictionary(g => g.Key, g => g.Select(t => t.Time).Order().ToList());
        if (ticks.Count == 0) return events;
        var dropped = new HashSet<LogAura>();
        for (var i = 0; i < events.Count; i++)
        {
            var removal = events[i];
            if (removal.Type is not (LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff)) continue;
            if (!ticks.TryGetValue(new TickSource(removal.AbilityId, removal.Source.Id), out var times)) continue;
            var replaced = false;
            for (var j = i - 1; j >= 0 && removal.Time - events[j].Time <= ReplacedRemovalSeconds; j--)
            {
                var auraEvent = events[j];
                if (auraEvent.AbilityId == removal.AbilityId && auraEvent.Source.Id == removal.Source.Id && auraEvent.Type is LogAuraType.ApplyBuff or LogAuraType.ApplyDebuff) { replaced = true; break; }
            }
            if (!replaced) continue;
            var next = double.PositiveInfinity;
            for (var j = i + 1; j < events.Count; j++)
                if (events[j].AbilityId == removal.AbilityId) { next = events[j].Time; break; }
            var tick = times.BinarySearch(removal.Time);
            tick = tick < 0 ? ~tick : tick + 1;
            while (tick < times.Count && times[tick] <= removal.Time) tick++;
            if (tick < times.Count && times[tick] < next) dropped.Add(removal);
        }
        return dropped.Count == 0 ? events : events.Where(e => !dropped.Contains(e)).ToList();
    }

    public bool IsTracked(int logId) => logId > 0 && _tracked.Contains(logId);

    public string NameOf(int logId) => _names.TryGetValue(logId, out var name) ? $"{name} ({logId})" : logId.ToString();

    public Dictionary<int, int> TrackedStateAt(double time) =>
        StacksAt(time).Where(kv => kv.Value > 0 && IsTracked(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);

    public IEnumerable<double> ChangeTimesBetween(double from, double to) =>
        _events.Where(e => e.Time >= from && e.Time <= to).Select(e => e.Time).Distinct();

    public bool GainedAfterAbsence(int logId, double time, double seconds)
    {
        var gained = false;
        foreach (var auraEvent in _events)
        {
            if (auraEvent.AbilityId != logId || auraEvent.Time < time - seconds) continue;
            if (auraEvent.Time > time + seconds) break;
            if (auraEvent.Time < time - ShownBeforeCastSeconds) return false;
            gained |= auraEvent.Type is LogAuraType.ApplyBuff or LogAuraType.ApplyDebuff;
        }
        return gained && StacksAt(time - seconds).GetValueOrDefault(logId) == 0;
    }

    private const double ShownBeforeCastSeconds = 0.001;

    public List<string> UntrackedActiveAt(double time) =>
        StacksAt(time).Where(kv => kv.Value > 0 && !IsTracked(kv.Key)).Select(kv => _names[kv.Key]).OrderBy(n => n).ToList();

    private Dictionary<int, int> StacksAt(double time)
    {
        var stacks = new Dictionary<int, int>(_initial);
        foreach (var auraEvent in _events)
        {
            if (auraEvent.Time > time) break;
            switch (auraEvent.Type)
            {
                case LogAuraType.ApplyBuff or LogAuraType.ApplyDebuff or LogAuraType.ApplyBuffStack or LogAuraType.ApplyDebuffStack or LogAuraType.RemoveBuffStack or LogAuraType.RemoveDebuffStack:
                    stacks[auraEvent.AbilityId] = auraEvent.Stack == InhibitedAuras.StackNotLogged ? _engineStacks(auraEvent.AbilityId) : auraEvent.Stack ?? 1;
                    break;
                case LogAuraType.RefreshBuff or LogAuraType.RefreshDebuff:
                    if (stacks.GetValueOrDefault(auraEvent.AbilityId) == 0) stacks[auraEvent.AbilityId] = auraEvent.Stack ?? 1;
                    break;
                case LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff:
                    stacks[auraEvent.AbilityId] = 0;
                    break;
            }
        }
        return stacks;
    }

    private readonly record struct TickSource(int AbilityId, int Source);
}
