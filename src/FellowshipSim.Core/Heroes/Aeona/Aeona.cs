using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona;

/// <summary>
/// Aeona, the Timeweaver: a healer of Mana and Chrona. Her damage heals the party (Deferred Fate: Relay and Mass Relay), her
/// Aura of Deferred Fate staggers a share of each member's damage taken (<see cref="DeferredFate"/>), and her Chrona
/// spenders cleanse the Stagger. Abilities are in Abilities/, talents in Talents/.
/// </summary>
public sealed partial class Aeona : Hero
{
    /// <summary>Every fight starts with full Mana: <see cref="HeroMaxMana"/> and <see cref="HeroMana"/>.</summary>
    public static readonly ResourceDef Mana = new("Mana", Max: HeroMaxMana, Initial: HeroMana);

    /// <summary>
    /// Chrona, Aeona's second resource: <see cref="HeroMaxResources"/> at most, <see cref="HeroResources"/> at the start (the
    /// hero record's <c>MaxResources</c> and <c>Resources</c>; combat logs: resource type 2, at most 10000 in hundredths).
    /// </summary>
    public static readonly ResourceDef Chrona = new("Chrona", Max: HeroMaxResources, Initial: HeroResources);

    /// <summary>
    /// Effect 2277 "Spirit of Heroism", the healers' (ability 1007's commit trigger with <c>Character.Role.Healer</c>): Haste
    /// +0.3 for 20 s, ManaRegenRate x3 and ManaRegenTickTime x0.5 (<see cref="ManaRegeneration.SpiritOfHeroismMultiplier"/>).
    /// Combat logs (PFtrX9RZJxmv1QfT fight 2): 6 applications of 1002277, one at each Epoch Break.
    /// </summary>
    public static readonly AuraDef SpiritOfHeroismBuff = AuraDef.Effect("Spirit of Heroism", 2277, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public override AuraDef SpiritOfHeroismAura => SpiritOfHeroismBuff;

    /// <summary>
    /// Effect 3261 "Clairvoyance" (ability 1883): 12 s, 3 stacks. "Each time you trigger the Spirit Refund you gain 1 stack of
    /// 'Clairvoyance', causing your next Chrona Spender to have no cost. 'Clairvoyance' stacks up to 3 times." (hero 24's
    /// Spirit text). Combat logs (PFtrX9RZJxmv1QfT fight 2): 39 applications of 1003261, each 0.2 s or less after a Spirit
    /// Refund's Rising Spirit.
    /// </summary>
    public static readonly AuraDef Clairvoyance = AuraDef.Effect("Clairvoyance", 3261, 12, 3);

    /// <summary>
    /// Effect 3154 "Chronomatic Shell": IncomingDamageMultiplier MultiplyCompound 0.9, infinite. Combat logs: every Aeona
    /// player's combatantinfo auras have it with Aeona as the source (the 9 slices of data/fights). UNVERIFIED: the record
    /// that grants it.
    /// </summary>
    public static readonly AuraDef ChronomaticShell = AuraDef.Effect("Chronomatic Shell", 3154,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, 0.9));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => HeroTalentTree;

    public override MainStat MainStat => HeroMainStat;

    /// <summary>Passive Mana regeneration: the hero record's rates (1440 × 0.0005 each 0.1 s, 7.2 a second in combat).</summary>
    public ManaRegeneration ManaRegen { get; }

    /// <summary>The Aura of Deferred Fate's Stagger on every member.</summary>
    public DeferredFate DeferredFate { get; }

    public Aeona()
    {
        ManaRegen = new ManaRegeneration(this, Mana, HeroManaRegenRate, HeroManaRegenTickTime, HeroOutOfCombatManaRegenRate,
            HeroOutOfCombatManaRegenTickTime);
        DeferredFate = new DeferredFate();
        DeferredFate.Staggered += (ctx, member, amount) => RaiseMemberEffect(LogIds.Effect(DeferredFate.AuraEffectId), member, amount, ctx);
        DeferredFate.Ticked += (ctx, member, amount) => RaiseMemberEffect(DeferredFate.StaggerLogId, member, amount, ctx);
    }

    /// <summary>Aura of Deferred Fate's staggered parts (1002739) and the Stagger ticks (1002696).</summary>
    public override IReadOnlyList<int> MemberEffectLogIds { get; } =
        [LogIds.Effect(DeferredFate.AuraEffectId), DeferredFate.StaggerLogId];

