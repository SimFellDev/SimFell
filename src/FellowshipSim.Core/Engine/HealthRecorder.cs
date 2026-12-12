using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

internal sealed class HealthRecorder
{
    private static readonly TallyName NoAbilityName = TallyName.Of(HealingReport.NoAbilityName);
    private static readonly TallyName NoHitName = TallyName.Of(DeathCauseReport.NoHitName);

    private HealthTally? _tally;
    private SimulationContext? _ctx;
    private int _seconds;
    private bool _sampled, _keep;
    private readonly Action<PartyMember, DamageTaken, IncomingHit, SimulationContext> _onDamageTaken;
    private readonly Action<PartyMember, SimulationContext> _onDied, _onRevived;
    private readonly Action<PartyMember, HealingDone, Hero, Ability?, SimulationContext> _onHeroHealed;

    private int _lastId = -1;
    private string? _lastName, _lastCreature;
    private HealthTally.TakenKey _lastKey;
    private HealthTally.TakenTally? _lastHeroRow, _lastPartyRow;
    private readonly RecentTallyNames _recentNames = new();
    private readonly Dictionary<int, TallyName> _effectNames = new();

    private bool _healthChanged;
    private double[]? _health;
    private int _healthFilled;
    private double _lastShare;

    private bool _heroDeathThisFight, _everyMemberDeadThisFight;
    private double? _heroDeadSince;
    private PartyMember? _pendingDeath;
    private int _pendingIndex = -1;
    private bool _pendingAlive;

    private ExternalHealing? _external;
    private readonly Action<PartyMember, SimulationContext> _onExternalDied, _onRestored;
    private double[] _externalSeconds = [];
    private double _maxHealth;

    private double[] _healingSeconds = [], _takenSeconds = [], _mitigatedSeconds = [], _selfSeconds = [];
    private bool _seriesUsed;

    private List<HitTakenReport>? _hitsTaken;
    private List<HealReport>? _heals;
    private List<DeathReport>? _deaths;

    public HealthRecorder(Hero hero)
    {
        _onDamageTaken = OnDamageTaken;
        _onDied = OnDied;
        _onRevived = OnRevived;
        _onHeroHealed = (member, heal, source, _, ctx) =>
        {
            if (_external != null && ReferenceEquals(source, ctx.Player)) AddExternal(ctx.CurrentTime, -heal.Amount);
            HealthChanged(member, ctx.CurrentTime);
        };
        _onExternalDied = OnExternalDied;
        _onRestored = (member, ctx) => HealthChanged(member, ctx.CurrentTime);
        hero.OnHealingDone += OnHealingDone;
        hero.OnAbsorbApplied += OnAbsorbApplied;
        hero.OnAbsorbed += (absorb, member, amount, ctx) =>
        {
            if (_tally == null) return;
            Row(absorb).Absorbed += amount;
            AddSeries(_healingSeconds, ctx.CurrentTime, amount);
            if (!member.IsHero) return;
            Row(absorb).HeroAbsorbed += amount;
            AddSeries(_selfSeconds, ctx.CurrentTime, amount);
        };
    }

    public List<HitTakenReport>? HitsTaken => _hitsTaken is { Count: > 0 } ? _hitsTaken.ToList() : null;

    public List<HealReport>? Heals => _heals is { Count: > 0 } ? _heals.ToList() : null;

    public List<DeathReport>? Deaths => _deaths is { Count: > 0 } ? _deaths.ToList() : null;

    public void Begin(int seconds, HealthTally tally, bool sampled, bool keep)
    {
        _tally = tally;
        _ctx = null;
        _seconds = seconds;
        _sampled = sampled;
        _keep = keep;
        _lastId = -1;
        _lastName = _lastCreature = null;
        _lastKey = default;
        _lastHeroRow = _lastPartyRow = null;
        _healthChanged = false;
        _health = null;
        _healthFilled = 0;
        _lastShare = 1.0;
        _heroDeathThisFight = _everyMemberDeadThisFight = false;
        _heroDeadSince = null;
        _pendingDeath = null;
        _pendingIndex = -1;
        _pendingAlive = false;
        _external = null;
        _hitsTaken = keep ? new() : null;
        _heals = keep ? new() : null;
        _deaths = keep ? new() : null;
        _seriesUsed = false;
        Clear(ref _healingSeconds);
        Clear(ref _takenSeconds);
        Clear(ref _mitigatedSeconds);
        Clear(ref _selfSeconds);
    }

    private void Clear(ref double[] series)
    {
        if (series.Length == _seconds) Array.Clear(series);
        else series = new double[_seconds];
    }

    private void AddSeries(double[] series, SimTime now, double amount)
    {
        if (series.Length == 0) return;
        _seriesUsed = true;
        series[Math.Clamp((int)now.TotalSeconds, 0, series.Length - 1)] += amount;
    }

