using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

internal sealed class HealthReplay
{
    private const double ReflectedSlackSeconds = 0.0005;

    private readonly ReplayScript _script;
    private readonly SimulationContext _ctx;
    private readonly Hero _hero;
    private readonly ReplayOptions _options;
    private readonly LogOutcomeSource? _oracle;
    private readonly bool _records;
    private readonly int _playerId;
    private readonly Dictionary<int, PartyMember> _members = new();
    private readonly Dictionary<PartyMember, int> _actorIds = new(ReferenceEqualityComparer.Instance);
    private readonly Prepared _prepared;
    private readonly Dictionary<UnitRef, EnemyTarget> _unknownEnemies = new();
    private LogHitTaken? _hit;
    private double _hitExternal, _externalTaken;

    public HealthReplay(ReplayScript script, SimulationContext ctx, Hero hero, ReplayOptions options, LogOutcomeSource? oracle)
    {
        _script = script;
        _ctx = ctx;
        _hero = hero;
        _options = options;
        _oracle = oracle;
        _records = oracle != null;
        _playerId = script.Player.Id;
        _prepared = PreparedScripts.TryGetValue(script, out var prepared) && prepared.AbsorbedPairSeconds == options.AbsorbedPairSeconds
            ? prepared
            : Prepare(script, options.AbsorbedPairSeconds);
        PreparedScripts.AddOrUpdate(script, _prepared);
        MakeParty();
        if (oracle != null)
        {
            oracle.HealTargetIds = _actorIds;
            oracle.LogHeals = script.Observations.Heals.Where(h => h.Source == _playerId).ToList();
        }
    }

    public PartyMember? Member(int actorId) => actorId == _playerId ? _ctx.HeroMember : _members.GetValueOrDefault(actorId);

    public List<HitTakenPair> HitsTaken { get; } = new();
    public List<HealPair> Heals { get; } = new();
    public List<AbsorbApplication> AbsorbApplications { get; } = new();
    public Dictionary<int, double> EngineAbsorbed { get; } = new();
    public Dictionary<int, double> ExternalAbsorbed { get; } = new();
    public List<HealthReading> Readings { get; } = new();
    public IncomingOutcomes ExpectedOutcomes { get; private set; } = IncomingOutcomes.None;

    private void MakeParty()
    {
        var others = new List<OtherMember>();
        foreach (var (key, player) in _script.Players.OrderBy(p => int.TryParse(p.Key, out var id) ? id : int.MaxValue))
        {
            if (!int.TryParse(key, out var id) || id == _playerId || player.Hero is not { } heroName) continue;
            if (GameHeroData.ByName(heroName) is not { } record) continue;
            others.Add(new OtherMember(id, new PartyMemberSpec(player.Name ?? heroName, record.Role, record.Name, player.Stamina, player.Armor)));
        }
        _ctx.MakeParty(others.Select(o => o.Spec));
        for (var i = 0; i < others.Count; i++)
        {
            var member = _ctx.Party[i + 1];
            _members[others[i].Id] = member;
            _actorIds[member] = others[i].Id;
        }
        _actorIds[_ctx.HeroMember] = _playerId;
    }

    private int _next;

    public double NextTime => _next < _prepared.Logged.Count ? _prepared.Logged[_next].Time : double.PositiveInfinity;

    public void DealNext()
    {
        var (_, hit, heal) = _prepared.Logged[_next++];
        if (hit is { FromPlayer: true }) TakeFromPlayer(hit);
        else if (hit != null) Take(hit);
        else HealFromOther(heal!);
    }

