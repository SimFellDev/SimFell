using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Domain;

public enum AbilityCategory
{
    None,
    Basic,
    Core,
    Power,
    Major,
    Spirit,
    Weapon,
    Relic,
    Defensive,
    Utility,
    Control,
    Movement,
}

[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.NonPublicMethods)]
public abstract class Ability
{
    public int Id { get; }
    public string Name { get; }
    public TallyName TallyName { get; }
    public CooldownId CooldownId { get; }
    public Hero Owner { get; }
    public Tunings Tunings => Owner.Tunings;
    public AbilityCategory Category { get; }
    public double BaseCoefficient { get; protected set => field = Overridden(AbilityField.Coefficient, value); }

    public SimTime CastTime
    {
        get;
        protected set => field = _override is null ? value : SimTime.FromSeconds(_override.Replace(AbilityField.CastTime, value.TotalSeconds));
    }

    public SimTime Cooldown { get; protected set; }
    public int MaxCharges { get; protected set; } = 1;
    public bool IgnoresGcd { get; protected set; } = false;

    public bool Interrupts { get; protected set; }

    public bool UsableDuringGcd { get; protected set; }

    public double? GlobalCooldownSeconds { get; protected set; }

    public bool? GlobalCooldownScalesWithHaste { get; protected set; }

    public int DamageLogId { get; protected set; }

    public double DamageMultiplier { get; protected set; }

    public virtual bool DealsOwnDamage => BaseCoefficient > 0;

    public double CritChanceBonus { get; set; } = 0.0;

    public List<Func<SimulationContext, double>> HitCritChanceBonuses { get; } = new();

    public double CritPowerMultiplier { get; set; } = 1.0;

    public bool ScalesWithExpertise { get; protected set; } = true;

    public bool CooldownScalesWithHaste { get; protected set; } = false;

    public bool ChargesRechargeWithHaste { get; protected set; } = false;

    public bool IgnoresCooldownRecovery { get; protected set; }

    public bool IgnoresCooldownReduction { get; protected set; }

    public bool IsAutoAttack { get; protected set; }


    public bool IsChanneled { get; protected set; } = false;
    public SimTime ChannelDuration { get; protected set; } = SimTime.Zero;
    public double ChannelTickPeriodSeconds { get; protected set; } = 1.0;
    public bool HasChannelTicks => IsChanneled && ChannelTickPeriodSeconds > 0;
    public bool ChannelTicksOnStart { get; protected set; } = false;
    public bool ChannelPartialFinalTick { get; protected set; } = false;
    public bool ChannelFinalTickAlways { get; protected set; } = false;
    public bool ChannelQueuesNextCast { get; protected set; } = false;

    public virtual double ChannelTickPeriodFor(SimulationContext ctx) => ChannelTickPeriodSeconds;

    public double AoeTargetThreshold { get; protected set; } = 0.0;

    public bool SnapshotsDamage { get; protected set; }

    public event DamageDealtHandler? Hit;

    internal CooldownState? KnownCooldown;

    internal int KnownCooldownVersion = -1;

    protected CastBonus? CurrentCast { get; private set; }

    protected double CastDamageMultiplier => CurrentCast?.DamageMultiplier ?? 1.0;

    protected Ability(Hero owner, int id, string name, AbilityCategory category = AbilityCategory.None)
    {
        Owner = owner;
        Id = id;
        DamageLogId = id;
        HealLogId = id;
        Name = name;
        owner.Tunings.NoteRecord(this);
        _override = owner.OverrideOf(this);
        _baseDamageMultiplier = Overridden(AbilityField.DamageMultiplier, 1.0);
        DamageMultiplier = _baseDamageMultiplier;
        TallyName = TallyName.Of(name);
        CooldownId = owner.CooldownIdOf(this);
        Category = category;
        IgnoresCooldownRecovery = category is AbilityCategory.Weapon or AbilityCategory.Relic;
        owner.SubscribeHits(this);
    }

    internal void RaiseHit(in DamageContext hit) => Hit?.Invoke(in hit);

    public virtual void Connect() { }

    private readonly AbilityOverride? _override;

    private readonly double _baseDamageMultiplier;

