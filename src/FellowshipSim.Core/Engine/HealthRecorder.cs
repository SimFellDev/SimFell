using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// The health part of a <see cref="FightRecorder"/>: it listens to the hero's heals and absorbs, and to each fight's party
/// members' hits taken, heals taken, deaths and revives, and adds each fight to a <see cref="HealthTally"/>. A sampled
/// fight keeps the hero's health share at the start of each second, and a kept fight its hits taken, heals and deaths.
/// </summary>
internal sealed class HealthRecorder
{
    private HealthTally? _tally;
    private SimulationContext? _ctx;
    private int _seconds;
    private bool _sampled, _keep;
    // The handlers each fight's new members take, made once.
    private readonly Action<PartyMember, DamageTaken, IncomingHit, SimulationContext> _onDamageTaken;
    private readonly Action<PartyMember, SimulationContext> _onDied, _onRevived;
    private readonly Action<PartyMember, HealingDone, Hero, Ability?, SimulationContext> _onHeroHealed;

    // Speed: hits of one enemy ability come in runs, so the last ability's rows are kept.
    private int _lastId = -1;
    private string? _lastName, _lastCreature;
    private string? _lastKey;
    private HealthTally.TakenTally? _lastHeroRow, _lastPartyRow;

    private bool _healthChanged;
    /// <summary>This sampled fight's health share at the start of each second, filled up to <see cref="_healthFilled"/>; null until it changes.</summary>
    private double[]? _health;
    private int _healthFilled;
    private double _lastShare;

    private bool _heroDeathThisFight, _everyMemberDeadThisFight;
    private double? _heroDeadSince;
    /// <summary>The member whose death waits for its killing hit's event (raised after the death), and its place in <see cref="_deaths"/>.</summary>
    private PartyMember? _pendingDeath;
    private int _pendingIndex = -1;
    /// <summary>True when <see cref="_pendingDeath"/> is a death of a tank's sim, the hero alive with full health.</summary>
    private bool _pendingAlive;

