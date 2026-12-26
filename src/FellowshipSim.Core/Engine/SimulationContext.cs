using System.Runtime.InteropServices;

namespace FellowshipSim.Core.Engine;

public class SimulationContext
{
    private readonly record struct EnemyKey(int Id, int InstanceId);

    private readonly Dictionary<EnemyKey, EnemyTarget> _enemyLookup = new();
    private readonly List<EnemyTarget> _enemies = new();

    private readonly List<SourceDamage> _damageBySource = new();
    private int[] _damageSlotByName = [];
    private static readonly TallyName DirectHitName = TallyName.Of("Direct Hit");

    public Hero Player { get; }
    public SimTime CurrentTime { get; private set; } = SimTime.Zero;
    public IReadOnlyList<EnemyTarget> AllEnemies => _enemies;

    public IReadOnlyList<EnemyTarget> ActiveEnemies
    {
        get
        {
            if (_activeEnemies == null)
            {
                var active = new List<EnemyTarget>();
                foreach (var enemy in _enemies)
                {
                    if (!enemy.IsSleeping) active.Add(enemy);
                }
                _activeEnemies = active;
            }
            return _activeEnemies;
        }
    }
    private List<EnemyTarget>? _activeEnemies;

    public IReadOnlyList<EnemyTarget> ActiveEnemiesExcept(EnemyTarget? target)
    {
        var active = ActiveEnemies;
        if (_others == null || !ReferenceEquals(active, _othersOf) || target != _othersExcept)
        {
            var others = new List<EnemyTarget>(active.Count);
            foreach (var enemy in active)
            {
                if (enemy != target) others.Add(enemy);
            }
            (_others, _othersOf, _othersExcept) = (others, active, target);
        }
        return _others;
    }
    private List<EnemyTarget>? _others;
    private IReadOnlyList<EnemyTarget>? _othersOf;
    private EnemyTarget? _othersExcept;

    public SimulationKernel Kernel { get; }

    private readonly FightGuard? _guard;

    public double CurrentTickFraction { get; internal set; } = 1.0;

    public HastedTimer? ExecutingTick { get; internal set; }

    public PeriodicEffect? CurrentPeriodicEffect { get; internal set; }

    public PendingHit? CurrentHit { get; private set; }

    public double GlobalCooldownToleranceSeconds { get; set; }

    public SimTime FightEnd { get; set; } = SimTime.Infinite;

    public bool Boss { get; set; }

    public bool FinalBoss { get; set; }

    public bool Trash { get; set; }

    public SimTime NextTrashAt { get; set; } = SimTime.Infinite;

    public SimTime NextBossAt { get; set; } = SimTime.Infinite;

    public DamagePatternRun? DamagePattern { get; internal set; }

    public event Action<EnemyTarget>? EnemySpawned;
    public SimulationRng Rng { get; } = new();

    public SimulationRng PartyRng { get; } = new(SimulationRng.SeedHash(DefaultSeed));

    private const int DefaultSeed = 42;

    public void SeedRolls(int seed)
    {
        Rng.Seed(seed);
        PartyRng.Seed(SimulationRng.SeedHash(seed));
    }

    public IOutcomeSource Outcomes { get; set; }

    public ReactionDelays? Reactions { get; set; }

    public SimTime ProcReactionTime { get; set; }

    public SimTime ReactionEndTime { get; private set; }
    private SimTime _lastHoldEnd;

    public void HoldEnds(SimTime end, ReactionHold hold)
    {
        if (Reactions == null || end <= _lastHoldEnd) return;
        _lastHoldEnd = end;
        ReactionEndTime = end + Outcomes.ReactionDelay(hold, Reactions, this);
    }

    public double TotalDamage { get; private set; }

    public IReadOnlyList<SourceDamage> AbilityDamage => _damageBySource;

    private int DamageSlot(TallyName source)
    {
        var index = source.Folded.Index;
        if (index >= _damageSlotByName.Length) Array.Resize(ref _damageSlotByName, Math.Max(index + 1, 2 * _damageSlotByName.Length));
        ref var stored = ref _damageSlotByName[index];
        if (stored == 0)
        {
            _damageBySource.Add(new SourceDamage(source, 0.0));
            stored = _damageBySource.Count;
        }
        return stored - 1;
    }

    public SimulationContext(Hero player)
    {
        Player = player;
        _guard = player.FightGuard;
        _guard?.BeginFight();
        Kernel = new SimulationKernel { IsGuarded = _guard != null };
        player.SimContext = this;
        player.Auras.RunOutIn(this);
        Outcomes = _guard == null ? new RandomOutcomeSource(Rng) : new GuardedOutcomes(_guard, new RandomOutcomeSource(Rng));
        HeroMember = new PartyMember(new PartyMemberSpec(player.Name, player.Record.Role, player.Record.Name, player.Stats.TotalStamina, player.Stats.Armor),
            player, player.Record, takesDamage: true);
        _party.Add(HeroMember);
        HeroMember.Health.Fill();
    }