    public void Begin()
    {
        _ctx.HeroMember.ExternalAbsorbs += (_, amount, _) => _externalTaken = _hit == null ? 0.0 : Math.Min(_hitExternal, amount);
        _ctx.HeroMember.IncomingDamageFactors += (_, ctx) => _hit is { } hit && RunicAegis.FactorOn(hit.AbilityId) is var factor && factor != 1.0
            && _hero.Auras.Active(ctx.CurrentTime).Any(a => a.LogId == RunicAegis.Aura.LogId) ? factor : 1.0;
        _ctx.HeroMember.IncomingDamageFactors += (_, ctx) => _hit is { AbilityId: ShadowLordsWeakness.AuraAbilityId } hit
            ? ShadowLordsWeakness.FactorOn(hit.AbilityId, _hero.Auras.Active(ctx.CurrentTime).Where(a => a.LogId == ShadowLordsWeakness.Aura.LogId).Sum(a => a.Stacks))
            : 1.0;
        _ctx.HeroMember.IncomingDamageFactors += (_, ctx) => _hit is { AbilityId: StormShield.AffixAbilityId }
            && !_hero.Auras.Active(ctx.CurrentTime).Any(a => a.LogId == StormShield.Shield.LogId)
            ? StormShield.Constants.ShieldBuffIncomingDamageMultiplier : 1.0;
        _next = 0;
        foreach (var applied in _script.Observations.Absorbs.Where(a => a.IsApplication && a.Target == _playerId && IsLoggedAbsorb(a.Source, a.AbilityId)))
        {
            AbsorbApplications.Add(new AbsorbApplication(applied.AbilityId, applied.AbilityName, applied.Source == _playerId, applied.Target, applied.Time,
                applied.Absorb ?? 0.0));
        }
        if (!_records) return;
        _hero.OnHealingDone += (done, ability, member, ctx) =>
        {
            var (request, log) = _oracle!.TakeHeal();
            var id = ability == null ? 0 : request.AbilityId;
            var name = ability?.Name ?? log?.AbilityName ?? HealingReport.NoAbilityName;
            var half = request.Spread * Core.Engine.IncomingRolls.SpreadRollHalfWidth;
            Heals.Add(new HealPair(id, name, _actorIds.GetValueOrDefault(member, -1), ctx.CurrentTime.TotalSeconds, done,
                done.Raw * (1 - half), done.Raw * (1 + half), log));
        };
        _hero.OnAbsorbApplied += (absorb, member, ctx) =>
            AbsorbApplications.Add(new AbsorbApplication(LogIds.Effect(absorb.EffectId), absorb.Ability?.Name ?? $"Effect {absorb.EffectId}", true,
                _actorIds.GetValueOrDefault(member, -1), ctx.CurrentTime.TotalSeconds, absorb.Amount));
        _hero.OnAbsorbed += (absorb, _, amount, _) =>
        {
            var id = LogIds.Effect(absorb.EffectId);
            EngineAbsorbed[id] = EngineAbsorbed.GetValueOrDefault(id) + amount;
        };
    }

    public void Execute(ReplayCommand cmd)
    {
        if (cmd.Member is not { } id || !_members.TryGetValue(id, out var member)) return;
        switch (cmd.Kind)
        {
            case CommandKind.MemberHealth:
                member.Health.Set(cmd.Hp, _ctx);
                break;
            case CommandKind.MemberDeath:
                _ctx.Kill(member);
                break;
            case CommandKind.MemberRevive:
                _ctx.Revive(member, Core.Customization.CommonAbilities.Revive.HealthShare);
                break;
        }
    }

    private void Take(LogHitTaken hit)
    {
        var member = _ctx.HeroMember;
        if (member.Health.IsDead) return;
        var enemy = _ctx.FindEnemy(hit.Source.Id, hit.Source.Instance) ?? UnknownEnemy(hit.Source);
        var (school, flags) = _prepared.Terms(hit);
        var chances = _ctx.IncomingChances(member, enemy, flags);
        var crit = IncomingOutcomes.FromHitType(hit.HitType) == IncomingHitOutcome.Crit;
        var amount = hit.Immune ? 0.0 : crit ? hit.Unmitigated / enemy.CritMultiplier : hit.Unmitigated;
        var before = member.Health.Current;
        if (_records) TakeLoggedResources(hit);
        var armor = _records ? _ctx.MemberStat(member, StatType.Armor) : 0.0;
        _hit = hit;
        _hitExternal = _prepared.ExternalParts.GetValueOrDefault(hit);
        _externalTaken = 0.0;
        if (_oracle != null)
        {
            _oracle.HitTaken = hit;
            _oracle.AbsorbCrits = AbsorbCrits(hit);
        }
        var taken = _ctx.DealDamageTo(member, new IncomingHit(enemy, hit.AbilityId, hit.AbilityName, amount, school, flags, hit.Tick));
        if (_oracle != null)
        {
            _oracle.HitTaken = null;
            _oracle.AbsorbCrits = null;
        }
        _hit = null;
        ExpectedOutcomes = ExpectedOutcomes.Add(IncomingOutcomes.Expected(chances));
        if (!_records) return;
        if (hit.Immune) taken = taken with { Unmitigated = hit.Unmitigated, Mitigated = hit.Unmitigated };
        var hookParts = HookParts(hit);
        HitsTaken.Add(new HitTakenPair(hit, taken, school, flags, chances, IncomingHitTerms.CreatureHitOf(hit.AbilityId, _prepared.LoggedIds) == null, hookParts, armor));
        if (taken.Outcome is not (IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry))
        {
            foreach (var (absorbId, byHero, part) in ExternalShares(hit, _externalTaken))
            {
                var tally = byHero ? EngineAbsorbed : ExternalAbsorbed;
                tally[absorbId] = tally.GetValueOrDefault(absorbId) + part;
            }
        }
        if (hit.Hp is { } hp && hit.MaxHp is { } max)
        {
            var health = Paused(hit.Time) ? hp + hit.HealthAmount + Math.Max(hit.Overkill, 0.0) : HitTakenPair.HealthAfter(hit, hp, hookParts);
            Check(hit.Time, health, max, before, member.Health.Current);
        }
    }