    public void Watch(SimulationContext ctx)
    {
        _ctx = ctx;
        foreach (var member in ctx.Party)
        {
            member.DamageTaken += _onDamageTaken;
            member.Died += _onDied;
            member.Revived += _onRevived;
            if (member.IsHero) member.HealingTaken += _onHeroHealed;
        }
        _external = ctx.ExternalHealing;
        if (_external == null) return;
        _external.Died += _onExternalDied;
        _external.Restored += _onRestored;
        _maxHealth = ctx.HeroMember.Health.Max;
        if (_externalSeconds.Length == _seconds) Array.Clear(_externalSeconds);
        else _externalSeconds = new double[_seconds];
    }

    private void AddExternal(SimTime now, double amount)
    {
        if (_tally == null || _externalSeconds.Length == 0) return;
        _externalSeconds[Math.Clamp((int)now.TotalSeconds, 0, _externalSeconds.Length - 1)] += amount;
    }

    public double[]? End(SimTime duration)
    {
        var tally = _tally!;
        ResolvePendingDeath();
        if (_heroDeadSince is { } since) tally.DeadSeconds += duration.TotalSeconds - since;
        if (_healthChanged) tally.HealthChangedFights++;
        if (_external != null)
        {
            var fightSeconds = Math.Min(_externalSeconds.Length, (int)Math.Ceiling(duration.TotalSeconds));
            tally.AddExternal(_externalSeconds, fightSeconds, Math.Max(1.0, duration.TotalSeconds), _maxHealth, _external.IntervalSeconds);
        }
        if (_seriesUsed)
        {
            var fightSeconds = Math.Min(_seconds, (int)Math.Ceiling(duration.TotalSeconds));
            tally.AddSeries(_healingSeconds, _takenSeconds, _mitigatedSeconds, _selfSeconds, fightSeconds, Math.Max(1.0, duration.TotalSeconds));
        }
        _tally = null;
        if (_health == null) return null;
        var seconds = Math.Min(_health.Length, (int)Math.Ceiling(duration.TotalSeconds));
        FillHealth(seconds);
        return _health[..seconds];
    }

    private void OnDamageTaken(PartyMember member, DamageTaken taken, IncomingHit hit, SimulationContext ctx)
    {
        var tally = _tally;
        if (tally == null) return;
        var creature = hit.Enemy.Name;
        if (hit.AbilityId != _lastId || !ReferenceEquals(hit.AbilityName, _lastName) || !ReferenceEquals(creature, _lastCreature))
        {
            (_lastId, _lastName, _lastCreature) = (hit.AbilityId, hit.AbilityName, creature);
            _lastKey = new HealthTally.TakenKey(hit.AbilityId, hit.AbilityTallyName ?? _recentNames.Of(hit.AbilityName), hit.Enemy.TallyName);
            _lastHeroRow = null;
            _lastPartyRow = tally.TakenRow(tally.PartyByAbility, _lastKey, hit.AbilityName, hit.AbilityId, creature);
        }
        _lastPartyRow!.Add(taken);
        var memberName = MemberName(member);
        tally.TakenRow(tally.PartyByMember, memberName, memberName.Name, 0, null).Add(taken);
        if (member.IsHero)
        {
            (_lastHeroRow ??= tally.TakenRow(tally.Taken, _lastKey, hit.AbilityName, hit.AbilityId, creature)).Add(taken);
            _hitsTaken?.Add(new HitTakenReport(ctx.CurrentTime.TotalSeconds, hit.AbilityName, hit.AbilityId, creature, taken.Unmitigated,
                taken.Mitigated, taken.Absorbed, taken.Amount, taken.Outcome));
            if (_external != null) AddExternal(ctx.CurrentTime, taken.Amount);
            AddSeries(_takenSeconds, ctx.CurrentTime, taken.Amount);
            AddSeries(_mitigatedSeconds, ctx.CurrentTime, taken.Mitigated);
            HealthChanged(member, ctx.CurrentTime);
        }
        else
        {
            tally.OtherMemberHits++;
            tally.MemberDeaths.TryAdd(memberName, 0);
        }
        if (ReferenceEquals(member, _pendingDeath) && (member.Health.IsDead || _pendingAlive))
        {
            if (member.IsHero) tally.AddCause(hit.AbilityTallyName ?? _recentNames.Of(hit.AbilityName), hit.AbilityId);
            if (_deaths != null && _pendingIndex >= 0) _deaths[_pendingIndex] = _deaths[_pendingIndex] with { Name = hit.AbilityName, Id = hit.AbilityId };
            _pendingDeath = null;
            _pendingIndex = -1;
            _pendingAlive = false;
        }
        else ResolvePendingDeath();
    }