    private readonly List<PartyMember> _party = new();

    public IReadOnlyList<PartyMember> Party => _party;

    public PartyMember HeroMember { get; }

    public PartyMember? AplMember { get; set; }

    public bool Deaths { get; set; } = true;

    public PartyComposition Composition { get; private set; } = PartyComposition.Default;

    public void UseComposition(PartyComposition composition, int difficulty)
    {
        Composition = composition;
        Player.EnemyDamageTakenAmp = composition.EnemyDamageTakenAmp;
        foreach (var aura in composition.HeroAuras(difficulty))
        {
            foreach (var member in _party) member.Actor.Auras.Apply(aura, CurrentTime);
        }
    }

    public DeathPrevention? DeathPrevention { get; internal set; }

    public ExternalHealing? ExternalHealing => DeathPrevention as ExternalHealing;

    public void MakeParty(IEnumerable<PartyMemberSpec> specs)
    {
        var party = specs.ToList();
        MakeParty(party, [.. party.Select(spec => Import.GameHeroData.ByName(spec.Hero))]);
    }

    internal void MakeParty(IReadOnlyList<PartyMemberSpec> specs, IReadOnlyList<GameHeroRecord?> records)
    {
        _party.RemoveRange(1, _party.Count - 1);
        var healer = Player.Record.Role == Role.Healer;
        for (var index = 0; index < specs.Count; index++)
        {
            var spec = specs[index];
            var record = records[index]
                ?? throw new ArgumentException($"Party member {spec.Name} has hero {spec.Hero}, which has no hero record", nameof(specs));
            var actor = new PartyActor(spec, record);
            actor.Auras.Tunings = Player.Auras.Tunings;
            _party.Add(new PartyMember(spec, actor, record, healer));
        }
        foreach (var member in _party) member.Health.Fill();
    }

    public bool Revive(PartyMember member, double share)
    {
        if (!member.Health.IsDead) return false;
        member.Health.Revive(share);
        member.RaiseHealthChanged(0.0, this);
        member.RaiseRevived(this);
        return true;
    }

    public void Kill(PartyMember member) => member.Health.Kill(this);

    public ScheduledEvent Schedule(SimTime delay, Action<SimulationContext> action, string label = "") =>
        Kernel.ScheduleAt(CurrentTime + delay, action, label);

    public ScheduledEvent ScheduleAt(SimTime time, Action<SimulationContext> action, string label = "") =>
        Kernel.ScheduleAt(time < CurrentTime ? CurrentTime : time, action, label);

    internal bool Reschedule(ref ScheduledEvent scheduledEvent, SimTime time, Action<SimulationContext> action) =>
        Kernel.Reschedule(ref scheduledEvent, time < CurrentTime ? CurrentTime : time, action);

    public void RunUntil(SimTime time) => RunUntil(time, null);

    public bool RunUntil(SimTime time, Func<bool>? stop)
    {
        var guard = _guard;
        guard?.Count(CurrentTime);
        while (Kernel.TryDequeueNode(time) is { } scheduledEvent)
        {
            if (scheduledEvent.Time > CurrentTime) CurrentTime = scheduledEvent.Time;
            guard?.Count(CurrentTime);
            if (scheduledEvent.Hit is { } hit) Land(hit);
            else scheduledEvent.Action!(this);
            if (stop != null && stop()) return true;
        }
        if (time > CurrentTime) CurrentTime = time;
        return false;
    }

    public EnemyTarget GetOrSpawnEnemy(int id, int instanceId, string name = "Target")
    {
        var key = new EnemyKey(id, instanceId);
        if (!_enemyLookup.TryGetValue(key, out var enemy))
        {
            enemy = new EnemyTarget(id, instanceId, name)
            {
                SpiritPointValue = GameCreatures.Named(name).Select(c => c.SpiritPoints).DefaultIfEmpty().Max(),
            };
            enemy.Auras.Tunings = Player.Auras.Tunings;
            _enemyLookup[key] = enemy;
            _enemies.Add(enemy);
            enemy.SleepChanged = () => _activeEnemies = null;
            _activeEnemies = null;
            EnemySpawned?.Invoke(enemy);
        }
        return enemy;
    }

    public EnemyTarget? FindEnemy(int id, int instanceId) =>
        _enemyLookup.TryGetValue(new EnemyKey(id, instanceId), out var enemy) ? enemy : null;