    public double ManaHeld => ResourceAmount(Mana);
    public double ChronaHeld => ResourceAmount(Chrona);

    /// <summary>Multipliers on every Chrona gain (Synchronicity).</summary>
    public List<Func<SimTime, double>> ChronaGainMultipliers { get; } = new();

    /// <summary>
    /// Multipliers on every Deferred Fate heal, Relay and Mass Relay (Vestige of Eternity). Combat logs (relay heal over its
    /// damage, every pair of heal and damage event within 10 ms): 1.000 in 3ZFzwxmn4JaYqR12 fight 1, WcTBrQNX46m9axqP fight
    /// 12, zgxBpVKw2m71cDdk fight 5 and n7zxK8harZT2wjDB fight 9; 1.100 with Vestige of Eternity in HgamNcX24tJ3qVQA fight 21
    /// and PFtrX9RZJxmv1QfT fight 2.
    /// </summary>
    public List<Func<SimTime, double>> RelayHealMultipliers { get; } = new();

    /// <summary>
    /// A Chrona spender resolved (Amend Fate, Oblivion, Restore Continuity): Chrona Tap, Uchronia and Converging Timelines
    /// count it.
    /// </summary>
    public event Action<SimulationContext, AeonaAbility>? ChronaSpent;

    internal void RaiseChronaSpent(SimulationContext ctx, AeonaAbility ability) => ChronaSpent?.Invoke(ctx, ability);

    /// <summary>A member's Stagger was cleansed (Echoes of Divinity, Resonant Fate), with the amount cleansed.</summary>
    public event Action<SimulationContext, AeonaAbility, PartyMember, double>? StaggerCleansed;

    internal void RaiseStaggerCleansed(SimulationContext ctx, AeonaAbility ability, PartyMember member, double amount) =>
        StaggerCleansed?.Invoke(ctx, ability, member, amount);

    /// <summary>
    /// Effects that make a Chrona spender free, each true when it covers this cast and spends itself (Clairvoyance,
    /// Uchronia), in the order they were added.
    /// </summary>
    public List<Func<SimulationContext, bool, bool>> FreeChronaSpenders { get; } = new();

    public TimeShard TimeShard { get; private set; } = null!;
    public EchoesOfRuin EchoesOfRuin { get; private set; } = null!;
    public EntropysClaim EntropysClaim { get; private set; } = null!;
    public UnfoldingDoom UnfoldingDoom { get; private set; } = null!;
    public TemporalBarrage TemporalBarrage { get; private set; } = null!;
    public FlashRevision FlashRevision { get; private set; } = null!;
    public AmendFate AmendFate { get; private set; } = null!;
    public RestoreContinuity RestoreContinuity { get; private set; } = null!;
    public Oblivion Oblivion { get; private set; } = null!;
    public FleetingHour FleetingHour { get; private set; } = null!;
    public EpochBreak EpochBreak { get; private set; } = null!;

    public override void Initialize()
    {
        AddResource(Mana);
        AddResource(Chrona);
        SpiritRefundResource = Mana;
        ClassDamageTuning = HeroBalancingDamageAura;
        ClassHealTuning = HeroBalancingHealAura;
        PassiveAuras.Add(ChronomaticShell);

        Abilities.Add(TimeShard = new TimeShard(this));
        Abilities.Add(EchoesOfRuin = new EchoesOfRuin(this));
        Abilities.Add(EntropysClaim = new EntropysClaim(this));
        Abilities.Add(UnfoldingDoom = new UnfoldingDoom(this));
        Abilities.Add(TemporalBarrage = new TemporalBarrage(this));
        Abilities.Add(FlashRevision = new FlashRevision(this));
        Abilities.Add(AmendFate = new AmendFate(this));
        Abilities.Add(RestoreContinuity = new RestoreContinuity(this));
        Abilities.Add(Oblivion = new Oblivion(this));
        Abilities.Add(FleetingHour = new FleetingHour(this));
        Abilities.Add(EpochBreak = new EpochBreak(this));
        Abilities.Add(new TimeSkip(this));
        Abilities.Add(new RevertMagic(this));
        Abilities.Add(new Intercession(this));

        OnSpiritRefund += (_, _, ctx) => Auras.Apply(Clairvoyance, ctx.CurrentTime);
        FreeChronaSpenders.Add((ctx, spend) =>
        {
            var now = ctx.CurrentTime;
            if (Auras.GetStacks(Clairvoyance, now) == 0) return false;
            if (spend) Auras.ConsumeStack(Clairvoyance, now);
            return true;
        });
        ChronaSpent += (ctx, _) => Auras.Apply(ConvergingTimelines.Buff, ctx.CurrentTime);
    }

