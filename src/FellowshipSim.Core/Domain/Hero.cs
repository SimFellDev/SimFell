using FellowshipSim.Core.Customization.Augmentations;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Customization.Weapons;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Domain;

public abstract class Hero : Actor
{
    public const double BaseGlobalCooldownSeconds = 1.5;

    protected Hero()
    {
        Stats.BaseHealth = Record.BaseHealth;
        Stats.StaminaToMaxHealth = Record.StaminaToMaxHealthMultiplier;
        AddResource(SpiritPoints);
        OnDamageDealt += (in dmg) =>
        {
            if (dmg.Target is { } enemy) EarnSpiritPoints(enemy, enemy.HealthFraction, dmg.SimContext);
        };
        OnEnemyDefeated += (ctx, enemy) => EarnSpiritPoints(enemy, 0.0, ctx);
        OnEnemyDefeated += (ctx, enemy) =>
        {
            if (enemy.TallyName == BreakerOfChains.CreatureTallyName) Auras.Apply(BreakerOfChains.Buff, ctx.CurrentTime);
        };
        Auras.OnGained += (aura, _, now) => AuraChanged(aura, now);
        Auras.OnRemoved += (aura, now) => AuraChanged(aura, now);
    }

    private static readonly ulong CooldownRateStats =
        AuraDef.MaskOf(StatType.CooldownRecovery) | AuraDef.MaskOf(StatType.Haste) | AuraDef.MaskOf(StatType.HasteRating);

    private void AuraChanged(Aura aura, SimTime now)
    {
        var acceleration = CooldownAccelerationAuraIds.Count > 0 && CooldownAccelerationAuraIds.Contains(aura.Id);
        if (acceleration) _accelerationAuraChanges++;
        if (!acceleration && !aura.Def.Changes(CooldownRateStats)) return;
        foreach (var state in Cooldowns.Values) state.Advance(now);
    }

    private int _rateRecovery, _rateHaste, _rateHasteRating, _rateAccelerations, _rateBonuses, _rateCompounds, _rateAccelerationAuras, _rateStatsVersion;
    private StatBlock? _rateStats;
    private long _rateInputsVersion;
    private int _accelerationAuraChanges;

    internal long CooldownRateInputs(SimTime now)
    {
        Auras.CleanExpired(now);
        var recovery = Auras.StatVersion(StatType.CooldownRecovery);
        var haste = Auras.StatVersion(StatType.Haste);
        var hasteRating = Auras.StatVersion(StatType.HasteRating);
        var stats = Stats;
        if (recovery != _rateRecovery || haste != _rateHaste || hasteRating != _rateHasteRating
            || CooldownAccelerations.Count != _rateAccelerations || CooldownRecoveryBonuses.Count != _rateBonuses
            || CooldownRecoveryCompounds.Count != _rateCompounds
            || _accelerationAuraChanges != _rateAccelerationAuras
            || !ReferenceEquals(stats, _rateStats) || stats.Version != _rateStatsVersion)
        {
            (_rateRecovery, _rateHaste, _rateHasteRating) = (recovery, haste, hasteRating);
            (_rateAccelerations, _rateBonuses, _rateCompounds, _rateAccelerationAuras, _rateStats, _rateStatsVersion) =
                (CooldownAccelerations.Count, CooldownRecoveryBonuses.Count, CooldownRecoveryCompounds.Count, _accelerationAuraChanges, stats, stats.Version);
            _rateInputsVersion++;
        }
        return _rateInputsVersion;
    }

    public abstract GameHeroRecord Record { get; }

    public bool TakesLoggedHealth => Record.Role is Role.Tank or Role.Healer;

    public EngineOverrides Overrides { get; internal set; } = EngineOverrides.None;

    internal FightGuard? FightGuard { get; set; }

    public Tunings Tunings
    {
        get => field ??= Tunings.Default;
        internal set
        {
            field = Tunings.SetOnce(field, value, this);
            Auras.Tunings = ReferenceEquals(value, Tunings.Default) ? null : value;
        }
    }

    private readonly List<AbilityOverride> _abilityOverrides = new();

    public IReadOnlyList<AbilityOverride> AbilityOverrides => _abilityOverrides;

    internal AbilityOverride? OverrideOf(Ability ability)
    {
        var found = Overrides.ForAbility(ability);
        if (found != null) _abilityOverrides.Add(found);
        return found;
    }

    public SimulationContext? SimContext { get; internal set; }

    public EnemyTarget CurrentTarget { get; set; } = null!;
    public Weapon? EquippedWeapon { get; set; }
    public Ability? WeaponAbility { get; set; }
    public List<Ability> Abilities { get; } = new();
    public List<Glyph> Glyphs { get; } = new();
    public List<Augmentation> Augmentations { get; } = new();
    public List<Legendary> Legendaries { get; } = new();
    public List<Gem> Gems { get; } = new();
    public List<Talent> Talents { get; } = new();
    public RelicPassive? Relic1 { get; set; }
    public RelicPassive? Relic2 { get; set; }
    public IEnumerable<RelicPassive> RelicPassives => new[] { Relic1, Relic2 }.OfType<RelicPassive>();