    public EnemyTarget AddEnemy(int id, int instanceId, string name, double maxHealth = 0)
    {
        var enemy = GetOrSpawnEnemy(id, instanceId, name);
        if (maxHealth > 0)
        {
            enemy.MaxHealth = maxHealth;
            enemy.CurrentHealth = maxHealth;
        }
        enemy.Arise(this);
        return enemy;
    }

    public event Action<SimulationContext, EnemyTarget>? EnemyDemising;

    public bool Interrupt(EnemyTarget enemy)
    {
        var ability = enemy.CastAbility;
        if (ability == null || !enemy.StopCast()) return false;
        enemy.RaiseInterrupted(this);
        Player.TriggerInterrupt(this, enemy, ability);
        return true;
    }

    public TankMemberEffect? LivingTankMemberEffects()
    {
        foreach (var member in _party)
        {
            if (member.AllyEffects is { } effects && !member.Health.IsDead) return effects;
        }
        return null;
    }

    public void RemoveEnemy(EnemyTarget enemy, bool defeated = false, bool died = false)
    {
        if (enemy.IsSleeping) return;
        EnemyDemising?.Invoke(this, enemy);
        if (defeated) Player.TriggerEnemyDefeated(this, enemy);
        enemy.Demise(this);
        enemy.HasDied = died;
        if (Player.CurrentTarget == enemy)
        {
            Player.CurrentTarget = ActiveEnemies.FirstOrDefault()!;
        }
    }

    public CastAttempt BeginCast(Hero hero, Ability ability, EnemyTarget? target, bool force = false, PartyMember? member = null)
    {
        var outer = AbilityActivation;
        if (ExecutingTick == null && (CurrentTime - _lastAbilityEnd).TotalSeconds > AbilityQueueWindowSeconds) AbilityActivation = ++_activations;
        try { return Activate(hero, ability, target, force, CastMemberOf(hero, ability, member)); }
        finally { AbilityActivation = outer; }
    }

    private PartyMember? CastMemberOf(Hero hero, Ability ability, PartyMember? member) => ability.TargetKind switch
    {
        AbilityTargetKind.LivingMember or AbilityTargetKind.DeadMember => member ?? MemberOf(hero),
        AbilityTargetKind.Hero => MemberOf(hero),
        _ => ability.HealsAnAlly ? member : null,
    };

    public PartyMember MemberOf(Actor actor)
    {
        if (ReferenceEquals(actor, HeroMember.Actor)) return HeroMember;
        foreach (var member in _party)
        {
            if (ReferenceEquals(member.Actor, actor)) return member;
        }
        return HeroMember;
    }

    public Ability? PreviousCast { get; private set; }

    public Ability? PreviousGcdCast { get; private set; }

    public int AbilityActivation { get; private set; }
    private int _activations;

    public double AbilityQueueWindowSeconds { get; set; }
    private SimTime _lastAbilityEnd = SimTime.FromSeconds(-1.0);

    private CastAttempt Activate(Hero hero, Ability ability, EnemyTarget? target, bool force, PartyMember? member)
    {
        if (!force && hero == Player && HeroMember.Health.IsDead) return CastAttempt.Rejected(CastRefusalKind.Dead, "dead");
        if (!ability.CanCast(this, out var refusal))
        {
            if (!force) return CastAttempt.Rejected(refusal.Kind, refusal.Reason ?? "cannot cast");
            if (ability.Cooldown > SimTime.Zero) hero.CooldownOf(ability).GrantCharge(CurrentTime);
        }

        if (hero.CurrentCast != null && !ability.IgnoresGcd)
        {
            return CastAttempt.Rejected(CastRefusalKind.AlreadyCasting, $"already casting {hero.CurrentCast.Ability.Name}");
        }

        var running = hero.CurrentCast?.Ability ?? hero.CurrentChannel?.Ability;
        if (running != null && ability.IgnoresGcd && !force
            && (ability.IsChanneled || ability.GetAdjustedCastTime(CurrentTime) > SimTime.Zero))
        {
            return CastAttempt.Rejected(CastRefusalKind.AlreadyCasting, $"already casting {running.Name}");
        }

        if (!ability.IgnoresGcd)
        {
            var left = (hero.GlobalCooldownEndTime - CurrentTime).TotalSeconds;
            if (left > GlobalCooldownToleranceSeconds && !force && !ability.UsableDuringGcd)
            {
                return CastAttempt.Rejected(CastRefusalKind.GlobalCooldown, $"on global cooldown ({left:F2}s remaining)");
            }
            if (CurrentTime < ReactionEndTime && !force && !ability.UsableDuringGcd)
            {
                return CastAttempt.Rejected(CastRefusalKind.Reacting, $"reacting ({(ReactionEndTime - CurrentTime).TotalSeconds:F3}s remaining)");
            }
            StopChannel(hero);
            var gcd = ability.GlobalCooldownSeconds ?? hero.GlobalCooldownSeconds;
            if (ability.GlobalCooldownScalesWithHaste ?? hero.GlobalCooldownScalesWithHaste) gcd /= 1.0 + hero.GetHaste(CurrentTime);
            hero.GlobalCooldownEndTime = CurrentTime + SimTime.FromSeconds(gcd);
            PreviousGcdCast = ability;
        }

        var castTime = ability.GetAdjustedCastTime(CurrentTime);
        PreviousCast = ability;
        var outerMember = hero.CastMember;
        hero.CastMember = member;
        try { hero.TriggerCastStarted(ability, target, CurrentTime); }
        finally { hero.CastMember = outerMember; }

        if (castTime == SimTime.Zero)
        {
            FinishCast(hero, ability, target, member);
            return CastAttempt.Resolved(castTime);
        }

        BeginCast(hero, ability, target, castTime, member);
        return CastAttempt.Casting(castTime);
    }