    private double _cooldownPostAdditive;

    public double BaseCooldownSeconds { get; private set; }

    public int BaseCharges { get; private set; } = 1;

    protected int DefaultCharges { get; private set; } = 1;

    private double Overridden(AbilityField field, double value) => _override?.Replace(field, value) ?? value;

    public void AddCooldownPostAdditive(double seconds)
    {
        _cooldownPostAdditive += seconds;
        var changed = Cooldown + SimTime.FromSeconds(seconds);
        Cooldown = changed > SimTime.Zero ? changed : SimTime.Zero;
    }

    protected void SetCooldown(double seconds, int charges = 1, bool scalesWithHaste = false)
    {
        BaseCooldownSeconds = Overridden(AbilityField.Cooldown, seconds);
        DefaultCharges = charges;
        BaseCharges = (int)Overridden(AbilityField.Charges, charges);
        ApplyCooldown(BaseCooldownSeconds, BaseCharges, scalesWithHaste);
    }

    protected void ChangeCooldown(double multiplier = 1.0, int addedCharges = 0, bool scalesWithHaste = false) =>
        ApplyCooldown(BaseCooldownSeconds * multiplier, BaseCharges + addedCharges, scalesWithHaste);

    private void ApplyCooldown(double seconds, int charges, bool scalesWithHaste)
    {
        Cooldown = SimTime.FromSeconds(Math.Max(0.0, seconds + _cooldownPostAdditive));
        MaxCharges = charges;
        var hasted = seconds > 0 && scalesWithHaste && Category != AbilityCategory.Weapon;
        ChargesRechargeWithHaste = hasted && charges > 1;
        CooldownScalesWithHaste = hasted && charges <= 1;
    }

    protected void SetChannel(double durationSeconds, double tickPeriodSeconds)
    {
        IsChanneled = true;
        ChannelDuration = SimTime.FromSeconds(durationSeconds);
        ChannelTickPeriodSeconds = tickPeriodSeconds;
    }

    public void AddDamageMultiplier(double multiplier) => DamageMultiplier *= multiplier;
    public void ResetDamageMultiplier() => DamageMultiplier = _baseDamageMultiplier;

    public bool IsInstant => CastTime == SimTime.Zero;

    public virtual bool UsesCastTime => true;

    public bool Held { get; set; }

    public bool CastTimeScalesWithHaste { get; protected set; } = true;