    public Dictionary<CooldownId, CooldownState> Cooldowns { get; } = new();
    public int CooldownsVersion { get; private set; }
    public SimTime GlobalCooldownEndTime { get; set; } = SimTime.Zero;

    public double GlobalCooldownSeconds { get; set; } = BaseGlobalCooldownSeconds;

    public bool GlobalCooldownScalesWithHaste { get; protected set; } = true;

    public UnmodeledFeatureList UnmodeledFeatures { get; } = new();

    public List<AuraDef> PassiveAuras { get; } = new();

    public List<AuraDef> SituationalAuras { get; } = new();

    public List<AuraDef> LoggedSituationalAuras { get; } = new();

    private readonly List<DefensiveProc> _defensiveProcs = new();

    public IReadOnlyList<DefensiveProc> DefensiveProcs => _defensiveProcs;

    public void AddDefensiveProc(ProcKey procKey, Action<SimulationContext, EnemyTarget?> fire, bool simTriggered = false) =>
        _defensiveProcs.Add(new DefensiveProc(procKey, fire, simTriggered));

    public double DealDefensiveProcHit(SimulationContext ctx, EnemyTarget enemy, int damageLogId, TallyName abilityName) =>
        ctx.ApplyDamage(this, enemy, ctx.Outcomes.LoggedHitAmount(damageLogId, enemy, ctx), damageLogId, abilityName, canCrit: false, 0.0, 1.0);

    public bool PulsesFollowLog { get; set; }

    public bool FollowsLog { get; set; }

    public virtual bool ReplayReadsDifficulty => false;

    public virtual IReadOnlyList<AuraDef> MemberAuras => [];

    public bool ApplyMemberAura(PartyMember member, AuraDef aura, SimTime now)
    {
        if (FollowsLog && MemberAuras.Contains(aura)) return false;
        member.Actor.Auras.Apply(aura, now);
        return true;
    }

    public virtual void TakeLoggedMemberAbsorbed(SimulationContext ctx, PartyMember member, int absorbLogId, double amount) { }

    public virtual IReadOnlyList<int> MemberEffectLogIds => [];

    public event Action<int, PartyMember, double, SimulationContext>? OnMemberEffect;

    public void RaiseMemberEffect(int logId, PartyMember member, double amount, SimulationContext ctx) =>
        OnMemberEffect?.Invoke(logId, member, amount, ctx);

    public void AddLoggedPulse(ProcKey procKey, Action<SimulationContext, EnemyTarget?> pulse) => AddDefensiveProc(procKey, pulse);

    public List<AuraDef> BossAuras { get; } = new();

    public double ClassDamageTuning { get; set; } = 1.0;

    public const int TalentPoints = 14;

    public abstract IReadOnlyList<TalentSlot> TalentTreeSlots { get; }

    public virtual PerkHeroRow? PerkRow => null;

    public abstract MainStat MainStat { get; }

    public virtual IReadOnlyDictionary<int, string> WeaponNames { get; } = new Dictionary<int, string>();

    public HashSet<AuraDef> RuntimeAuras { get; } = new();

    public HashSet<int> DotDamageIds { get; } = new();

    public FlushingTick? QueueFlushingTick { get; set; }

    public List<Func<EnemyTarget, SimTime, double>> TargetCritChanceBonuses { get; } = new();

    public List<Func<EnemyTarget, SimTime, double>> TargetDamageMultipliers { get; } = new();

    public double EnemyDamageTakenAmp { get; set; }

    public List<Func<Ability, SimTime, double>> AbilityDamageMultipliers { get; } = new();

    public List<Func<Ability, SimTime, double>> AbilityHealMultipliers { get; } = new();

    public List<Func<Ability, SimTime, double>> CooldownAccelerations { get; } = new();

    public List<Func<SimTime, double>> CooldownRecoveryBonuses { get; } = new();

    public List<Func<SimTime, double>> CooldownRecoveryCompounds { get; } = new();

    public HashSet<AuraId> CooldownAccelerationAuraIds { get; } = new();

    public double SpiritOfHeroismDurationBonus { get; set; }

    public List<AuraDef> SpiritOfHeroismAuras { get; } = new();

    public const int SpiritOfHeroismEffectId = 2253;
    public const double SpiritOfHeroismSeconds = 20.0;
    public const double SpiritOfHeroismHaste = 0.3;