    private void BeginCast(Hero hero, Ability ability, EnemyTarget? target, SimTime castTime, PartyMember? member)
    {
        var cast = new ActiveCast(ability, target, CurrentTime, CurrentTime + castTime) { Member = member };
        cast.CompletionEvent = ScheduleAt(cast.EndTime, c => c.CompleteCast(hero), ability.Name);
        hero.CurrentCast = cast;
    }

    public bool SetCastCompletion(Hero hero, SimTime time)
    {
        var cast = hero.CurrentCast;
        if (cast == null) return false;
        cast.CompletionEvent?.Cancel();
        cast.CompletionEvent = ScheduleAt(time, c => { if (hero.CurrentCast == cast) c.CompleteCast(hero); }, cast.Ability.Name);
        return true;
    }

    public bool CompleteCast(Hero hero)
    {
        var cast = hero.CurrentCast;
        if (cast == null) return false;
        cast.CompletionEvent?.Cancel();
        FinishCast(hero, cast.Ability, cast.Target, cast.Member);
        _lastAbilityEnd = CurrentTime;
        return true;
    }

    public bool CancelCast(Hero hero)
    {
        var cast = hero.CurrentCast;
        if (cast == null) return false;
        cast.CompletionEvent?.Cancel();
        hero.CurrentCast = null;
        if (hero.GlobalCooldownEndTime > CurrentTime) hero.GlobalCooldownEndTime = CurrentTime;
        var outerMember = hero.CastMember;
        hero.CastMember = cast.Member;
        try { hero.TriggerCastCancelled(cast.Ability, cast.Target, CurrentTime); }
        finally { hero.CastMember = outerMember; }
        return true;
    }

    public bool StopChannel(Hero hero)
    {
        var channel = hero.CurrentChannel;
        if (channel == null) return false;
        channel.Ticks.Stop(this);
        return true;
    }

    public bool InterruptChannel(Hero hero)
    {
        if (!StopChannel(hero)) return false;
        if (ReactionEndTime > CurrentTime) ReactionEndTime = CurrentTime;
        if (_lastHoldEnd > CurrentTime) _lastHoldEnd = CurrentTime;
        return true;
    }

    private void FinishCast(Hero hero, Ability ability, EnemyTarget? target, PartyMember? member)
    {
        if (hero.CurrentCast?.Ability == ability) hero.CurrentCast = null;
        var outerMember = hero.CastMember;
        hero.CastMember = member;
        try
        {
            ability.ResolveCast(this, target ?? hero.CurrentTarget);
            hero.TriggerCastCompleted(ability, target, CurrentTime);
        }
        finally { hero.CastMember = outerMember; }

        if (ability.IsChanneled)
        {
            BeginChannel(hero, ability, target, member);
        }
    }

    private void BeginChannel(Hero hero, Ability ability, EnemyTarget? target, PartyMember? member)
    {
        var period = ability.ChannelTickPeriodFor(this) / (1.0 + hero.GetHaste(CurrentTime));
        ActiveChannel? channel = null;
        var ticks = PeriodicEffect.Begin(
            this,
            ability.Name,
            ability.ChannelDuration.TotalSeconds,
            period,
            ability.ChannelTicksOnStart,
            ability.ChannelPartialFinalTick,
            onTick: (c, fraction) =>
            {
                var outerMember = hero.CastMember;
                hero.CastMember = member;
                try
                {
                    ability.OnChannelTick(c, target ?? hero.CurrentTarget, fraction);
                    hero.TriggerChannelTick(ability, target ?? hero.CurrentTarget, fraction, c);
                }
                finally { hero.CastMember = outerMember; }
            },
            onEnd: (c, clipped) =>
            {
                if (hero.CurrentChannel == channel) hero.CurrentChannel = null;
                var outerMember = hero.CastMember;
                hero.CastMember = member;
                try
                {
                    ability.OnChannelEnd(c, target ?? hero.CurrentTarget, clipped);
                    hero.TriggerChannelEnded(ability, target, c.CurrentTime, clipped);
                }
                finally { hero.CastMember = outerMember; }
                if (!clipped) _lastAbilityEnd = c.CurrentTime;
            },
            tickDelaySeconds: PeriodicEffect.ServerFrameSeconds,
            minPartialSeconds: ability.ChannelFinalTickAlways ? 0.0 : PeriodicEffect.ServerFrameSeconds);

        if (ticks.IsActive)
        {
            channel = new ActiveChannel(ability, target, ticks) { Member = member };
            hero.CurrentChannel = channel;
        }
    }