    /// <summary>True while a cast costs nothing (Epoch Break: "your abilities have no Mana or Chrona costs").</summary>
    public bool CastsAreFree(SimTime now) => Auras.HasAura(EpochBreak.Buff, now);

    /// <summary>
    /// True when the next Chrona spender is free; with <paramref name="spend"/>, the effect that frees it spends itself.
    /// </summary>
    public bool ChronaSpenderIsFree(SimulationContext ctx, bool spend)
    {
        foreach (var free in FreeChronaSpenders)
        {
            if (free(ctx, spend)) return true;
        }
        return false;
    }

    /// <summary>Gains <paramref name="amount"/> Chrona times the gain multipliers.</summary>
    public void GainChrona(SimulationContext ctx, double amount, EnemyTarget? from = null)
    {
        if (amount <= 0) return;
        var now = ctx.CurrentTime;
        foreach (var multiplier in ChronaGainMultipliers) amount *= multiplier(now);
        GainResource(Chrona, amount, ctx, from);
    }

    public void GainMana(SimulationContext ctx, double amount) => GainResource(Mana, amount, ctx);

    /// <summary>The product of <see cref="RelayHealMultipliers"/> now.</summary>
    public double RelayHealMultiplier(SimTime now)
    {
        double multiplier = 1.0;
        foreach (var m in RelayHealMultipliers) multiplier *= m(now);
        return multiplier;
    }

    /// <summary>
    /// Deferred Fate: Relay. "100% of any damage dealt by (the ability) heals an ally within your Aura of Deferred Fate. The
    /// lowest health ally is preferred." A heal of the hit's <paramref name="damage"/> times <see cref="RelayHealMultiplier"/>
    /// under <paramref name="ability"/>'s ID, with no crit and no spread (combat logs: 0 crits among the relay heals of the 9
    /// slices, the ratio 1.000 or 1.100 within 0.001 at the 5th and 95th percentile). In a replay the member is the log's; in a
    /// sim the member with the least health share. UNVERIFIED: "lowest health" as the share.
    /// </summary>
    public void Relay(SimulationContext ctx, Ability ability, double damage)
    {
        if (damage <= 0) return;
        var member = RelayMember(ctx, ability);
        if (member != null) ability.HealAmount(ctx, member, damage * RelayHealMultiplier(ctx.CurrentTime));
    }

    /// <summary>
    /// Deferred Fate: Mass Relay. A heal of <paramref name="share"/> of the hit's <paramref name="damage"/> times
    /// <see cref="RelayHealMultiplier"/> on every living member, under <paramref name="ability"/>'s ID. Combat logs: 4 heals at
    /// each Oblivion hit, 0.500 (0.550 with Vestige of Eternity) of its damage each, in the 6 slices measured.
    /// </summary>
    public void MassRelay(SimulationContext ctx, Ability ability, double damage, double share)
    {
        if (damage <= 0) return;
        double heal = damage * share * RelayHealMultiplier(ctx.CurrentTime);
        var party = ctx.Party;
        for (int i = 0; i < party.Count; i++)
        {
            if (!party[i].Health.IsDead) ability.HealAmount(ctx, party[i], heal);
        }
    }

    private PartyMember? RelayMember(SimulationContext ctx, Ability ability)
    {
        if (FollowsLog && ctx.Outcomes.SelectMembers(ability.Id, ctx.Party, 1, ctx) is [var logged, ..]) return logged;
        return PartyTargets.LeastHealth(ctx);
    }

    protected override void OnFightBegins(SimulationContext ctx)
    {
        ManaRegen.Start(ctx);
        DeferredFate.Begin(ctx);
    }

    /// <summary>
    /// A replay staggers each logged part of Aura of Deferred Fate (1002739) on another member, since the replay deals the
    /// other members no hit; the hero's own hits stagger in the engine.
    /// </summary>
    public override void TakeLoggedMemberAbsorbed(SimulationContext ctx, PartyMember member, int absorbLogId, double amount)
    {
        if (absorbLogId == LogIds.Effect(DeferredFate.AuraEffectId)) DeferredFate.Add(ctx, member, amount);
    }

    public override void ResetForIteration()
    {
        ResetCombatState();
        DeferredFate.Reset();
        FleetingHour.ResetState();
    }
}
