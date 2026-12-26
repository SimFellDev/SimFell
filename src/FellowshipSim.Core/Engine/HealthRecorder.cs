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
    private readonly bool _tank;
    private readonly Action<PartyMember, DamageTaken, IncomingHit, SimulationContext> _onDamageTaken;
    private readonly Action<PartyMember, SimulationContext> _onDied, _onRevived;
    private readonly Action<PartyMember, HealingDone, Hero, Ability?, SimulationContext> _onHeroHealed;
    private readonly Action<PartyMember, double, double, SimulationContext> _onSelfDamage;

    private double? _lastHitSeconds;
    private double _fightAmount, _fightOthersAbsorbed, _fightDeduction;
    private readonly UnhealedDamagePool _unhealed = new();
    private bool _heroHitThisFight;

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

    private bool _heroDeathThisFight;
    private double? _heroDeadSince;
    private PartyMember? _pendingDeath;
    private int _pendingIndex = -1;

    private ExternalHealing? _external;
    private readonly Action<PartyMember, double, SimulationContext> _onExternalHealed;
    private readonly Action<TallyName, int, SimulationContext> _onLethal;
    private readonly Action<Ability, SimulationContext> _onMissedDefensive;
    private HealingDeficit? _deficit;
    private readonly Action<PartyMember, double, DeathCause?, SimulationContext> _onRescued;
    private double[] _preventedSeconds = [];
    private double _externalTaken;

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
        _onHeroHealed = OnHeroHealed;
        _onSelfDamage = OnSelfDamage;
        _onExternalHealed = (member, amount, ctx) =>
        {
            AddPrevented(ctx.CurrentTime, amount);
            if (_tally != null) Pay(_unhealed.Heal(amount, own: false, full: member.Health.Share >= 1.0));
            HealthChanged(member, ctx.CurrentTime);
        };
        _onRescued = OnRescued;
        _onLethal = (name, id, _) => _tally?.AddLethal(name, id);
        _onMissedDefensive = (ability, _) => _tally?.AddMissedDefensive(ability.TallyName, ability.Id);
        hero.OnHealingDone += OnHealingDone;
        hero.OnAbsorbApplied += OnAbsorbApplied;
        _tank = hero.Record.Role == Role.Tank;
        hero.OnAbsorbed += (absorb, member, amount, ctx) =>
        {
            if (_tally == null) return;
            if (!member.TakesDamage)
            {
                Row(absorb).UndamagedAmount += amount;
                return;
            }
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
        _heroDeathThisFight = false;
        _heroDeadSince = null;
        _pendingDeath = null;
        _pendingIndex = -1;
        _external = null;
        _deficit = null;
        _hitsTaken = keep ? new() : null;
        _heals = keep ? new() : null;
        _deaths = keep ? new() : null;
        _seriesUsed = false;
        _lastHitSeconds = null;
        _fightAmount = _fightOthersAbsorbed = _fightDeduction = 0.0;
        _unhealed.Clear();
        _heroHitThisFight = false;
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
            if (!member.IsHero) continue;
            member.HealingTaken += _onHeroHealed;
            member.SelfDamageTaken += _onSelfDamage;
        }
        if (ctx.DeathPrevention == null) return;
        Clear(ref _preventedSeconds);
        _external = ctx.ExternalHealing;
        if (_external != null)
        {
            _external.Prevented += _onExternalHealed;
            _external.LethalBossMechanic += _onLethal;
            _external.MissedDefensive += _onMissedDefensive;
            _externalTaken = 0;
        }
        _deficit = ctx.DeathPrevention as HealingDeficit;
        if (_deficit == null) return;
        _deficit.Rescued += _onRescued;
        foreach (var member in ctx.Party)
        {
            if (member.IsHero) continue;
            _tally!.AddMemberDeaths(member.TallyName, 0);
            _tally.AddMemberDeficit(member.TallyName, 0.0);
        }
    }

    private void AddPrevented(SimTime now, double amount)
    {
        if (_tally == null || _preventedSeconds.Length == 0) return;
        _preventedSeconds[Math.Clamp((int)now.TotalSeconds, 0, _preventedSeconds.Length - 1)] += amount;
    }

    public double[]? End(SimTime duration)
    {
        var tally = _tally!;
        ResolvePendingDeath();
        if (_heroDeadSince is { } since) tally.DeadSeconds += duration.TotalSeconds - since;
        if (_healthChanged) tally.HealthChangedFights++;
        if (_tank && tally.Taken.Count > 0) tally.TankFights++;
        if (_heroHitThisFight || _external != null) tally.AddEhr(_fightAmount + _fightOthersAbsorbed - _fightDeduction, Math.Max(1.0, duration.TotalSeconds));
        var preventedSeconds = Math.Min(_preventedSeconds.Length, (int)Math.Ceiling(duration.TotalSeconds));
        if (_external != null) tally.AddExternal(_preventedSeconds, preventedSeconds, Math.Max(1.0, duration.TotalSeconds), _externalTaken);
        if (_deficit != null) tally.Deficit.Add(_preventedSeconds, preventedSeconds);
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
            if (_external != null) _externalTaken += taken.Amount;
            _heroHitThisFight = true;
            _fightAmount += taken.Amount;
            _unhealed.Lose(taken.Amount);
            _fightOthersAbsorbed += taken.OthersAbsorbed;
            AddActive(tally, ctx.CurrentTime);
            AddSeries(_takenSeconds, ctx.CurrentTime, taken.Amount);
            AddSeries(_mitigatedSeconds, ctx.CurrentTime, taken.Mitigated + taken.Avoided + taken.Debuffed);
            HealthChanged(member, ctx.CurrentTime);
        }
        else
        {
            tally.OtherMemberHits++;
            tally.MemberDeaths.TryAdd(memberName, 0);
        }
        if (ReferenceEquals(member, _pendingDeath) && member.Health.IsDead)
        {
            AddCause(tally, member, hit.AbilityTallyName ?? _recentNames.Of(hit.AbilityName), hit.AbilityId);
            if (_deaths != null && _pendingIndex >= 0) _deaths[_pendingIndex] = _deaths[_pendingIndex] with { Name = hit.AbilityName, Id = hit.AbilityId };
            _pendingDeath = null;
            _pendingIndex = -1;
        }
        else ResolvePendingDeath();
    }

    private void AddActive(HealthTally tally, SimTime now)
    {
        var seconds = now.TotalSeconds;
        if (_lastHitSeconds is { } last && seconds - last <= DtpsReport.ActiveGapSeconds) tally.ActiveSeconds += seconds - last;
        _lastHitSeconds = seconds;
    }

    private void OnHeroHealed(PartyMember member, HealingDone heal, Hero source, Ability? ability, SimulationContext ctx)
    {
        if (_tally != null) Pay(_unhealed.Heal(heal.Amount, ReferenceEquals(source, member.Actor), member.Health.Share >= 1.0));
        HealthChanged(member, ctx.CurrentTime);
    }

    private void Pay(double deduction)
    {
        _fightDeduction += deduction;
        _tally!.HealingDeduction += deduction;
    }

    private void OnSelfDamage(PartyMember member, double lost, double absorbed, SimulationContext ctx)
    {
        var tally = _tally;
        if (tally == null) return;
        tally.SelfDamageAmount += lost;
        tally.SelfDamageAbsorbed += absorbed;
        _heroHitThisFight = true;
        _fightAmount += lost;
        _unhealed.Lose(lost);
        AddActive(tally, ctx.CurrentTime);
    }

    private void OnDied(PartyMember member, SimulationContext ctx)
    {
        var tally = _tally;
        if (tally == null) return;
        ResolvePendingDeath();
        var now = ctx.CurrentTime.TotalSeconds;
        CountDeath(tally, member, now);
        if (member.IsHero)
        {
            _heroDeadSince = now;
            _unhealed.Clear();
            HealthChanged(member, ctx.CurrentTime);
        }
        _pendingDeath = member;
        if (_deaths != null)
        {
            _pendingIndex = _deaths.Count;
            _deaths.Add(new DeathReport(now, Name(member), DeathCauseReport.NoHitName, 0));
        }
    }

    private void OnRescued(PartyMember member, double healing, DeathCause? cause, SimulationContext ctx)
    {
        var tally = _tally;
        if (tally == null) return;
        AddPrevented(ctx.CurrentTime, healing);
        if (!member.IsHero) tally.AddMemberDeficit(member.TallyName, healing);
        else
        {
            tally.HeroDeficit += healing;
            Pay(_unhealed.Heal(healing, own: false, full: member.Health.Share >= 1.0));
            HealthChanged(member, ctx.CurrentTime);
        }
        if (!ctx.Deaths) return;
        var (name, id) = cause ?? new DeathCause(NoHitName, 0);
        CountDeath(tally, member, ctx.CurrentTime.TotalSeconds);
        AddCause(tally, member, name, id);
        _deaths?.Add(new DeathReport(ctx.CurrentTime.TotalSeconds, Name(member), name.Name, id));
    }

    private void CountDeath(HealthTally tally, PartyMember member, double now)
    {
        if (!member.IsHero)
        {
            tally.AddMemberDeaths(member.TallyName, 1);
            return;
        }
        tally.HeroDeaths++;
        if (_heroDeathThisFight) return;
        _heroDeathThisFight = true;
        tally.DeathFights++;
        tally.FirstDeathSeconds += now;
    }

    private static void AddCause(HealthTally tally, PartyMember member, TallyName name, int id)
    {
        if (member.IsHero) tally.AddCause(name, id);
        else tally.AddMemberCause(member.TallyName, name, id);
    }

    private void OnRevived(PartyMember member, SimulationContext ctx)
    {
        if (_tally == null) return;
        ResolvePendingDeath();
        if (!member.IsHero) return;
        if (_heroDeadSince is { } since) _tally.DeadSeconds += ctx.CurrentTime.TotalSeconds - since;
        _heroDeadSince = null;
        _unhealed.Clear();
        HealthChanged(member, ctx.CurrentTime);
    }

    private void ResolvePendingDeath()
    {
        if (_pendingDeath == null) return;
        AddCause(_tally!, _pendingDeath, NoHitName, 0);
        _pendingDeath = null;
        _pendingIndex = -1;
    }

    private void OnHealingDone(HealingDone heal, Ability? ability, PartyMember member, SimulationContext ctx)
    {
        if (_tally == null) return;
        var name = ability?.Name ?? HealingReport.NoAbilityName;
        var id = ability?.Id ?? 0;
        var row = _tally.HealRow(ability?.TallyName ?? NoAbilityName, id);
        _heals?.Add(new HealReport(ctx.CurrentTime.TotalSeconds, name, id, Name(member), heal.Amount, heal.Overheal, heal.IsCrit, false));
        if (!member.TakesDamage)
        {
            row.UndamagedHeals++;
            row.UndamagedAmount += heal.Amount;
            row.UndamagedOverheal += heal.Overheal;
            return;
        }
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
    }

    private void OnAbsorbApplied(Absorb absorb, PartyMember member, SimulationContext ctx)
    {
        if (_tally == null) return;
        var row = Row(absorb);
        _heals?.Add(new HealReport(ctx.CurrentTime.TotalSeconds, row.Name, row.Id, Name(member), absorb.Amount, 0, false, true));
        if (!member.TakesDamage)
        {
            row.UndamagedAbsorbApplied += absorb.Amount;
            return;
        }
        row.AbsorbApplications++;
        row.AbsorbApplied += absorb.Amount;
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