    public const double GrievousCritScalar = 1.0;

    public readonly record struct HitNumbers(double BaseDamage, double CritChance, double CritMultiplier);

    public double ApplyDamage(Hero source, EnemyTarget? target, int abilityId, TallyName abilityName, bool canCrit,
        Func<SimulationContext, HitNumbers> compute, bool? forcedCrit = null, Action<SimulationContext, double>? onLanded = null,
        bool snapshot = false)
    {
        var hit = RentHit(source, target, abilityId, abilityName, canCrit, forcedCrit, onLanded, snapshot);
        hit.FromCompute(compute);
        return ApplyDamage(hit);
    }

    public double ApplyDamage(Hero source, EnemyTarget? target, double baseDamage, int abilityId, TallyName abilityName,
        bool canCrit, double critChance, double critMultiplier, bool? forcedCrit = null, bool snapshot = false,
        TallyName? abilityGroup = null)
    {
        var hit = RentHit(source, target, abilityId, abilityName, canCrit, forcedCrit, onLanded: null, snapshot);
        hit.FromNumbers(new HitNumbers(baseDamage, critChance, critMultiplier));
        hit.Group = abilityGroup;
        return ApplyDamage(hit);
    }

    private readonly Stack<PendingHit> _hitPool = new();

    internal PendingHit RentHit(Hero source, EnemyTarget? target, int abilityId, TallyName abilityName, bool canCrit, bool? forcedCrit,
        Action<SimulationContext, double>? onLanded, bool snapshot)
    {
        var hit = _hitPool.TryPop(out var pooled) ? pooled : new PendingHit();
        hit.Begin(source, target, abilityId, abilityName, canCrit, forcedCrit, onLanded, snapshot);
        return hit;
    }

    internal double ApplyDamage(PendingHit hit)
    {
        hit.TickFraction = CurrentTickFraction;
        var released = Request(hit);
        hit.Released = released;
        var outer = CurrentHit;
        CurrentHit = hit;
        var outcome = Outcomes.ResolveHit(released, this);
        CurrentHit = outer;
        hit.Outcome = outcome;

        if (outcome.LandingDelay > SimTime.Zero)
        {
            hit.Tick = ExecutingTick is { } tick && tick.DamageLogId == hit.AbilityId ? tick : null;
            Kernel.ScheduleAt(CurrentTime + outcome.LandingDelay, hit, hit.AbilityName);
            return released.BaseDamage * (outcome.IsCrit ? released.CritMultiplier : 1.0);
        }
        return Land(hit);
    }

    private HitRequest Request(PendingHit hit)
    {
        var numbers = hit.Compute(this);
        var chance = 0.0;
        var baseDamage = numbers.BaseDamage;
        if (hit.CanCrit)
        {
            if (numbers.CritChance > 1.0 && numbers.CritMultiplier > 0.0)
            {
                baseDamage *= (numbers.CritMultiplier + (numbers.CritChance - 1.0) * GrievousCritScalar) / numbers.CritMultiplier;
            }
            chance = Math.Clamp(numbers.CritChance, 0.0, 1.0);
        }
        var tickFraction = hit.TickFraction;
        return new HitRequest(hit.Source, hit.Target, hit.AbilityId, hit.AbilityName, baseDamage, hit.CanCrit, chance, numbers.CritMultiplier, CurrentTime, tickFraction,
            hit.ForcedCrit);
    }