    public static readonly AuraDef SpiritOfHeroism = AuraDef.Effect("Spirit of Heroism", SpiritOfHeroismEffectId, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public virtual AuraDef SpiritOfHeroismAura => SpiritOfHeroism;

    public event DamageDealtHandler? OnDamageDealt
    {
        add { if (value != null) Subscribe(new DamageDealtSubscriber(null, null, value)); }
        remove
        {
            var index = _damageDealt.FindLastIndex(s => s.Ability == null && s.DamageId == null && s.Handler == value);
            if (index < 0) return;
            _damageDealt.RemoveAt(index);
            ForgetDamageDealtTables();
        }
    }

    public void OnDamageDealtBy(int damageId, DamageDealtHandler handler) =>
        Subscribe(new DamageDealtSubscriber(damageId, null, handler));

    internal void SubscribeHits(Ability ability) => Subscribe(new DamageDealtSubscriber(null, ability, null));

    private readonly record struct DamageDealtSubscriber(int? DamageId, Ability? Ability, DamageDealtHandler? Handler)
    {
        public bool Receives(int damageId) =>
            Ability != null ? Ability.DamageLogId == damageId : DamageId == null || DamageId == damageId;
    }

    private readonly List<DamageDealtSubscriber> _damageDealt = new();
    private readonly Dictionary<int, DamageDealtSubscriber[]> _damageDealtById = new();
    private const int RecentDamageIds = 64;
    private readonly int[] _recentDamageIds = NoRecentDamageIds();
    private readonly DamageDealtSubscriber[][] _recentSubscribers = new DamageDealtSubscriber[RecentDamageIds][];

    private static int[] NoRecentDamageIds()
    {
        var ids = new int[RecentDamageIds];
        Array.Fill(ids, int.MinValue);
        return ids;
    }

    private void ForgetDamageDealtTables()
    {
        _damageDealtById.Clear();
        Array.Fill(_recentDamageIds, int.MinValue);
        Array.Clear(_recentSubscribers);
    }

    private void Subscribe(DamageDealtSubscriber subscriber)
    {
        _damageDealt.Add(subscriber);
        ForgetDamageDealtTables();
    }
    public event Action<Ability, EnemyTarget?, SimTime>? OnCastStarted;
    public event Action<Ability, EnemyTarget?, SimTime>? OnCastCompleted;
    public event Action<Ability, EnemyTarget?, SimTime>? OnCastCancelled;
    public event Action<Ability, EnemyTarget?, SimTime, bool>? OnChannelEnded;
    public event Action<Ability, EnemyTarget?, double, SimulationContext>? OnChannelTick;
    public event Action<ResourceDef, double, SimTime>? OnResourceSpent;
    public event Action<ResourceDef, double, SimTime>? OnResourceOverflow;
    public event Action<ResourceDef, double, EnemyTarget?, SimulationContext>? OnResourceGained;
    public event Action<ResourceDef, double, SimulationContext>? OnResourceRefunded;
    public event Action<SimulationContext>? SpiritOfHeroismStarted;
    public event Action<SimulationContext>? SpiritOfHeroismEnded;
    public event Action<ResourceDef?, double, SimulationContext>? OnSpiritRefund;
    public event Action<CastBonus>? OnCastResolving;

    public event Action<SimulationContext, EnemyTarget>? OnEnemyDefeated;

    internal void TriggerEnemyDefeated(SimulationContext ctx, EnemyTarget enemy) => OnEnemyDefeated?.Invoke(ctx, enemy);

    public event Action<SimulationContext, EnemyTarget, string>? OnInterrupt;

    internal void TriggerInterrupt(SimulationContext ctx, EnemyTarget enemy, string ability) => OnInterrupt?.Invoke(ctx, enemy, ability);

    public event Action<SimulationContext, EnemyTarget>? OnHarmfulEffectApplied;

    public void TriggerHarmfulEffectApplied(SimulationContext ctx, EnemyTarget enemy) => OnHarmfulEffectApplied?.Invoke(ctx, enemy);

    public event Action<SimulationContext>? OnDied;

    public void TriggerDied(SimulationContext ctx) => OnDied?.Invoke(ctx);

    public event Action<HealingDone, Ability?, PartyMember, SimulationContext>? OnHealingDone;

    internal void RaiseHealingDone(in HealingDone heal, Ability? ability, PartyMember member, SimulationContext ctx) =>
        OnHealingDone?.Invoke(heal, ability, member, ctx);

    public event Action<Absorb, PartyMember, SimulationContext>? OnAbsorbApplied;

    internal void RaiseAbsorbApplied(Absorb absorb, PartyMember member, SimulationContext ctx) => OnAbsorbApplied?.Invoke(absorb, member, ctx);

    public event Action<Absorb, PartyMember, double, SimulationContext>? OnAbsorbed;

    internal void RaiseAbsorbed(Absorb absorb, PartyMember member, double amount, SimulationContext ctx) => OnAbsorbed?.Invoke(absorb, member, amount, ctx);

    public event Action<double, SimulationContext>? OnHealthChanged;

    internal void RaiseHealthChanged(double before, SimulationContext ctx) => OnHealthChanged?.Invoke(before, ctx);

    public event Action<IncomingHit, SimulationContext>? OnIncomingHit;

    internal void RaiseIncomingHit(in IncomingHit hit, SimulationContext ctx) => OnIncomingHit?.Invoke(hit, ctx);

    public event Action<DamageTaken, IncomingHit, SimulationContext>? OnDamageTaken;

    internal void RaiseDamageTaken(in DamageTaken taken, in IncomingHit hit, SimulationContext ctx) => OnDamageTaken?.Invoke(taken, hit, ctx);

    public PartyMember? CastMember { get; internal set; }

    public double ClassHealTuning { get; set; } = 1.0;

    public double HealScale(SimTime now) => Auras.Fold(StatType.HealScale, 1.0, now);

    public double OutgoingAbsorptionMultiplier(SimTime now) => Auras.Fold(StatType.OutgoingAbsorptionMultiplier, 1.0, now);

    public ActiveCast? CurrentCast { get; internal set; }

    public ActiveChannel? CurrentChannel { get; internal set; }

    public void TriggerDamageDealt(in DamageContext hit)
    {
        var id = hit.AbilityId;
        var recent = id & (RecentDamageIds - 1);
        DamageDealtSubscriber[] subscribers;
        if (_recentDamageIds[recent] == id) subscribers = _recentSubscribers[recent];
        else
        {
            if (!_damageDealtById.TryGetValue(id, out subscribers!)) subscribers = DamageDealtSubscribers(id);
            _recentDamageIds[recent] = id;
            _recentSubscribers[recent] = subscribers;
        }
        foreach (var subscriber in subscribers)
        {
            if (subscriber.Ability != null) subscriber.Ability.RaiseHit(in hit);
            else subscriber.Handler!(in hit);
        }
    }
    private DamageDealtSubscriber[] DamageDealtSubscribers(int id)
    {
        var subscribers = _damageDealt.Where(s => s.Receives(id)).ToArray();
        _damageDealtById[id] = subscribers;
        return subscribers;
    }

    public void TriggerCastStarted(Ability ability, EnemyTarget? target, SimTime now = default) => OnCastStarted?.Invoke(ability, target, now);
    public void TriggerCastCompleted(Ability ability, EnemyTarget? target, SimTime now = default) => OnCastCompleted?.Invoke(ability, target, now);
    public void TriggerCastCancelled(Ability ability, EnemyTarget? target, SimTime now = default) => OnCastCancelled?.Invoke(ability, target, now);
    public void TriggerChannelEnded(Ability ability, EnemyTarget? target, SimTime now, bool clipped) => OnChannelEnded?.Invoke(ability, target, now, clipped);
    public void TriggerChannelTick(Ability ability, EnemyTarget? target, double fraction, SimulationContext ctx) => OnChannelTick?.Invoke(ability, target, fraction, ctx);

    public static readonly ResourceDef SpiritPoints = new("Spirit", Max: 100);
    public const double SpiritPointRegenSeconds = 3.0;
    public const double SpiritPointRegenAmount = 1.0;
    public const double SpiritAbilityBaseCost = 100.0;

    public const double SpiritFromDamageScaler = 0.25;

    public void EarnSpiritPoints(EnemyTarget enemy, double healthFraction, SimulationContext ctx)
    {
        if (enemy.SpiritPointValue <= 0 || healthFraction >= enemy.SpiritHealthFraction) return;
        var lost = enemy.SpiritHealthFraction - healthFraction;
        enemy.SpiritHealthFraction = healthFraction;
        var gained = lost * enemy.SpiritPointValue * SpiritFromDamageScaler;
        GainResource(SpiritPoints, gained * Auras.Fold(StatType.SpiritGenerationDamage, 1.0), ctx);
    }

    public double SpiritPointsPerSpiritRefund { get; protected set; } = 1.0;

    public double SpiritAbilityCostReduction { get; set; }

    public double SpiritAbilityCost => SpiritAbilityBaseCost * (1.0 - SpiritAbilityCostReduction);

    public void AddMaxSpiritPoints(double amount) => Resources.Get(SpiritPoints).Max += amount;

    public void BeginFight(SimulationContext ctx)
    {
        _regenerateSpirit ??= RegenerateSpirit;
        ScheduleSpiritRegeneration(ctx);
        OnFightBegins(ctx);
        FightBegun?.Invoke(ctx);
    }

    private Action<SimulationContext>? _regenerateSpirit;
    private ScheduledEvent? _spiritRegeneration;

    private void RegenerateSpirit(SimulationContext ctx)
    {
        GainResource(SpiritPoints, SpiritPointRegenAmount, ctx);
        ScheduleSpiritRegeneration(ctx);
    }

    private void ScheduleSpiritRegeneration(SimulationContext ctx)
    {
        var seconds = SpiritPointRegenSeconds * Auras.Fold(StatType.SpiritRegenPeriod, 1.0, ctx.CurrentTime);
        _spiritRegeneration = ctx.Schedule(SimTime.FromSeconds(seconds), _regenerateSpirit!, "Spirit Point regeneration");
    }

    internal void RestartSpiritRegeneration(SimulationContext ctx)
    {
        _spiritRegeneration?.Cancel();
        ScheduleSpiritRegeneration(ctx);
    }

    public event Action<SimulationContext>? FightBegun;

    protected virtual void OnFightBegins(SimulationContext ctx) { }

    public virtual void RegenerateResources(SimTime now) { }

    public List<ResourceDef> ResourceDefs { get; } = new();

    protected void AddResource(ResourceDef resource, double? max = null, double? initial = null)
    {
        ResourceDefs.Add(resource);
        var most = max ?? resource.Max;
        Resources.Register(resource, most, Math.Min(initial ?? resource.Initial, most));
    }

    public ResourceDef? FindResource(string aplName) =>
        aplName == SpiritPoints.AplName ? SpiritPoints
            : ResourceDefs.FirstOrDefault(r => r.AplName == aplName || r.Aliases.Contains(aplName));

    public double ResourceAmount(ResourceDef resource) => Resources.Get(resource).Current;

    public double GainResource(ResourceDef resource, double amount, SimulationContext? ctx, EnemyTarget? from = null) =>
        AddToResource(resource, amount, ctx, from, isGain: true);

    private double AddToResource(ResourceDef resource, double amount, SimulationContext? ctx, EnemyTarget? from, bool isGain)
    {
        var state = Resources.Get(resource);
        var added = Math.Min(amount, Math.Max(0.0, state.Max - state.Current));
        state.Current += added;
        if (amount - added > 0) OnResourceOverflow?.Invoke(resource, amount - added, ctx?.CurrentTime ?? default);
        if (isGain && added > 0 && ctx != null) OnResourceGained?.Invoke(resource, added, from, ctx);
        return added;
    }

    public CastBonus PrepareCast(Ability ability, EnemyTarget? target, SimTime now, object? source = null, SimulationContext? ctx = null)
    {
        var cast = new CastBonus(ability, target, now, source, ctx) { Member = source == null ? CastMember : null };
        OnCastResolving?.Invoke(cast);
        return cast;
    }

    public void SpendResource(ResourceDef resource, double amount, SimulationContext? ctx)
    {
        var state = Resources.Get(resource);
        state.Current = Math.Max(0.0, state.Current - amount);
        NotifyResourceSpent(resource, amount, ctx?.CurrentTime ?? default);
        if (amount <= 0 || ctx == null || resource != SpiritRefundResource) return;
        if (!TriggerSpiritRefund(resource, amount, ctx)) return;
        ctx.Schedule(SimTime.FromSeconds(SpiritRefundDelaySeconds), c =>
        {
            AddToResource(resource, amount, c, null, isGain: false);
            OnResourceRefunded?.Invoke(resource, amount, c);
        }, "Spirit Refund");
    }

    protected bool TriggerSpiritRefund(ResourceDef? resource, double amount, SimulationContext ctx)
    {
        if (!RollSpiritRefund(ctx)) return false;
        Auras.Apply(RisingSpirit, ctx.CurrentTime);
        OnSpiritRefund?.Invoke(resource, amount, ctx);
        GainResource(SpiritPoints, SpiritPointsPerSpiritRefund, ctx);
        return true;
    }

    public void NotifyResourceSpent(ResourceDef resource, double amount, SimTime now) => OnResourceSpent?.Invoke(resource, amount, now);

    public ResourceDef? SpiritRefundResource { get; protected set; }

    public static readonly ProcKey SpiritRefundProc = ProcKey.Of("spirit_refund");
    public const double SpiritRefundDelaySeconds = 0.2;

    public const int RisingSpiritEffectId = 3115;
    public const double RisingSpiritSeconds = 10.0;
    public const int RisingSpiritMaxStacks = 10;
    public const double RisingSpiritPrimaryStatPerStack = 0.05;
    public const double RisingSpiritReapplySeconds = 2.0;
    public const double RisingSpiritDurationLimitSeconds = 20.0;

    public static readonly AuraDef RisingSpirit = AuraDef.Effect("Rising Spirit", RisingSpiritEffectId, RisingSpiritSeconds,
        RisingSpiritMaxStacks, StatModifier.Add(StatType.PrimaryAttributeMultiplier, RisingSpiritPrimaryStatPerStack))
        with { ReapplyExtendsSeconds = RisingSpiritReapplySeconds, ExtendedDurationLimitSeconds = RisingSpiritDurationLimitSeconds };

    public List<Func<SimTime, bool>> GuaranteedSpiritRefunds { get; } = new();

    private bool RollSpiritRefund(SimulationContext ctx)
    {
        foreach (var guaranteed in GuaranteedSpiritRefunds)
        {
            if (guaranteed(ctx.CurrentTime)) return true;
        }
        var spirit = SpiritPercent(ctx.CurrentTime);
        return ctx.Outcomes.RollProc(SpiritRefundProc, spirit / (1.0 + spirit), ctx);
    }

    public AuraDef Register(AuraDef def)
    {
        RuntimeAuras.Add(def);
        return def;
    }

    public void ActivateSpiritOfHeroism(SimulationContext ctx)
    {
        var spirit = Tunings.Aura(SpiritOfHeroismAura);
        var heroism = spirit.WithDuration(spirit.Duration.TotalSeconds + SpiritOfHeroismDurationBonus);
        var applied = Auras.Apply(heroism, ctx.CurrentTime);
        foreach (var aura in SpiritOfHeroismAuras) Auras.Apply(aura, ctx.CurrentTime);
        SpiritOfHeroismStarted?.Invoke(ctx);
        ctx.ScheduleAt(applied.ExpiresAt, c =>
        {
            if (Auras.HasAura(heroism, c.CurrentTime)) return;
            foreach (var aura in SpiritOfHeroismAuras) Auras.Remove(aura, c.CurrentTime);
            SpiritOfHeroismEnded?.Invoke(c);
        }, "Spirit of Heroism ends");
    }

    public double AbilityDamageMultiplier(Ability ability, SimTime now)
    {
        var mult = 1.0;
        foreach (var multiplier in AbilityDamageMultipliers) mult *= multiplier(ability, now);
        return mult;
    }

    public double AbilityHealMultiplier(Ability ability, SimTime now)
    {
        var mult = 1.0;
        foreach (var multiplier in AbilityHealMultipliers) mult *= multiplier(ability, now);
        return mult;
    }

    public double CooldownRate(Ability ability, SimTime now)
    {
        var rate = (ability.IgnoresCooldownRecovery ? 1.0 : CooldownRecovery(now)) + CooldownAcceleration(ability, now);
        return ability.ChargesRechargeWithHaste ? rate + GetHaste(now) : rate;
    }

    public double CooldownRecovery(SimTime now)
    {
        var recovery = 1.0 + Auras.SumBonuses(StatType.CooldownRecovery, now);
        foreach (var bonus in CooldownRecoveryBonuses) recovery += bonus(now);
        foreach (var compound in CooldownRecoveryCompounds) recovery *= compound(now);
        return recovery;
    }

    public double CooldownAcceleration(Ability ability, SimTime now)
    {
        var accel = 0.0;
        foreach (var acceleration in CooldownAccelerations) accel += acceleration(ability, now);
        return accel;
    }

    public double PrimaryAttribute(SimTime now)
    {
        if (IsCurrent(ref _primaryAttribute, StatType.PrimaryAttribute, StatType.PrimaryAttributeMultiplier, now)) return _primaryAttribute.Value;
        var value = Auras.Fold(StatType.PrimaryAttribute, Stats.PrimaryStat, now);
        return _primaryAttribute.Value = value * Auras.Fold(StatType.PrimaryAttributeMultiplier, 1.0, now);
    }

    public double CritChance(SimTime now) =>
        IsCurrent(ref _critChance, StatType.CritRating, StatType.CritChance, now)
            ? _critChance.Value
            : _critChance.Value = Auras.Fold(StatType.CritChance,
                StatBlock.WithExtraRating(Stats.CritPercent, Stats.CritRating, Auras.Fold(StatType.CritRating, 0.0, now)), now);

    public double CritChanceAgainst(EnemyTarget? target, SimTime now)
    {
        var chance = CritChance(now);
        if (target != null)
        {
            foreach (var bonus in TargetCritChanceBonuses) chance += bonus(target, now);
        }
        return chance;
    }

    public double CritMultiplier(SimTime now) => Auras.Fold(StatType.CritMultiplier, StatBlock.BaseCritMultiplier, now);

    public double GetHaste(SimTime now) =>
        IsCurrent(ref _haste, StatType.HasteRating, StatType.Haste, now)
            ? _haste.Value
            : _haste.Value = Math.Max(0.0,
                Auras.Fold(StatType.Haste,
                    1.0 + StatBlock.WithExtraRating(Stats.HastePercent, Stats.HasteRating, Auras.Fold(StatType.HasteRating, 0.0, now)), now) - 1.0);

    public double MaxHealth(SimTime now) => Auras.Fold(StatType.MaxHealth, Stats.MaxHealth, now);

    public double Expertise(SimTime now) =>
        IsCurrent(ref _expertise, StatType.ExpertiseRating, StatType.Expertise, now)
            ? _expertise.Value
            : _expertise.Value = StatBlock.WithExtraRating(Stats.ExpertisePercent, Stats.ExpertiseRating, Auras.Fold(StatType.ExpertiseRating, 0.0, now))
                                 + Auras.Fold(StatType.Expertise, 0.0, now);

    public double SpiritPercent(SimTime now) =>
        IsCurrent(ref _spirit, StatType.SpiritRating, StatType.Spirit, now)
            ? _spirit.Value
            : _spirit.Value = StatBlock.WithExtraRating(Stats.SpiritPercent, Stats.SpiritRating, Auras.Fold(StatType.SpiritRating, 0.0, now))
                              + Auras.Fold(StatType.Spirit, 0.0, now);

    private DerivedStat _primaryAttribute, _critChance, _haste, _expertise, _spirit;

    private bool IsCurrent(ref DerivedStat stat, StatType first, StatType second, SimTime now)
    {
        Auras.CleanExpired(now);
        return stat.IsCurrent(Auras.StatVersion(first), Auras.StatVersion(second), Stats);
    }

    private struct DerivedStat
    {
        public double Value;
        private int _first, _second, _blockVersion;
        private StatBlock? _block;

        public bool IsCurrent(int first, int second, StatBlock block)
        {
            if (ReferenceEquals(_block, block) && _first == first && _second == second && _blockVersion == block.Version) return true;
            (_first, _second, _block, _blockVersion) = (first, second, block, block.Version);
            return false;
        }
    }

    public double DamageScale(SimTime now) => Auras.Fold(StatType.DamageScale, 1.0, now);

    public double DamageMultiplierAgainst(EnemyTarget? target, SimTime now, bool incoming = true)
    {
        var mult = 1.0;
        if (target != null)
        {
            foreach (var multiplier in TargetDamageMultipliers) mult *= multiplier(target, now);
            if (incoming) mult *= target.Auras.Fold(StatType.IncomingDamageMultiplier, 1.0, now);
            if (incoming && EnemyDamageTakenAmp > 0) mult *= PartyComposition.EnemyDamageTakenFactor(EnemyDamageTakenAmp, target.HealthFraction);
        }
        return mult;
    }

    public CooldownState CooldownOf(Ability ability)
    {
        if (ability.KnownCooldownVersion == CooldownsVersion && ReferenceEquals(ability.Owner, this) && ability.KnownCooldown is { } known) return known;
        var id = CooldownKeyOf(ability);
        if (!Cooldowns.TryGetValue(id, out var state))
        {
            state = NewCooldownState(ability);
            Cooldowns[id] = state;
            CooldownsVersion++;
        }
        (ability.KnownCooldown, ability.KnownCooldownVersion) = (state, CooldownsVersion);
        return state;
    }

    private CooldownState NewCooldownState(Ability ability) => new(ability.MaxCharges, this, ability);

    private readonly List<Ability> _cooldownAbilities = new();

    internal CooldownId CooldownIdOf(Ability ability)
    {
        for (var index = 0; index < _cooldownAbilities.Count; index++)
        {
            if (_cooldownAbilities[index].TallyName.Folded == ability.TallyName.Folded) return new CooldownId(index);
        }
        _cooldownAbilities.Add(ability);
        return new CooldownId(_cooldownAbilities.Count - 1);
    }

    private CooldownId CooldownKeyOf(Ability ability) => ReferenceEquals(ability.Owner, this) ? ability.CooldownId : CooldownIdOf(ability);

    public CooldownState? FindCooldown(Ability ability) => Cooldowns.GetValueOrDefault(CooldownKeyOf(ability));

    public bool IsCooldownReady(Ability ability, SimTime now) =>
        FindCooldown(ability) is not { } state || state.ChargesAt(now) > 0;

    public double GetCooldownRemains(Ability ability, SimTime now) =>
        FindCooldown(ability) is { } state && state.ChargesAt(now) == 0
            ? Math.Max(0.0, (state.NextChargeAt - now).TotalSeconds)
            : 0.0;

    public void ReduceCooldown(Ability ability, SimTime amount, SimTime now = default) => FindCooldown(ability)?.Reduce(amount, now);

    public void ReduceCooldown<T>(SimTime amount, SimTime now = default) where T : Ability
    {
        var ability = GetAbility<T>();
        if (ability != null) ReduceCooldown(ability, amount, now);
    }

    public bool IsCooldownReady<T>(SimTime now) where T : Ability
    {
        var ability = GetAbility<T>();
        return ability == null || IsCooldownReady(ability, now);
    }

    public double GetCooldownRemains<T>(SimTime now) where T : Ability
    {
        var ability = GetAbility<T>();
        return ability != null ? GetCooldownRemains(ability, now) : 0.0;
    }

    public abstract void Initialize();

    public virtual void FinalizeBuild() { }
    public abstract void ResetForIteration();

    public Ability? GetAbility(string name) =>
        Abilities.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public T? GetAbility<T>() where T : Ability =>
        Abilities.OfType<T>().FirstOrDefault(a => a.GetType() == typeof(T)) ?? Abilities.OfType<T>().FirstOrDefault();

    public bool HasTalent<T>() where T : Talent => Talents.OfType<T>().Any();

    public T? GetTalent<T>() where T : Talent =>
        Talents.OfType<T>().FirstOrDefault();


    private readonly Dictionary<BadLuckProc, int> _badLuckMisses = new();

    public bool RollBadLuckProc(SimulationContext ctx, BadLuckProc proc, double step, EnemyTarget? target = null)
    {
        var misses = _badLuckMisses.GetValueOrDefault(proc);
        var procced = ctx.Outcomes.RollProc(proc.ProcKey, Math.Min(1.0, (misses + 1) * step), ctx, target);
        _badLuckMisses[proc] = procced ? 0 : misses + 1;
        return procced;
    }

    protected void ResetCombatState()
    {
        Resources.Reset();
        _badLuckMisses.Clear();
        foreach (var gem in Gems) gem.ResetLive();
        Auras.ClearAll();
        Auras.ClearTimers();
        QueueFlushingTick = null;
        Cooldowns.Clear();
        CooldownsVersion++;
        GlobalCooldownEndTime = SimTime.Zero;
        CurrentCast = null;
        CurrentChannel = null;
        if (ClassDamageTuning != 1.0)
        {
            Auras.Apply(AuraDef.Internal("Class tuning", 0, 1, StatModifier.More(StatType.DamageScale, ClassDamageTuning)), SimTime.Zero);
        }
        foreach (var passive in PassiveAuras) Auras.Apply(passive, SimTime.Zero);
        foreach (var situational in SituationalAuras) Auras.Apply(situational, SimTime.Zero);
        if (TankReducedIncomingDamage.Has(this)) Auras.Apply(TankReducedIncomingDamage.Aura, SimTime.Zero);
    }
}

public sealed class CooldownState
{
    private const double LeastRechargeRate = 1e-9;