    private bool Paused(double time)
    {
        foreach (var (from, to) in _prepared.PausedSpans)
        {
            if (time >= from && time <= to) return true;
        }
        return false;
    }

    private void TakeFromPlayer(LogHitTaken hit)
    {
        var member = _ctx.HeroMember;
        if (member.Health.IsDead || hit.Immune) return;
        var unlogged = hit.MitigationUnlogged && _prepared.AllSharesOf.TryGetValue(hit, out var parts) ? parts.Sum(p => p.Amount) : 0.0;
        var total = hit.Absorbed + unlogged + HitTakenPair.HealthLoss(hit, HookParts(hit) - unlogged);
        var rest = Math.Max(total - _prepared.ExternalParts.GetValueOrDefault(hit), 0.0);
        if (_oracle != null) _oracle.AbsorbCrits = AbsorbCrits(hit);
        member.TakeMitigatedDamage(rest, _ctx);
        if (_oracle != null) _oracle.AbsorbCrits = null;
    }

    private List<LogResources.LogResource>? _hitResources;

    private void TakeLoggedResources(LogHitTaken hit)
    {
        _hitResources ??= LogResources.All.Where(l => l.AtHitsTaken && _hero.ResourceDefs.Contains(l.Resource)).ToList();
        foreach (var logged in _hitResources)
        {
            if (hit.ResourceShare(logged.LogResourceType) is not { } share) continue;
            var state = _hero.Resources.Get(logged.Resource);
            state.Current = Math.Clamp(share * state.Max, 0.0, state.Max);
        }
    }

    private void HealFromOther(LogHeal heal)
    {
        var health = _ctx.HeroMember.Health;
        if (health.IsDead) return;
        var before = health.Current;
        var restored = health.Restore(heal.Raw, _ctx);
        if (_records && heal.Source == _playerId)
        {
            Heals.Add(new HealPair(heal.AbilityId, heal.AbilityName, _playerId, heal.Time, new HealingDone(restored, heal.Raw - restored, heal.Crit, heal.Tick),
                heal.Raw, heal.Raw, heal));
        }
        if (_records && heal.Hp is { } hp && heal.MaxHp is { } max) Check(heal.Time, hp, max, before, health.Current);
    }

    private void Check(double time, double hp, double max, double before, double after)
    {
        var health = _ctx.HeroMember.Health;
        if (health.IsDead || max <= 0) return;
        var engine = Math.Abs(after - hp) <= Math.Abs(before - hp) ? after : before;
        var corrected = Math.Abs(engine - hp) > _options.HealthCorrectionShare * max;
        if (corrected) health.Set(hp, _ctx);
        Readings.Add(new HealthReading(time, hp, max, engine, health.Max, corrected));
    }

    private EnemyTarget UnknownEnemy(UnitRef source)
    {
        if (!_unknownEnemies.TryGetValue(source, out var enemy)) _unknownEnemies[source] = enemy = new EnemyTarget(source.Id, source.Instance, ReplayScriptBuilder.EnvironmentActorName);
        return enemy;
    }

    private sealed record Prepared(double AbsorbedPairSeconds, Func<LogHitTaken, HitTerms> Terms,
        Dictionary<LogHitTaken, double> ExternalParts, Dictionary<LogHitTaken, List<LogAbsorbed>> SharesOf,
        Dictionary<LogHitTaken, List<LogAbsorbed>> AllSharesOf, List<LoggedEvent> Logged,
        List<TimeWindow> PausedSpans, IReadOnlySet<int> LoggedIds);