    private double Land(PendingHit hit)
    {
        if (hit.Tick is { } tick)
        {
            hit.Tick = null;
            if (tick.IsActive && tick.LastTick == hit.Released.Time) return LandInLastTick(tick, hit);
        }
        var outcome = hit.Outcome;
        var onLanded = hit.OnLanded;
        var dealt = 0.0;
        if (outcome.Missed)
        {
            onLanded?.Invoke(this, 0.0);
            ReturnHit(hit);
            return dealt;
        }
        var released = hit.Released;
        var landed = hit.Snapshot || CurrentTime == released.Time ? released : Request(hit);
        var outer = CurrentHit;
        CurrentHit = hit;
        dealt = Outcomes.Land(landed, outcome, this);
        CurrentHit = outer;

        var critChance = landed.ForcedCrit is { } forced ? (forced ? 1.0 : 0.0) : landed.CanCrit ? landed.CritChance : 0.0;
        Deal(hit.Source, hit.Target, hit.AbilityId, hit.TallyName, dealt, outcome.IsCrit, critChance, hit.Group ?? hit.Ability?.TallyName);
        Outcomes.HitFinished(this);
        onLanded?.Invoke(this, dealt);
        ReturnHit(hit);
        return dealt;
    }

    private double LandInLastTick(HastedTimer tick, PendingHit hit)
    {
        var inTick = 0.0;
        tick.RunInLastTick(() => inTick = Land(hit));
        return inTick;
    }

    public void DealLoggedHit(Hero source, EnemyTarget target, int abilityId, TallyName abilityName, double amount, bool isCrit) =>
        Deal(source, target, abilityId, abilityName, amount, isCrit, isCrit ? 1.0 : 0.0);

    private void Deal(Hero source, EnemyTarget? target, int abilityId, TallyName tallyName, double dealt, bool isCrit, double critChance,
        TallyName? abilityGroup = null)
    {
        TotalDamage += dealt;
        var slot = DamageSlot(tallyName);
        ref var entry = ref CollectionsMarshal.AsSpan(_damageBySource)[slot];
        entry = entry with { Damage = entry.Damage + dealt };
        if (target != null)
        {
            target.HeroDamage += dealt;
            if (target.MaxHealth > 0) target.CurrentHealth = Math.Max(0.0, target.CurrentHealth - dealt);
        }
        source.TriggerDamageDealt(new DamageContext(source, target, abilityId, tallyName.Name, tallyName, dealt, isCrit, CurrentTime, this, critChance, abilityGroup));
    }

    private void ReturnHit(PendingHit hit)
    {
        hit.Clear();
        _hitPool.Push(hit);
    }

    public double ApplyDamage(
        Hero source,
        EnemyTarget? target,
        double baseDamage,
        bool canCrit = true,
        double bonusCritChance = 0.0,
        TallyName? abilityName = null,
        int abilityId = 0,
        bool? forcedCrit = null) =>
        ApplyDamage(source, target, abilityId, abilityName ?? DirectHitName, canCrit,
            c => new HitNumbers(baseDamage, source.CritChanceAgainst(target, c.CurrentTime) + bonusCritChance, source.CritMultiplier(c.CurrentTime)),
            forcedCrit);