    private void OnDied(PartyMember member, SimulationContext ctx)
    {
        var tally = _tally;
        if (tally == null) return;
        ResolvePendingDeath();
        var now = ctx.CurrentTime.TotalSeconds;
        if (member.IsHero)
        {
            tally.HeroDeaths++;
            if (!_heroDeathThisFight)
            {
                _heroDeathThisFight = true;
                tally.DeathFights++;
                tally.FirstDeathSeconds += now;
            }
            _heroDeadSince = now;
            HealthChanged(member, ctx.CurrentTime);
        }
        else
        {
            var memberName = MemberName(member);
            tally.MemberDeaths.TryGetValue(memberName, out var deaths);
            tally.MemberDeaths[memberName] = deaths + 1;
        }
        if (!_everyMemberDeadThisFight && ctx.Party.All(m => m.Health.IsDead))
        {
            _everyMemberDeadThisFight = true;
            tally.EveryMemberDeadFights++;
        }
        _pendingDeath = member;
        if (_deaths != null)
        {
            _pendingIndex = _deaths.Count;
            _deaths.Add(new DeathReport(now, Name(member), DeathCauseReport.NoHitName, 0));
        }
    }

    private void OnRevived(PartyMember member, SimulationContext ctx)
    {
        if (_tally == null) return;
        ResolvePendingDeath();
        if (!member.IsHero) return;
        if (_heroDeadSince is { } since) _tally.DeadSeconds += ctx.CurrentTime.TotalSeconds - since;
        _heroDeadSince = null;
        HealthChanged(member, ctx.CurrentTime);
    }

    private void ResolvePendingDeath()
    {
        if (_pendingDeath == null) return;
        if (_pendingDeath.IsHero) _tally!.AddCause(NoHitName, 0);
        _pendingDeath = null;
        _pendingIndex = -1;
        _pendingAlive = false;
    }

    private void OnExternalDied(PartyMember member, SimulationContext ctx)
    {
        var tally = _tally;
        if (tally == null) return;
        ResolvePendingDeath();
        var now = ctx.CurrentTime.TotalSeconds;
        tally.HeroDeaths++;
        if (!_heroDeathThisFight)
        {
            _heroDeathThisFight = true;
            tally.DeathFights++;
            tally.FirstDeathSeconds += now;
        }
        HealthChanged(member, ctx.CurrentTime);
        _pendingDeath = member;
        _pendingAlive = true;
        if (_deaths != null)
        {
            _pendingIndex = _deaths.Count;
            _deaths.Add(new DeathReport(now, Name(member), DeathCauseReport.NoHitName, 0));
        }
    }

    private void OnHealingDone(HealingDone heal, Ability? ability, PartyMember member, SimulationContext ctx)
    {
        if (_tally == null) return;
        var name = ability?.Name ?? HealingReport.NoAbilityName;
        var id = ability?.Id ?? 0;
        var row = _tally.HealRow(ability?.TallyName ?? NoAbilityName, id);
        row.Heals++;
        if (heal.IsCrit) row.Crits++;
        row.Amount += heal.Amount;
        row.Overheal += heal.Overheal;
        if (member.IsHero)
        {
            row.HeroHeals++;
            row.HeroAmount += heal.Amount;
            row.HeroOverheal += heal.Overheal;
            AddSeries(_selfSeconds, ctx.CurrentTime, heal.Amount);
        }
        AddSeries(_healingSeconds, ctx.CurrentTime, heal.Amount);
        _heals?.Add(new HealReport(ctx.CurrentTime.TotalSeconds, name, id, Name(member), heal.Amount, heal.Overheal, heal.IsCrit, false));
    }

    private void OnAbsorbApplied(Absorb absorb, PartyMember member, SimulationContext ctx)
    {
        if (_tally == null) return;
        var row = Row(absorb);
        row.AbsorbApplications++;
        row.AbsorbApplied += absorb.Amount;
        _heals?.Add(new HealReport(ctx.CurrentTime.TotalSeconds, row.Name, row.Id, Name(member), absorb.Amount, 0, false, true));
    }

    private HealthTally.HealTally Row(Absorb absorb) => absorb.Ability is { } ability
        ? _tally!.HealRow(ability.TallyName, ability.Id)
        : _tally!.HealRow(EffectName(absorb.EffectId), LogIds.Effect(absorb.EffectId));

    private void HealthChanged(PartyMember member, SimTime now)
    {
        if (_tally == null || !member.IsHero) return;
        _healthChanged = true;
        if (!_sampled) return;
        _health ??= new double[_seconds];
        FillHealth(Math.Min(_seconds, (int)Math.Ceiling(now.TotalSeconds)));
        _lastShare = member.Health.Share;
    }

    private void FillHealth(int upTo)
    {
        for (; _healthFilled < upTo; _healthFilled++) _health![_healthFilled] = _lastShare;
    }

    private static TallyName MemberName(PartyMember member) => member.TallyName;

    private static string Name(PartyMember member) => member.TallyName.Name;

    private TallyName EffectName(int effectId)
    {
        if (_effectNames.TryGetValue(effectId, out var name)) return name;
        name = TallyName.Of($"Effect {effectId}");
        _effectNames[effectId] = name;
        return name;
    }
}
