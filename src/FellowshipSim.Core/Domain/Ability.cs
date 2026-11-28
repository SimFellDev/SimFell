namespace FellowshipSim.Core.Domain;

/// <summary>An ability's category in the game (it decides which talents, gear and rules apply to it).</summary>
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

/// <summary>
/// An ability of a hero. Each ability class lists its game values as constants at the top (ID, name, coefficient,
/// cooldown, cast time...) and passes them in its constructor; <see cref="Execute"/> is what it does.
/// </summary>
/// <remarks>Its non-public methods are kept for <see cref="APL.AplVocabulary"/>, which finds the overrides of <see cref="CanCast(SimulationContext)"/>.</remarks>
[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.NonPublicMethods)]
public abstract class Ability
{
    public int Id { get; }
    public string Name { get; }
    public Hero Owner { get; }
    public AbilityCategory Category { get; }
    public double BaseCoefficient { get; protected set; }
    public SimTime CastTime { get; protected set; }
    public SimTime Cooldown { get; protected set; }
    public int MaxCharges { get; protected set; } = 1;
    public bool IgnoresGcd { get; protected set; } = false;

    /// <summary>True for an interrupt: it ends a casting target's cast (<see cref="SimulationContext.Interrupt"/>).</summary>
    public bool Interrupts { get; protected set; }

    /// <summary>
    /// Whether this ability can be cast while the global cooldown runs. Unlike <see cref="IgnoresGcd"/> it still waits for
    /// a cast or channel to end and starts its own global cooldown.
    /// </summary>
    public bool UsableDuringGcd { get; protected set; }

    /// <summary>
    /// The global cooldown this ability starts, before haste, when it differs from the hero's (game data: the ability's
    /// own global cooldown effect, e.g. Tariq's Skull Crusher). Null for the hero's.
    /// </summary>
    public double? GlobalCooldownSeconds { get; protected set; }

    /// <summary>Whether haste shortens the global cooldown this ability starts, when it differs from the hero's. Null for the hero's.</summary>
    public bool? GlobalCooldownScalesWithHaste { get; protected set; }

    /// <summary>The ID combat logs use for this ability's damage (the ability ID unless it deals damage through an effect).</summary>
    public int DamageLogId { get; protected set; }

    /// <summary>Talent and gear multipliers on this ability's damage.</summary>
    public double DamageMultiplier { get; protected set; } = 1.0;

    /// <summary>Extra crit chance on this ability's hits.</summary>
    public double CritChanceBonus { get; set; } = 0.0;

    /// <summary>
    /// Crit chance a hit of this ability reads from the hero's state with its other numbers, as it is released and again
    /// as it lands (a buff the next hit to deal damage uses up, Frostweaver's Wrath).
    /// </summary>
    public List<Func<SimulationContext, double>> HitCritChanceBonuses { get; } = new();

    /// <summary>Multiplier on this ability's crit power (e.g. an "increased Critical Strike power" talent).</summary>
    public double CritPowerMultiplier { get; set; } = 1.0;

    public bool ScalesWithExpertise { get; protected set; } = true;

    /// <summary>The cooldown is divided by (1 + haste) once, when it starts (game data "cooldownTimeRateScalesOff" lists Haste, single charge).</summary>
    public bool CooldownScalesWithHaste { get; protected set; } = false;

    /// <summary>
    /// Charges recharge with "Cooldown Acceleration equal to your Haste": haste adds to the recovery rate while recharging
    /// (game data "cooldownTimeRateScalesOff" lists Haste, on an ability with charges).
    /// </summary>
    public bool ChargesRechargeWithHaste { get; protected set; } = false;

    /// <summary>
    /// The cooldown runs outside the Cooldown Recovery attribute: every weapon ability, and any ability whose cooldown
    /// effect is static (game data "cooldownTimeRateScalesOff" omits CooldownRecovery).
    /// </summary>
    public bool IgnoresCooldownRecovery { get; protected set; }