    private readonly Hero? _hero;
    private readonly Ability? _ability;
    private int _charges;
    private double _remaining;
    private double _rechargeBase;
    private SimTime _last;
    private double _rate = 1.0;
    private long _rateReadAt = -1;
    private bool _rateStale = true;
    private bool _advancing;

    public CooldownState(int maxCharges)
    {
        MaxCharges = Math.Max(1, maxCharges);
        _charges = MaxCharges;
    }

    internal CooldownState(int maxCharges, Hero hero, Ability ability) : this(maxCharges) => (_hero, _ability) = (hero, ability);

    private void ReadRate(SimTime now)
    {
        if (_hero == null) return;
        var inputs = _hero.CooldownRateInputs(now);
        if (inputs == _rateReadAt) return;
        _rateReadAt = inputs;
        _rate = _hero.CooldownRate(_ability!, now);
    }

    public int MaxCharges { get; }
    private bool Recharging => _charges < MaxCharges;

    public SimTime NextChargeAt => _last + SimTime.FromSeconds(_remaining / Math.Max(LeastRechargeRate, _rate));

    public int ChargesAt(SimTime now)
    {
        Advance(now);
        return _charges;
    }

    public double RechargedPart(SimTime now, SimTime time)
    {
        Advance(now);
        if (!Recharging || _rechargeBase <= 0) return 0.0;
        return Math.Clamp(1.0 - Math.Max(0.0, (NextChargeAt - time).TotalSeconds) * _rate / _rechargeBase, 0.0, 1.0);
    }