    /// <summary>The fight's external healing rule; null for a fight of no tank's sim.</summary>
    private ExternalHealing? _external;
    private readonly Action<PartyMember, SimulationContext> _onExternalDied, _onRestored;
    /// <summary>This fight's external healing at each second: its hits on the hero, less the health the hero's own heals restore.</summary>
    private double[] _externalSeconds = [];
    private double _maxHealth;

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
        hero.OnAbsorbed += (absorb, _, amount, _) =>
        {
            if (_tally != null) Row(absorb).Absorbed += amount;
        };
    }

    /// <summary>The last kept fight's hits on the hero, in order; null for none.</summary>
    public List<HitTakenReport>? HitsTaken => _hitsTaken is { Count: > 0 } ? _hitsTaken.ToList() : null;

    /// <summary>The last kept fight's heals and absorbs, in order; null for none.</summary>
    public List<HealReport>? Heals => _heals is { Count: > 0 } ? _heals.ToList() : null;

    /// <summary>The last kept fight's deaths, in order; null for none.</summary>
    public List<DeathReport>? Deaths => _deaths is { Count: > 0 } ? _deaths.ToList() : null;

    /// <summary>Starts a fight <paramref name="seconds"/> long, added to <paramref name="tally"/>.</summary>
    public void Begin(int seconds, HealthTally tally, bool sampled, bool keep)
    {
        _tally = tally;
        _ctx = null;
        _seconds = seconds;
        _sampled = sampled;
        _keep = keep;
        _lastId = -1;
        _lastName = _lastCreature = _lastKey = null;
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
    }

    /// <summary>Listens to the fight's party members (<see cref="SimulationContext.Party"/>, made by now).</summary>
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

    /// <summary>External healing of <paramref name="amount"/> at <paramref name="now"/>: a hit on the hero, or less a heal of its own.</summary>
    private void AddExternal(SimTime now, double amount)
    {
        if (_tally == null || _externalSeconds.Length == 0) return;
        _externalSeconds[Math.Clamp((int)now.TotalSeconds, 0, _externalSeconds.Length - 1)] += amount;
    }

    /// <summary>
    /// Ends the fight at <paramref name="duration"/>; returns a sampled fight's health share at the start of each second up
    /// to it, or null for a fight not sampled or at full health throughout.
    /// </summary>
    public double[]? End(SimTime duration)
    {
        var tally = _tally!;
        ResolvePendingDeath();
        if (_heroDeadSince is { } since) tally.DeadSeconds += duration.TotalSeconds - since;
        if (_healthChanged) tally.HealthChangedFights++;
        if (_external != null)
        {
            int fightSeconds = Math.Min(_externalSeconds.Length, (int)Math.Ceiling(duration.TotalSeconds));
            tally.AddExternal(_externalSeconds, fightSeconds, Math.Max(1.0, duration.TotalSeconds), _maxHealth, _external.IntervalSeconds);
        }
        _tally = null;
        if (_health == null) return null;
        int seconds = Math.Min(_health.Length, (int)Math.Ceiling(duration.TotalSeconds));
        FillHealth(seconds);
        return _health[..seconds];
    }

    private void OnDamageTaken(PartyMember member, DamageTaken taken, IncomingHit hit, SimulationContext ctx)
    {
        var tally = _tally;
        if (tally == null) return;
        string creature = hit.Enemy.Name;
        if (hit.AbilityId != _lastId || !ReferenceEquals(hit.AbilityName, _lastName) || !ReferenceEquals(creature, _lastCreature))
        {
            (_lastId, _lastName, _lastCreature) = (hit.AbilityId, hit.AbilityName, creature);
            _lastKey = HealthTally.TakenKey(hit.AbilityId, hit.AbilityName, creature);
            _lastHeroRow = null;
            _lastPartyRow = tally.TakenRow(tally.PartyByAbility, _lastKey, hit.AbilityName, hit.AbilityId, creature);
        }
        _lastPartyRow!.Add(taken);
        string name = Name(member);
        tally.TakenRow(tally.PartyByMember, name, name, 0, null).Add(taken);
        if (member.IsHero)
        {
            (_lastHeroRow ??= tally.TakenRow(tally.Taken, _lastKey!, hit.AbilityName, hit.AbilityId, creature)).Add(taken);
            _hitsTaken?.Add(new HitTakenReport(ctx.CurrentTime.TotalSeconds, hit.AbilityName, hit.AbilityId, creature, taken.Unmitigated,
                taken.Mitigated, taken.Absorbed, taken.Amount, taken.Outcome));
            if (_external != null) AddExternal(ctx.CurrentTime, taken.Amount);
            HealthChanged(member, ctx.CurrentTime);
        }
        else
        {
            tally.OtherMemberHits++;
            tally.MemberDeaths.TryAdd(name, 0);
        }
        // The hit that killed the member: its death came first, inside the hit (SimulationContext.DealDamageTo).
        if (ReferenceEquals(member, _pendingDeath) && (member.Health.IsDead || _pendingAlive))
        {
            if (member.IsHero) tally.AddCause(hit.AbilityName, hit.AbilityId);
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
        double now = ctx.CurrentTime.TotalSeconds;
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
            tally.MemberDeaths.TryGetValue(Name(member), out long deaths);
            tally.MemberDeaths[Name(member)] = deaths + 1;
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

    /// <summary>A death no hit's event followed: a death with no hit (<see cref="DeathCauseReport.NoHitName"/>).</summary>
    private void ResolvePendingDeath()
    {
        if (_pendingDeath == null) return;
        if (_pendingDeath.IsHero) _tally!.AddCause(DeathCauseReport.NoHitName, 0);
        _pendingDeath = null;
        _pendingIndex = -1;
        _pendingAlive = false;
    }

    /// <summary>
    /// A death of a tank's sim (<see cref="ExternalHealing"/>): a death of the fight's count, with no time dead, the hero at
    /// full health; its ability is the killing hit's, whose event follows.
    /// </summary>
    private void OnExternalDied(PartyMember member, SimulationContext ctx)
    {
        var tally = _tally;
        if (tally == null) return;
        ResolvePendingDeath();
        double now = ctx.CurrentTime.TotalSeconds;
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
        string name = ability?.Name ?? HealingReport.NoAbilityName;
        int id = ability?.Id ?? 0;
        var row = _tally.HealRow(name, id);
        row.Heals++;
        if (heal.IsCrit) row.Crits++;
        row.Amount += heal.Amount;
        row.Overheal += heal.Overheal;
        if (member.IsHero)
        {
            row.HeroHeals++;
            row.HeroAmount += heal.Amount;
            row.HeroOverheal += heal.Overheal;
        }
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

    /// <summary>An absorb's row: its ability's, or for an absorb of no ability <c>Effect</c> and its effect ID, with the effect's log ID.</summary>
    private HealthTally.HealTally Row(Absorb absorb) => absorb.Ability is { } ability
        ? _tally!.HealRow(ability.Name, ability.Id)
        : _tally!.HealRow($"Effect {absorb.EffectId}", LogIds.Effect(absorb.EffectId));

    /// <summary>The hero's health changed at <paramref name="now"/>: each second that started before then had the share before the change.</summary>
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

    /// <summary>A member's row name: its spec's name, or its hero's for a member of no name (an imported hero has none).</summary>
    private static string Name(PartyMember member) => string.IsNullOrEmpty(member.Spec.Name) ? member.Spec.Hero : member.Spec.Name;
}