    /// <summary>Channeled abilities tick for <see cref="ChannelDuration"/> after their cast resolves.</summary>
    public bool IsChanneled { get; protected set; } = false;
    public SimTime ChannelDuration { get; protected set; } = SimTime.Zero;
    /// <summary>Unhasted seconds between channel ticks; haste at channel start shortens it.</summary>
    public double ChannelTickPeriodSeconds { get; protected set; } = 1.0;
    /// <summary>True for a channel with ticks: a channel's <c>ticks</c> in an action list counts them.</summary>
    public bool HasChannelTicks => IsChanneled && ChannelTickPeriodSeconds > 0;
    public bool ChannelTicksOnStart { get; protected set; } = false;
    public bool ChannelPartialFinalTick { get; protected set; } = false;
    /// <summary>The partial final tick comes even when less than a server frame of a period is left (Freezing Torrent).</summary>
    public bool ChannelFinalTickAlways { get; protected set; } = false;
    /// <summary>
    /// A cast can be queued during the channel and fires as it ends, as after a cast time (Hammer Storm); other channels
    /// end with nothing queued, and the player reacts (<see cref="Engine.ReactionDelays"/>).
    /// </summary>
    public bool ChannelQueuesNextCast { get; protected set; } = false;

    /// <summary>Unhasted seconds between ticks of the channel starting now (abilities whose tick rate a buff changes override this).</summary>
    public virtual double ChannelTickPeriodFor(SimulationContext ctx) => ChannelTickPeriodSeconds;

    /// <summary>
    /// Multi-target damage scaling: when a hit lands on more than this many targets, each takes sqrt(T/N) of the damage
    /// (0 = no scaling).
    /// </summary>
    public double AoeTargetThreshold { get; protected set; } = 0.0;

    /// <summary>True when the ability's hits keep the damage they had on release instead of reading stats when they land.</summary>
    public bool SnapshotsDamage { get; protected set; }

    /// <summary>
    /// One of this ability's hits landed (under <see cref="DamageLogId"/>), with its target, damage and whether it crit.
    /// Talents and other abilities that react to this ability's hits subscribe here.
    /// </summary>
    public event DamageDealtHandler? Hit;

    /// <summary>The state <see cref="Hero.CooldownOf"/> last found for this ability, at <see cref="KnownCooldownVersion"/>.</summary>
    internal CooldownState? KnownCooldown;

    /// <summary>The owner's <see cref="Hero.CooldownsVersion"/> when <see cref="KnownCooldown"/> was found.</summary>
    internal int KnownCooldownVersion = -1;

    /// <summary>What talents added to the cast resolving now (<see cref="ResolveCast(SimulationContext, EnemyTarget, object?)"/>); null outside a cast.</summary>
    protected CastBonus? CurrentCast { get; private set; }

    /// <summary>The damage multiplier talents added to the cast resolving now (1 outside a cast).</summary>
    protected double CastDamageMultiplier => CurrentCast?.DamageMultiplier ?? 1.0;

    protected Ability(Hero owner, int id, string name, AbilityCategory category = AbilityCategory.None)
    {
        Owner = owner;
        Id = id;
        DamageLogId = id;
        HealLogId = id;
        Name = name;
        Category = category;
        IgnoresCooldownRecovery = category == AbilityCategory.Weapon;
        owner.SubscribeHits(this);
    }

    internal void RaiseHit(in DamageContext hit) => Hit?.Invoke(in hit);

    /// <summary>
    /// Called once the hero's abilities all exist (before talents and gear bind): an ability that reacts to another
    /// ability (e.g. to its <see cref="Hit"/>) subscribes here.
    /// </summary>
    public virtual void Connect() { }

    /// <summary>
    /// Sets the cooldown and charges. With <paramref name="scalesWithHaste"/> (game data "cooldownTimeRateScalesOff" lists
    /// Haste; for Rime only Cold Snap), a single-charge cooldown is divided by haste when it starts and charges recharge
    /// with haste added to their rate.
    /// Weapon abilities ignore haste.
    /// </summary>
    protected void SetCooldown(double seconds, int charges = 1, bool scalesWithHaste = false)
    {
        Cooldown = SimTime.FromSeconds(seconds);
        MaxCharges = charges;
        bool hasted = seconds > 0 && scalesWithHaste && Category != AbilityCategory.Weapon;
        ChargesRechargeWithHaste = hasted && charges > 1;
        CooldownScalesWithHaste = hasted && charges <= 1;
    }

    /// <summary>Makes the ability a channel of <paramref name="durationSeconds"/>, ticking every <paramref name="tickPeriodSeconds"/> (hasted).</summary>
    protected void SetChannel(double durationSeconds, double tickPeriodSeconds)
    {
        IsChanneled = true;
        ChannelDuration = SimTime.FromSeconds(durationSeconds);
        ChannelTickPeriodSeconds = tickPeriodSeconds;
    }