    public double RechargePerSecond(SimTime now)
    {
        Advance(now);
        return Recharging && _rechargeBase > 0 ? _rate / _rechargeBase : 0.0;
    }

    public void Spend(SimTime now, double rechargeSeconds)
    {
        Advance(now);
        if (_charges <= 0) return;
        var wasFull = _charges == MaxCharges;
        _charges--;
        if (wasFull)
        {
            _rechargeBase = rechargeSeconds;
            _remaining = rechargeSeconds;
            if (_rateStale && !_advancing)
            {
                _advancing = true;
                try { ReadRate(now); }
                finally { _advancing = false; }
            }
            _rateStale = false;
        }
    }

    public void Reduce(SimTime amount, SimTime now)
    {
        Advance(now);
        if (!Recharging) return;
        _remaining -= amount.TotalSeconds;
        while (Recharging && _remaining <= 0)
        {
            _charges++;
            if (Recharging) _remaining += _rechargeBase;
        }
        if (!Recharging) _remaining = 0;
    }

    public void ResetAll()
    {
        _charges = MaxCharges;
        _remaining = 0;
        _rateStale = true;
    }

    public void GrantCharge(SimTime now)
    {
        Advance(now);
        if (_charges >= MaxCharges) return;
        _charges++;
        if (!Recharging) _remaining = 0;
    }

    public void Advance(SimTime now)
    {
        if (now < _last || _advancing) return;
        _advancing = true;
        try
        {
            var time = _last;
            while (time < now && Recharging)
            {
                var span = (now - time).TotalSeconds;
                var rate = Math.Max(LeastRechargeRate, _rate);
                var charged = time + SimTime.FromSeconds(_remaining / rate);
                if (charged > now)
                {
                    _remaining -= span * rate;
                    break;
                }
                time = charged;
                _charges++;
                _remaining = Recharging ? _rechargeBase : 0;
            }
            _last = now;
            _rateStale = !Recharging;
            if (!_rateStale) ReadRate(now);
        }
        finally { _advancing = false; }
    }
}