    public DamageTaken DealDamageTo(PartyMember member, in IncomingHit hit)
    {
        if (member.Health.IsDead) return default;
        if (member.Actor is Hero target) target.RaiseIncomingHit(hit, this);
        if (ExternalHealing is { } prevention && ReferenceEquals(prevention.Member, member)) prevention.Incoming(hit.Kind);
        var flags = hit.Flags;
        var share = 1.0;
        if (member.TankShares is { } shares)
        {
            share = shares.Of(DamageTakenShares.ClassOf(hit.School, flags));
            flags &= DamageTakenFormula.TankShareFlags;
        }
        var outcome = Outcomes.ResolveIncomingHit(hit with { Flags = flags }, member, IncomingChances(member, hit.Enemy, flags), this);
        var debuffScale = Math.Min(hit.EnemyDamageScale, 1.0);
        var undebuffed = debuffScale > 0 ? 1.0 / debuffScale : 1.0;
        if (outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry)
        {
            var avoided = new DamageTaken(0, 0, 0, 0, 0, outcome, Avoided: hit.Amount * undebuffed);
            member.RaiseDamageTaken(avoided, hit, this);
            return avoided;
        }
        var amount = hit.Amount;
        if (outcome == IncomingHitOutcome.Crit) amount *= hit.Enemy.CritMultiplier;
        var unmitigated = amount;
        var debuffed = amount * (undebuffed - 1.0);
        amount *= share;
        var armor = MemberStat(member, StatType.Armor);
        var byArmor = 0.0;
        if ((flags & EffectCalculationFlags.Armor) != 0)
        {
            var afterArmor = amount * DamageTakenFormula.ArmorMultiplier(armor);
            byArmor = amount - afterArmor;
            amount = afterArmor;
        }
        var byAvoidance = 0.0;
        if ((flags & EffectCalculationFlags.Avoidance) != 0)
        {
            var afterAvoidance = amount * DamageTakenFormula.Reduction(MemberStat(member, StatType.Avoidance));
            byAvoidance = amount - afterAvoidance;
            amount = afterAvoidance;
        }
        if ((flags & EffectCalculationFlags.IncomingMultipliers) != 0)
            amount *= MemberStat(member, StatType.IncomingDamageMultiplier) * member.IncomingDamageFactor(this);
        amount *= member.OwnDamageTaken * member.Sustain;
        if (member.TankShares == null && !Player.FollowsLog && LivingTankMemberEffects() is { } tank)
        {
            if (hit.School == DamageSchool.Magic && (flags & EffectCalculationFlags.MagicalIncomingDamageMultiplier) != 0)
                amount *= tank.AllyDamageTaken * tank.AllyMagicDamageTaken;
            else if (hit.School == DamageSchool.Physical && (flags & EffectCalculationFlags.PhysicalIncomingDamageMultiplier) != 0)
                amount *= tank.AllyDamageTaken;
        }
        amount *= SchoolPair(member, hit.School, flags);
        if ((flags & EffectCalculationFlags.AoeMultiplier) != 0) amount *= MemberStat(member, StatType.AoeIncomingDamageMultiplier);
        var blocked = 0.0;
        if (outcome == IncomingHitOutcome.Block)
        {
            var before = amount;
            amount = DamageTakenFormula.Blocked(amount, MemberStat(member, StatType.BlockDamageReductionMultiplier), armor);
            blocked = Math.Max(0.0, before - amount);
        }
        amount *= Math.Max(MemberStat(member, StatType.DamageMitigationScale), 0.0);
        var mitigated = unmitigated - amount;
        var beforeAbsorbs = amount;
        var absorbed = 0.0;
        var othersAbsorbed = 0.0;
        if (amount > 0)
        {
            var external = member.TakeByExternalAbsorbs(amount, this);
            absorbed = external + member.TakeByAbsorbs(amount - external, this, out var others);
            othersAbsorbed = external + others;
            amount = Math.Max(amount - absorbed, 0.0);
        }
        var reduced = member.ReduceHit(amount, this, out var staggered);
        amount -= reduced;
        absorbed += reduced;
        var taken = new DamageTaken(unmitigated, unmitigated - amount - absorbed, blocked, absorbed, amount, outcome, Debuffed: debuffed, Armor: byArmor,
            Avoidance: byAvoidance, DamageReduction: mitigated - byArmor - byAvoidance - blocked, Staggered: staggered, OthersAbsorbed: othersAbsorbed, HitReduced: reduced);
        if (ExternalHealing is { } judge && ReferenceEquals(judge.Member, member)) judge.Judge(hit, beforeAbsorbs, absorbed, amount, this);
        member.Health.Lose(amount, this, amount >= member.Health.Current ? DeathCause.Of(hit) : null);
        member.RaiseDamageTaken(taken, hit, this);
        return taken;
    }

    private double SchoolPair(PartyMember member, DamageSchool school, EffectCalculationFlags flags)
    {
        var physical = school == DamageSchool.Physical;
        var pair = 1.0;
        if ((flags & (physical ? EffectCalculationFlags.PhysicalDamageReduction : EffectCalculationFlags.MagicDamageReduction)) != 0)
            pair *= DamageTakenFormula.Reduction(MemberStat(member, physical ? StatType.PhysicalDamageReduction : StatType.MagicDamageReduction));
        if ((flags & (physical ? EffectCalculationFlags.PhysicalIncomingDamageMultiplier : EffectCalculationFlags.MagicalIncomingDamageMultiplier)) != 0)
            pair *= MemberStat(member, physical ? StatType.PhysicalIncomingDamageMultiplier : StatType.MagicalIncomingDamageMultiplier);
        return pair;
    }

    public HealingDone ApplyHeal(Hero source, Ability? ability, PartyMember member, double amount, bool canCrit, double critChance,
        double critMultiplier, double spread, bool periodic = false, int? logId = null, bool notReflectable = false)
    {
        if (member.Health.IsDead) return default;
        var outcome = Outcomes.ResolveHeal(new HealRequest(source, member, logId ?? ability?.Id ?? 0, canCrit, critChance, spread), this);
        var multiplier = 1.0;
        if (outcome.IsCrit) multiplier = critChance > 1.0 ? critMultiplier + (critChance - 1.0) * GrievousCritScalar : critMultiplier;
        var heal = amount * multiplier * outcome.Spread * MemberStat(member, StatType.IncomingHealMultiplier);
        var restored = member.Health.Restore(heal, this);
        var done = new HealingDone(restored, Math.Max(0.0, heal - restored), outcome.IsCrit, periodic, notReflectable);
        source.RaiseHealingDone(done, ability, member, this);
        member.RaiseHealingTaken(done, source, ability, this);
        return done;
    }