    public virtual SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (IsInstant) return SimTime.Zero;
        return CastTimeScalesWithHaste ? SimTime.FromSeconds(CastTime.TotalSeconds / (1.0 + Owner.GetHaste(now))) : CastTime;
    }

    public virtual bool IsAbility(int abilityId) => Id == abilityId;

    public bool IsReady(SimTime now) => Owner.IsCooldownReady(this, now);

    public bool CanCast(SimulationContext ctx) => CanCast(ctx, explain: false, out _);

    public bool CanCast(SimulationContext ctx, out CastRefusal refusal) => CanCast(ctx, explain: true, out refusal);

    protected virtual bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Cooldown > SimTime.Zero && Owner.CooldownOf(this).ChargesAt(ctx.CurrentTime) == 0)
        {
            refusal = new(CastRefusalKind.Cooldown, explain ? $"{Name} on cooldown ({Owner.GetCooldownRemains(this, ctx.CurrentTime):F2}s remaining)" : null);
            return false;
        }
        refusal = default;
        return true;
    }

    public virtual AuraDef? RecastEnds => null;

    public virtual SimTime NextCastChange(SimulationContext ctx) =>
        Cooldown > SimTime.Zero && Owner.FindCooldown(this) is { } state && state.ChargesAt(ctx.CurrentTime) == 0
            ? state.NextChargeAt
            : SimTime.Infinite;

    public virtual void TriggerCooldown(SimulationContext ctx, double cooldownMultiplier = 1.0)
    {
        if (Cooldown <= SimTime.Zero) return;
        Owner.CooldownOf(this).Spend(ctx.CurrentTime, FullCooldownSeconds(ctx.CurrentTime, cooldownMultiplier));
    }

    public double FullCooldownSeconds(SimTime now, double cooldownMultiplier = 1.0)
    {
        var seconds = Cooldown.TotalSeconds * cooldownMultiplier * (IgnoresCooldownReduction ? 1.0 : 1.0 - Owner.Stats.CooldownReductionPct);
        return CooldownScalesWithHaste ? seconds / (1.0 + Owner.GetHaste(now)) : seconds;
    }

    public abstract void Execute(SimulationContext ctx, EnemyTarget target);

    public void ResolveCast(SimulationContext ctx, EnemyTarget target, object? source = null)
    {
        var outer = CurrentCast;
        CurrentCast = Owner.PrepareCast(this, target, ctx.CurrentTime, source, ctx);
        try
        {
            Execute(ctx, target);
        }
        finally
        {
            CurrentCast = outer;
        }
    }

    protected void ResolveCast(SimulationContext ctx, EnemyTarget target, object? source, Action effect)
    {
        var outer = CurrentCast;
        CurrentCast = Owner.PrepareCast(this, target, ctx.CurrentTime, source, ctx);
        try
        {
            effect();
        }
        finally
        {
            CurrentCast = outer;
        }
    }

    public virtual void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction) { }

    public virtual void OnChannelEnd(SimulationContext ctx, EnemyTarget target, bool clipped) { }

    public bool TargetedOffensive { get; protected set; }

    public EnemyTarget? StruckEnemy { get; protected set; }

    public PartyMember? HealedAlly { get; protected set; }

    public virtual double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0)
    {
        var now = ctx.CurrentTime;
        var expertiseAmp = ScalesWithExpertise ? 1.0 + Owner.Expertise(now) : 1.0;
        return BaseCoefficient
               * ScalingStat(now)
               * expertiseAmp
               * DamageScaleFor(ctx)
               * Owner.DamageMultiplierAgainst(target, now)
               * Owner.AbilityDamageMultiplier(this, now)
               * DamageMultiplier
               * damageMultiplier;
    }

    protected virtual double ScalingStat(SimTime now) => Owner.PrimaryAttribute(now);

    public double CritMultiplierAt(SimTime now) => Owner.CritMultiplier(now) * CritPowerMultiplier;

    protected virtual double DamageScaleFor(SimulationContext ctx) => Owner.DamageScale(ctx.CurrentTime);

    public SimulationContext.HitNumbers NumbersNow(SimulationContext ctx, EnemyTarget? target, double damageMultiplier, double critChance)
    {
        var hitCrit = 0.0;
        var bonuses = HitCritChanceBonuses;
        for (var i = 0; i < bonuses.Count; i++) hitCrit += bonuses[i](ctx);
        var now = ctx.CurrentTime;
        return new SimulationContext.HitNumbers(
            BaseDamage(ctx, target, damageMultiplier),
            Owner.CritChanceAgainst(target, now) + CritChanceBonus + critChance + hitCrit,
            CritMultiplierAt(now));
    }

    public double DealKeptHit(SimulationContext ctx, EnemyTarget target, SimulationContext.HitNumbers numbers, TallyName name)
    {
        var hit = ctx.RentHit(Owner, target, DamageLogId, name, canCrit: true, forcedCrit: null, onLanded: null, snapshot: true);
        hit.FromAbility(this, 1.0, 0.0, 0.0);
        hit.KeepNumbers(numbers);
        return ctx.ApplyDamage(hit);
    }

    public virtual double DealDamage(SimulationContext ctx, EnemyTarget target, double damageMultiplier = 1.0, bool canCrit = true, TallyName? overrideName = null, int? overrideId = null, bool? forcedCrit = null,
        Action<SimulationContext, double>? onLanded = null, double extraCritChance = 0.0)
    {
        var castCrit = CurrentCast?.CritChance ?? 0.0;
        var castDamage = CastDamageMultiplier;
        var hit = ctx.RentHit(Owner, target, overrideId ?? DamageLogId, overrideName ?? TallyName, canCrit, forcedCrit, onLanded, SnapshotsDamage);
        hit.FromAbility(this, damageMultiplier * castDamage, castCrit, extraCritChance);
        return ctx.ApplyDamage(hit);
    }

    public AbilityTargetKind TargetKind { get; protected set; } = AbilityTargetKind.Enemy;

    public bool HealsAnAlly { get; protected set; }

    protected PartyMember CastTargetMember(SimulationContext ctx) => CurrentCast?.Member ?? ctx.MemberOf(Owner);

    public const double HealSpread = 0.2;

    public double BaseHeal(SimulationContext ctx, double coefficient)
    {
        var now = ctx.CurrentTime;
        var expertise = ScalesWithExpertise ? 1.0 + Owner.Expertise(now) : 1.0;
        return coefficient * Owner.PrimaryAttribute(now) * expertise * Owner.HealScale(now) * Owner.ClassHealTuning;
    }

    public HealingDone Heal(SimulationContext ctx, PartyMember member, double coefficient, bool periodic = false, int? logId = null)
    {
        var now = ctx.CurrentTime;
        return ctx.ApplyHeal(Owner, this, member, BaseHeal(ctx, coefficient) * Owner.AbilityHealMultiplier(this, now), canCrit: true, Owner.CritChance(now) + CritChanceBonus,
            CritMultiplierAt(now), HealSpread, periodic, logId ?? HealLogId);
    }

    public int HealLogId { get; protected set; }

    public HealingDone HealHealthShare(SimulationContext ctx, PartyMember member, double share, int? logId = null) =>
        ctx.ApplyHeal(Owner, this, member, share * member.Health.Max * Owner.AbilityHealMultiplier(this, ctx.CurrentTime), canCrit: false, 0.0, 1.0, 0.0, logId: logId ?? HealLogId);

    public HealingDone HealAmount(SimulationContext ctx, PartyMember member, double amount, bool periodic = false, int? logId = null,
        bool notReflectable = false) =>
        ctx.ApplyHeal(Owner, this, member, amount * Owner.AbilityHealMultiplier(this, ctx.CurrentTime), canCrit: false, 0.0, 1.0, 0.0, periodic, logId ?? HealLogId, notReflectable);

    public PeriodicEffect BeginPeriodicHeal(SimulationContext ctx, PartyMember member, double coefficientPerTick, double durationSeconds,
        double periodSeconds, string? name = null, int? logId = null) =>
        PeriodicEffect.BeginHasted(ctx, Owner, name ?? Name, durationSeconds, periodSeconds, tickOnStart: false, partialFinalTick: true,
            onTick: (c, fraction) => Heal(c, member, coefficientPerTick * fraction, periodic: true, logId));

    public IReadOnlyList<PartyMember> AreaMembers(SimulationContext ctx, double members, int? logId = null) =>
        ctx.Outcomes.SelectMembers(logId ?? HealLogId, ctx.Party, members, ctx);

    public IReadOnlyList<PartyMember> HealArea(SimulationContext ctx, double coefficient, double members, int? logId = null)
    {
        var healed = AreaMembers(ctx, members, logId);
        for (var i = 0; i < healed.Count; i++) Heal(ctx, healed[i], coefficient, logId: logId);
        return healed;
    }

    public virtual double DealAoeDamage(SimulationContext ctx, IEnumerable<EnemyTarget> targets, double damageMultiplier = 1.0, bool canCrit = true, TallyName? overrideName = null, int? overrideId = null, bool? forcedCrit = null,
        double extraCritChance = 0.0)
    {
        var targetList = ctx.Outcomes.SelectTargets(overrideId ?? DamageLogId, targets as IReadOnlyList<EnemyTarget> ?? targets.ToList(), ctx);
        if (targetList.Count == 0) return 0.0;

        var falloffMultiplier = 1.0;
        if (AoeTargetThreshold > 0.0 && targetList.Count > AoeTargetThreshold)
        {
            falloffMultiplier = Math.Sqrt(AoeTargetThreshold / targetList.Count);
        }

        var total = 0.0;
        for (var i = 0; i < targetList.Count; i++)
        {
            total += DealDamage(ctx, targetList[i], damageMultiplier * falloffMultiplier, canCrit, overrideName, overrideId, forcedCrit, extraCritChance: extraCritChance);
        }
        return total;
    }
}