    private static List<TimeWindow> PausedSpansOf(ReplayScript script)
    {
        var logId = LogIds.Effect(Core.Heroes.Aeona.Abilities.EpochBreak.MemberEffectId);
        var events = script.Observations.Auras.Where(a => a.AbilityId == logId && a.Target.Id == script.Player.Id).OrderBy(a => a.Time).ToList();
        var spans = new List<TimeWindow>();
        for (var i = 0; i < events.Count; i++)
        {
            if (!events[i].IsGain) continue;
            var end = events.Skip(i + 1).FirstOrDefault(a => a.IsLoss);
            spans.Add(new TimeWindow(events[i].Time, end?.Time ?? events[i].Time + Core.Heroes.Aeona.Abilities.EpochBreak.AbilityDuration));
        }
        return spans;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ReplayScript, Prepared> PreparedScripts = new();

    private static bool IsLoggedAbsorb(int player, int source, int absorbId) =>
        source != player || FollowedGemEffects.Absorbs.Contains(absorbId) || absorbId == BoonShieldLogId;

    public static readonly int BoonShieldLogId = LogIds.Effect(Core.Dungeons.Affixes.EiraTheWhiteWitch.TheWhiteWitchsBoonShieldEffectId);

    private bool IsLoggedAbsorb(int source, int absorbId) => IsLoggedAbsorb(_playerId, source, absorbId);

    private static Prepared Prepare(ReplayScript script, double pairSeconds)
    {
        var player = script.Player.Id;
        var allShares = PairAbsorbed(script, pairSeconds);
        var shares = new Dictionary<LogHitTaken, List<LogAbsorbed>>(ReferenceEqualityComparer.Instance);
        var parts = new Dictionary<LogHitTaken, double>(ReferenceEqualityComparer.Instance);
        foreach (var (hit, all) in allShares)
        {
            var loggedParts = all.Where(a => IsLoggedAbsorb(player, a.Source, a.AbilityId)).ToList();
            if (loggedParts.Count == 0) continue;
            shares[hit] = loggedParts;
            parts[hit] = loggedParts.Sum(p => p.Amount);
        }
        var logged = script.Observations.HitsTaken.Concat(script.Observations.HitsFromPlayers)
            .Select((h, i) => new OrderedEvent(h.Time, 0, i, h, null))
            .Concat(script.Observations.Heals.Where(h => h.Target == player && (h.Source != player || FollowedGemEffects.Heals.Contains(h.AbilityId))).Select((h, i) => new OrderedEvent(h.Time, 1, i, null, h)))
            .OrderBy(e => e.Time).ThenBy(e => e.Kind).ThenBy(e => e.Index)
            .Select(e => new LoggedEvent(e.Time, e.Hit, e.Heal)).ToList();
        return new Prepared(pairSeconds, IncomingHitTerms.For(script.Observations.HitsTaken), parts, shares, allShares, logged, PausedSpansOf(script), IncomingHitTerms.LoggedIds(script.Observations.HitsTaken));
    }

    internal static Dictionary<LogHitTaken, List<LogAbsorbed>> PairAbsorbed(ReplayScript script, double pairSeconds)
    {
        var player = script.Player.Id;
        var hits = script.Observations.HitsTaken.Concat(script.Observations.HitsFromPlayers).OrderBy(h => h.Time).ToList();
        var hitKeys = hits.Select(h => new SourceAbility(h.Source, h.AbilityId)).ToHashSet();
        var byHit = script.Observations.Absorbed
            .Where(a => a.Target == player)
            .GroupBy(a => HitKey(hitKeys, a.Attacker, a.HitAbilityId ?? 0))
            .ToDictionary(g => g.Key, g => g.OrderBy(a => a.Time).ToList());
        var claimed = new HashSet<LogAbsorbed>(ReferenceEqualityComparer.Instance);
        var shares = new Dictionary<LogHitTaken, List<LogAbsorbed>>(ReferenceEqualityComparer.Instance);
        var first = new Dictionary<SourceAbility, int>();
        var dealtTimes = script.Observations.Damage.Select(d => d.Time).Order().ToList();
        foreach (var hit in hits)
        {
            if (!byHit.TryGetValue(new SourceAbility(hit.Source, hit.AbilityId), out var events)) continue;
            var from = first.GetValueOrDefault(new SourceAbility(hit.Source, hit.AbilityId));
            while (from < events.Count && events[from].Time < hit.Time - pairSeconds) from++;
            first[new SourceAbility(hit.Source, hit.AbilityId)] = from;
            var candidates = new List<LogAbsorbed>();
            for (var i = from; i < events.Count && events[i].Time <= hit.Time + pairSeconds; i++)
            {
                if (!claimed.Contains(events[i])) candidates.Add(events[i]);
            }
            var taken = new List<LogAbsorbed>();
            var reflected = IsReflected(hit, player, dealtTimes);
            var sum = 0.0;
            foreach (var absorbed in candidates.OrderBy(e => Math.Abs(e.Time - hit.Time)))
            {
                if (reflected ? taken.Any(t => t.Source == absorbed.Source && t.AbilityId == absorbed.AbilityId) : sum + absorbed.Amount > hit.Absorbed + taken.Count + 1) continue;
                taken.Add(absorbed);
                sum += absorbed.Amount;
            }
            if (taken.Count == 0) continue;
            foreach (var part in taken) claimed.Add(part);
            shares[hit] = taken.OrderBy(e => e.Time).ToList();
        }
        return shares;
    }

    public const double ReflectedSeconds = 0.005;

    private static bool IsReflected(LogHitTaken hit, int player, List<double> dealtTimes)
    {
        if (!hit.MitigationUnlogged || hit.Source.Id != player || HookEffects.Contains(hit.AbilityId)) return false;
        var at = dealtTimes.BinarySearch(hit.Time - ReflectedSeconds - ReflectedSlackSeconds);
        if (at < 0) at = ~at;
        return at < dealtTimes.Count && dealtTimes[at] <= hit.Time + ReflectedSeconds + ReflectedSlackSeconds;
    }

    private static SourceAbility HitKey(HashSet<SourceAbility> hitKeys, UnitRef attacker, int hitAbilityId) =>
        !hitKeys.Contains(new SourceAbility(attacker, hitAbilityId)) && hitKeys.Contains(new SourceAbility(attacker, LogIds.Effect(hitAbilityId)))
            ? new SourceAbility(attacker, LogIds.Effect(hitAbilityId))
            : new SourceAbility(attacker, hitAbilityId);

    public static readonly IReadOnlySet<int> HookEffects = new HashSet<int> { 1002739, 1002666 };

    private Dictionary<int, bool>? AbsorbCrits(LogHitTaken hit)
    {
        if (hit.AbsorbBefore is not { } before || hit.AbsorbLeft is not { } after || !_prepared.AllSharesOf.TryGetValue(hit, out var shares)) return null;
        var parts = shares.Where(p => !HookEffects.Contains(p.AbilityId)).GroupBy(p => p.AbilityId).Select(g => new AbsorbPart(g.Key, g.Sum(p => p.Amount))).ToList();
        var now = _ctx.CurrentTime;
        double? ScalerOf(int logId)
        {
            foreach (var absorb in _ctx.HeroMember.Absorbs)
            {
                if (ReferenceEquals(absorb.Caster, _hero) && LogIds.Effect(absorb.EffectId) == logId && absorb.IsActive(now)) return absorb.ConsumptionScaler;
            }
            return LoggedAbsorbScalers.Of(logId);
        }
        return AbsorbCritReading.Read(parts, before, after, ScalerOf);
    }

    private double HookParts(LogHitTaken hit) =>
        _prepared.AllSharesOf.TryGetValue(hit, out var parts) ? parts.Where(p => HookEffects.Contains(p.AbilityId)).Sum(p => p.Amount) : 0.0;

    private IEnumerable<ExternalShare> ExternalShares(LogHitTaken hit, double taken)
    {
        if (taken <= 0 || !_prepared.SharesOf.TryGetValue(hit, out var parts)) yield break;
        var logged = parts.Sum(p => p.Amount);
        if (logged <= 0) yield break;
        foreach (var part in parts) yield return new ExternalShare(part.AbilityId, part.Source == _playerId, taken * part.Amount / logged);
    }

    private readonly record struct OtherMember(int Id, PartyMemberSpec Spec);

    private readonly record struct LoggedEvent(double Time, LogHitTaken? Hit, LogHeal? Heal);

    private readonly record struct OrderedEvent(double Time, int Kind, int Index, LogHitTaken? Hit, LogHeal? Heal);

    private readonly record struct SourceAbility(UnitRef Source, int AbilityId);

    private readonly record struct ExternalShare(int Id, bool ByHero, double Part);
}