    public void AddDamageMultiplier(double multiplier) => DamageMultiplier *= multiplier;
    public void ResetDamageMultiplier() => DamageMultiplier = 1.0;

    public bool IsInstant => CastTime == SimTime.Zero;

    /// <summary>
    /// The ability's button is held down for its next press, not tapped (Vigour's Grand Design: "Hold down the ability button
    /// until a cast bar is displayed"). A replay holds a press the log begins with a begincast.
    /// </summary>
    public bool Held { get; set; }

    /// <summary>Haste shortens the cast time (game data castTimeScalesWithHaste).</summary>
    public bool CastTimeScalesWithHaste { get; protected set; } = true;

    public virtual SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (IsInstant) return SimTime.Zero;
        return CastTimeScalesWithHaste ? SimTime.FromSeconds(CastTime.TotalSeconds / (1.0 + Owner.GetHaste(now))) : CastTime;
    }

    /// <summary>True when the game ability <paramref name="abilityId"/> (as combat logs give it) is this ability.</summary>
    public virtual bool IsAbility(int abilityId) => Id == abilityId;

    public bool IsReady(SimTime now) => Owner.IsCooldownReady(Name, now);

    /// <summary>Whether the ability can be cast right now.</summary>
    public bool CanCast(SimulationContext ctx) => CanCast(ctx, explain: false, out _);

    /// <summary>Whether the ability can be cast right now, and the reason when it cannot.</summary>
    public bool CanCast(SimulationContext ctx, out string? reason) => CanCast(ctx, explain: true, out reason);

    /// <summary>
    /// Whether the ability can be cast right now. The default checks charges/cooldown;
    /// abilities with resource costs or other requirements add their own checks.
    /// </summary>
    /// <param name="explain">Build <paramref name="reason"/>. Action lists check every decision and discard the reason.</param>
    protected virtual bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Cooldown > SimTime.Zero && Owner.CooldownOf(this).ChargesAt(ctx.CurrentTime) == 0)
        {
            reason = explain ? $"{Name} on cooldown ({Owner.GetCooldownRemains(Name, ctx.CurrentTime):F2}s remaining)" : null;
            return false;
        }
        reason = null;
        return true;
    }

    /// <summary>The aura a cast of the ability applies, and a cast while it is up ends instead. Null for most abilities.</summary>
    public virtual AuraDef? RecastEnds => null;

    /// <summary>
    /// The earliest time after now at which <see cref="CanCast(SimulationContext)"/> can change with no event before it:
    /// the return of a charge while none is left. The resources and auras the checks read change in events.
    /// </summary>
    public virtual SimTime NextCastChange(SimulationContext ctx) =>
        Cooldown > SimTime.Zero && Owner.Cooldowns.TryGetValue(Name, out var state) && state.ChargesAt(ctx.CurrentTime) == 0
            ? state.NextChargeAt
            : SimTime.Infinite;

    /// <summary>Spends a charge and starts its recharge.</summary>
    public virtual void TriggerCooldown(SimulationContext ctx, double cooldownMultiplier = 1.0)
    {
        if (Cooldown <= SimTime.Zero) return;
        // Cooldown reduction cuts the timer once, at cast; hasted cooldowns are divided by haste at cast too.
        // Cooldown recovery (and haste for charge abilities) then sets how fast it ticks down.
        double seconds = Cooldown.TotalSeconds * cooldownMultiplier * (1.0 - Owner.Stats.CooldownReductionPct);
        if (CooldownScalesWithHaste) seconds /= 1.0 + Owner.GetHaste(ctx.CurrentTime);
        Owner.CooldownOf(this).Spend(ctx.CurrentTime, seconds);
    }

    /// <summary>The ability's effects when its cast resolves (immediately for instants, at cast completion otherwise).</summary>
    public abstract void Execute(SimulationContext ctx, EnemyTarget target);

    /// <summary>
    /// Resolves a cast: talents first add to it (<see cref="Hero.OnCastResolving"/>), then <see cref="Execute"/> runs and
    /// its hits get what they added. The engine resolves every cast this way; a proc that casts an ability for free passes
    /// itself as <paramref name="source"/>.
    /// </summary>
    public void ResolveCast(SimulationContext ctx, EnemyTarget target, object? source = null)
    {
        // As ResolveCast with an effect, without making a delegate for each cast.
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

    /// <summary>Resolves <paramref name="effect"/> as a cast of this ability (a free cast that does less than <see cref="Execute"/>).</summary>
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

    /// <summary>One channel tick. <paramref name="fraction"/> is below 1.0 for a partial final tick.</summary>
    public virtual void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction) { }

    /// <summary>The channel ended, naturally or because it was stopped early (<paramref name="clipped"/>).</summary>
    public virtual void OnChannelEnd(SimulationContext ctx, EnemyTarget target, bool clipped) { }

    /// <summary>
    /// A "targeted, offensive ability" (Hunter's Focus, Ruby Storm): a hero or weapon ability cast on an enemy the player
    /// selects. Not one cast on the ground (Fire Ball), with no target (Detonate, Ice Blitz), Control, an interrupt, a taunt, a
    /// movement ability, an auto-attack, or anything that is not an ability the player casts (procs, damage over time, summons).
    /// Each such ability sets it in its constructor.
    /// </summary>
    public bool TargetedOffensive { get; protected set; }

    /// <summary>Damage of one hit before crit and spread.</summary>
    public virtual double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0)
    {
        var now = ctx.CurrentTime;
        double expertiseAmp = ScalesWithExpertise ? 1.0 + Owner.Expertise(now) : 1.0;
        return BaseCoefficient
               * ScalingStat(now)
               * expertiseAmp
               * DamageScaleFor(ctx)
               * Owner.DamageMultiplierAgainst(target, now)
               * Owner.AbilityDamageMultiplier(this, now)
               * DamageMultiplier
               * damageMultiplier;
    }

    /// <summary>
    /// The stat <see cref="BaseCoefficient"/> multiplies: the hero's main stat, unless an ability scales from another (Ruby
    /// Storm's max health).
    /// </summary>
    protected virtual double ScalingStat(SimTime now) => Owner.PrimaryAttribute(now);

    /// <summary>This ability's crit multiplier at <paramref name="now"/>.</summary>
    public double CritMultiplierAt(SimTime now) => Owner.CritMultiplier(now) * CritPowerMultiplier;

    /// <summary>Outgoing damage multiplier from auras for this ability (abilities excluded from some auras override this).</summary>
    protected virtual double DamageScaleFor(SimulationContext ctx) => Owner.DamageScale(ctx.CurrentTime);

    /// <summary>
    /// The numbers of a hit of this ability from the state now: its damage, crit chance and crit power, with the hit's
    /// <paramref name="damageMultiplier"/> and added <paramref name="critChance"/>.
    /// </summary>
    public SimulationContext.HitNumbers NumbersNow(SimulationContext ctx, EnemyTarget? target, double damageMultiplier, double critChance)
    {
        double hitCrit = 0.0;
        var bonuses = HitCritChanceBonuses;
        for (int i = 0; i < bonuses.Count; i++) hitCrit += bonuses[i](ctx);
        var now = ctx.CurrentTime;
        return new SimulationContext.HitNumbers(
            BaseDamage(ctx, target, damageMultiplier),
            Owner.CritChanceAgainst(target, now) + CritChanceBonus + critChance + hitCrit,
            CritMultiplierAt(now));
    }

    /// <summary>
    /// Deals one hit of this ability with <paramref name="numbers"/> from <see cref="NumbersNow"/> at an earlier moment.
    /// </summary>
    public double DealKeptHit(SimulationContext ctx, EnemyTarget target, SimulationContext.HitNumbers numbers, string name)
    {
        var hit = ctx.RentHit(Owner, target, DamageLogId, name, canCrit: true, forcedCrit: null, onLanded: null, snapshot: true);
        hit.FromAbility(this, 1.0, 0.0, 0.0);
        hit.KeepNumbers(numbers);
        return ctx.ApplyDamage(hit);
    }

    /// <param name="extraCritChance">Crit chance this hit alone gets (e.g. from a buff the cast consumed).</param>
    public virtual double DealDamage(SimulationContext ctx, EnemyTarget target, double damageMultiplier = 1.0, bool canCrit = true, string? overrideName = null, int? overrideId = null, bool? forcedCrit = null,
        Action<SimulationContext, double>? onLanded = null, double extraCritChance = 0.0)
    {
        // Damage, crit chance and crit power are read when the hit lands; what talents added to the cast is kept.
        double castCrit = CurrentCast?.CritChance ?? 0.0;
        double castDamage = CastDamageMultiplier;
        var hit = ctx.RentHit(Owner, target, overrideId ?? DamageLogId, overrideName ?? Name, canCrit, forcedCrit, onLanded, SnapshotsDamage);
        hit.FromAbility(this, damageMultiplier * castDamage, castCrit, extraCritChance);
        return ctx.ApplyDamage(hit);
    }

    // ------------------------------------------------------------------ party targets and heals

    /// <summary>What the ability targets: an enemy unless the ability sets another kind.</summary>
    public AbilityTargetKind TargetKind { get; protected set; } = AbilityTargetKind.Enemy;

    /// <summary>
    /// True for an ability that deals damage to an enemy target or heals an ally target (Twilight Skybolt, Temporal Barrage).
    /// A cast given a party member (<see cref="Hero.CastMember"/>) heals, and so does a cast with no enemy. A replay gives the
    /// member where the log's cast heals.
    /// </summary>
    public bool HealsAnAlly { get; protected set; }

    /// <summary>
    /// The party member of the cast resolving now (<see cref="CastBonus.Member"/>); the hero's member for a cast with none, as
    /// a cast of an ability with a party member target and no member given targets the hero.
    /// </summary>
    protected PartyMember CastTargetMember(SimulationContext ctx) => CurrentCast?.Member ?? ctx.MemberOf(Owner);

    /// <summary>
    /// The spread of a hero's heal: <c>DefaultSpread</c> of the effect calculation preset <c>HeroMagicalDirect</c>
    /// (<c>DT_EffectCalculationPresets</c>), the preset of <c>GE_Sune_CastedSingleTargetHeal_Heal</c>; SpreadRoll in [−0.5, 0.5],
    /// so ±10% (native 0x14510C5D0, <see cref="IncomingRolls.Spread"/>).
    /// </summary>
    public const double HealSpread = 0.2;

    /// <summary>
    /// The heal of <paramref name="coefficient"/> before crit, spread and the member's terms:
    /// coefficient × the hero's main attribute × (1 + Expertise) (for an ability that <see cref="ScalesWithExpertise"/>) ×
    /// HealScale × the hero's BalancingHealAura (<see cref="Hero.ClassHealTuning"/>). Binary: the heal gather 0x1450DB8C0
    /// captures Expertise under the preset's <c>ApplySourceExpertiseMultiplier</c> (0x1450DB9DC), HealScale (0x1450DB969) and
    /// BalancingHealAura (0x1450DBA00), and the formula 0x145107770 multiplies them in.
    /// </summary>
    public double BaseHeal(SimulationContext ctx, double coefficient)
    {
        var now = ctx.CurrentTime;
        double expertise = ScalesWithExpertise ? 1.0 + Owner.Expertise(now) : 1.0;
        return coefficient * Owner.PrimaryAttribute(now) * expertise * Owner.HealScale(now) * Owner.ClassHealTuning;
    }

    /// <summary>
    /// Heals <paramref name="member"/> for <paramref name="coefficient"/> of the hero's main attribute (<see cref="BaseHeal"/>),
    /// with the hero's crit chance and this ability's crit power and the spread <see cref="HealSpread"/>
    /// (<see cref="SimulationContext.ApplyHeal"/>). <paramref name="periodic"/> marks a periodic heal's tick, and
    /// <paramref name="logId"/> is the heal's ID in the logs (<see cref="HealLogId"/> when null).
    /// </summary>
    public HealingDone Heal(SimulationContext ctx, PartyMember member, double coefficient, bool periodic = false, int? logId = null)
    {
        var now = ctx.CurrentTime;
        return ctx.ApplyHeal(Owner, this, member, BaseHeal(ctx, coefficient), canCrit: true, Owner.CritChance(now) + CritChanceBonus,
            CritMultiplierAt(now), HealSpread, periodic, logId ?? HealLogId);
    }

    /// <summary>
    /// The ID the logs give this ability's heals: its own ID unless the ability sets another, such as an effect's
    /// (<see cref="LogIds.Effect"/>). A call with a log ID of its own (a periodic heal beside the cast's direct heal) passes it.
    /// </summary>
    public int HealLogId { get; protected set; }

    /// <summary>
    /// Heals <paramref name="member"/> for <paramref name="share"/> of its max health, times its incoming heal multiplier, with
    /// no crit and no spread (Rejuvenate: "with no spread", relic power record).
    /// </summary>
    public HealingDone HealHealthShare(SimulationContext ctx, PartyMember member, double share, int? logId = null) =>
        ctx.ApplyHeal(Owner, this, member, share * member.Health.Max, canCrit: false, 0.0, 1.0, 0.0, logId: logId ?? HealLogId);

    /// <summary>
    /// Heals <paramref name="member"/> for <paramref name="amount"/> (a heal of a share of damage dealt), times its incoming heal
    /// multiplier, with no crit and no spread. UNVERIFIED: no game data or log in hand gives such a heal's crit or spread.
    /// </summary>
    public HealingDone HealAmount(SimulationContext ctx, PartyMember member, double amount, bool periodic = false, int? logId = null) =>
        ctx.ApplyHeal(Owner, this, member, amount, canCrit: false, 0.0, 1.0, 0.0, periodic, logId ?? HealLogId);

    /// <summary>
    /// A periodic heal of <paramref name="member"/>: a <see cref="PeriodicEffect"/> of <paramref name="durationSeconds"/> whose
    /// ticks come every <paramref name="periodSeconds"/> divided by the hero's Haste (<see cref="PeriodicEffect.BeginHasted"/>),
    /// each a <see cref="Heal"/> of <paramref name="coefficientPerTick"/>, and whose last tick is partial, the fraction of a
    /// period left, as a periodic damage effect's (game data: Dot and Hot effects alike, <c>docs/effect-periods.md</c> of the
    /// extractor). Binary: each tick runs the heal driver 0x1450DE250 again, rolling crit and spread, with the partial tick
    /// factor of an <c>EffectType.Hot</c> effect (0x1450DE527). A tick on a dead member restores nothing.
    /// </summary>
    public PeriodicEffect BeginPeriodicHeal(SimulationContext ctx, PartyMember member, double coefficientPerTick, double durationSeconds,
        double periodSeconds, string? name = null, int? logId = null) =>
        PeriodicEffect.BeginHasted(ctx, Owner, name ?? Name, durationSeconds, periodSeconds, tickOnStart: false, partialFinalTick: true,
            onTick: (c, fraction) => Heal(c, member, coefficientPerTick * fraction, periodic: true, logId));

    /// <summary>
    /// The members an area heal of this ability heals now: <see cref="IOutcomeSource.SelectMembers"/> over the fight's party,
    /// with <paramref name="logId"/> (<see cref="HealLogId"/> when null) as the heal ID and <paramref name="members"/>, the mean
    /// count of members a cast heals in the logs.
    /// </summary>
    public IReadOnlyList<PartyMember> AreaMembers(SimulationContext ctx, double members, int? logId = null) =>
        ctx.Outcomes.SelectMembers(logId ?? HealLogId, ctx.Party, members, ctx);

    /// <summary>
    /// An area heal: a <see cref="Heal"/> of <paramref name="coefficient"/> on each member of <see cref="AreaMembers"/>. Returns
    /// the members healed.
    /// </summary>
    public IReadOnlyList<PartyMember> HealArea(SimulationContext ctx, double coefficient, double members, int? logId = null)
    {
        var healed = AreaMembers(ctx, members, logId);
        for (int i = 0; i < healed.Count; i++) Heal(ctx, healed[i], coefficient, logId: logId);
        return healed;
    }

    public virtual double DealAoeDamage(SimulationContext ctx, IEnumerable<EnemyTarget> targets, double damageMultiplier = 1.0, bool canCrit = true, string? overrideName = null, int? overrideId = null, bool? forcedCrit = null,
        double extraCritChance = 0.0)
    {
        var targetList = ctx.Outcomes.SelectTargets(overrideId ?? DamageLogId, targets as IReadOnlyList<EnemyTarget> ?? targets.ToList(), ctx);
        if (targetList.Count == 0) return 0.0;

        double falloffMultiplier = 1.0;
        if (AoeTargetThreshold > 0.0 && targetList.Count > AoeTargetThreshold)
        {
            falloffMultiplier = Math.Sqrt(AoeTargetThreshold / targetList.Count);
        }

        double total = 0.0;
        // By index: a foreach over the list interface allocates its enumerator.
        for (int i = 0; i < targetList.Count; i++)
        {
            total += DealDamage(ctx, targetList[i], damageMultiplier * falloffMultiplier, canCrit, overrideName, overrideId, forcedCrit, extraCritChance: extraCritChance);
        }
        return total;
    }
}