    public Absorb? ApplyAbsorb(PartyMember member, Hero caster, int effectId, double amount, double durationSeconds, double consumptionScaler,
        Ability? ability = null)
    {
        if (member.Health.IsDead) return null;
        var absorb = new Absorb(caster, effectId,
            amount * caster.OutgoingAbsorptionMultiplier(CurrentTime) * MemberStat(member, StatType.IncomingAbsorptionMultiplier), consumptionScaler,
            CurrentTime + SimTime.FromSeconds(durationSeconds), ability);
        member.AddAbsorb(absorb);
        caster.RaiseAbsorbApplied(absorb, member, this);
        return absorb;
    }

    public IncomingHitChances IncomingChances(PartyMember member, EnemyTarget enemy, EffectCalculationFlags flags)
    {
        var casting = member.Actor is Hero { CurrentCast: not null } or Hero { CurrentChannel: not null };
        return new(
            (flags & EffectCalculationFlags.Miss) != 0 ? DamageTakenFormula.MissChance : 0.0,
            (flags & EffectCalculationFlags.Dodge) != 0 && !casting ? MemberStat(member, StatType.DodgeChance) : 0.0,
            (flags & EffectCalculationFlags.Parry) != 0 && !casting ? MemberStat(member, StatType.ParryChance) : 0.0,
            (flags & EffectCalculationFlags.Block) != 0 && !casting ? MemberStat(member, StatType.BlockChance) : 0.0,
            (flags & EffectCalculationFlags.Crit) != 0 ? Math.Min(enemy.CritChance, 1.0) : 0.0);
    }

    public double MemberStat(PartyMember member, StatType type)
    {
        var record = member.Record;
        var baseValue = type switch
        {
            StatType.Armor => member.Actor.Stats.Armor,
            StatType.DodgeChance => record.DodgeChance,
            StatType.ParryChance => record.ParryChance,
            StatType.BlockChance => record.BlockChance,
            StatType.IncomingDamageMultiplier => record.IncomingDamageMultiplier,
            StatType.BlockDamageReductionMultiplier => DamageTakenFormula.BlockDamageReductionMultiplier,
            StatType.MaxHealth => member.Actor.Stats.MaxHealth,
            StatType.DamageMitigationScale => DamageTakenFormula.DamageMitigationScale,
            StatType.Avoidance or StatType.PhysicalDamageReduction or StatType.MagicDamageReduction => 0.0,
            _ => 1.0,
        };
        return member.Actor.Auras.Fold(type, baseValue, CurrentTime);
    }

    public void Reset()
    {
        CurrentTime = SimTime.Zero;
        _lastAbilityEnd = SimTime.FromSeconds(-1.0);
        PreviousCast = null;
        PreviousGcdCast = null;
        Kernel.Clear();
        Player.Auras.RunOutIn(this);
        TotalDamage = 0;
        foreach (var source in _damageBySource) _damageSlotByName[source.Source.Folded.Index] = 0;
        _damageBySource.Clear();
        foreach (var enemy in _enemies)
        {
            enemy.Auras.ClearAll();
            enemy.IsSleeping = false;
            enemy.HasDied = false;
        }
        foreach (var member in _party) member.Health.Fill();
    }
}

public sealed class ActiveCast
{
    public ActiveCast(Ability ability, EnemyTarget? target, SimTime startTime, SimTime endTime)
    {
        Ability = ability;
        Target = target;
        StartTime = startTime;
        EndTime = endTime;
    }

    public Ability Ability { get; }
    public EnemyTarget? Target { get; }

    public PartyMember? Member { get; init; }

    public SimTime StartTime { get; }
    public SimTime EndTime { get; }
    internal ScheduledEvent? CompletionEvent { get; set; }
}

public sealed class ActiveChannel
{
    public ActiveChannel(Ability ability, EnemyTarget? target, PeriodicEffect ticks)
    {
        Ability = ability;
        Target = target;
        Ticks = ticks;
    }

    public Ability Ability { get; }
    public EnemyTarget? Target { get; }

    public PartyMember? Member { get; init; }

    public PeriodicEffect Ticks { get; }
}

public enum CastStatus
{
    Resolved,
    Casting,
    Rejected
}

public readonly record struct CastAttempt(CastStatus Status, SimTime CastTime, CastRefusal Refusal)
{
    public static CastAttempt Resolved(SimTime castTime) => new(CastStatus.Resolved, castTime, default);
    public static CastAttempt Casting(SimTime castTime) => new(CastStatus.Casting, castTime, default);
    public static CastAttempt Rejected(CastRefusalKind kind, string reason) => new(CastStatus.Rejected, SimTime.Zero, new CastRefusal(kind, reason));

    public string? Reason => Refusal.Reason;

    public bool Succeeded => Status != CastStatus.Rejected;
}
