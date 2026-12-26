using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Helena.Talents;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Helena;

public sealed partial class Helena : Hero
{
    public static readonly ResourceDef Toughness = new("Toughness", Max: 100);

    public const double SpiritPointsPerRefund = 1.2;

    public const double VeteranOfWarTooltipMultiplier = 2.0;

    public const double SiegebreakerVeteranOfWarMultiplier = 2.0;

    public const int SiegebreakerHeroismEffectId = 1350;

    public static readonly AuraDef SpiritOfHeroismBuff = AuraDef.Effect("Spirit of Heroism", SiegebreakerHeroismEffectId, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public override AuraDef SpiritOfHeroismAura => SpiritOfHeroismBuff;

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    TheBestDefense.TalentId,     ShieldMastery.TalentId,      SwordAndBoard.TalentId),
        TalentSlot.InRow(2, 1,    LingeringRush.TalentId,      GuardedVeteran.TalentId,     PunishingStrikes.TalentId),
        TalentSlot.InRow(3, 2,    Aftershock.TalentId,         SharpenedBlade.TalentId,     UnscarredSoul.TalentId),
        TalentSlot.InRow(4, 1,    HighCommand.TalentId,        Defiance.TalentId,           SkullCracker.TalentId),
        TalentSlot.InRow(5, 3,    SecondWind.TalentId,         MartialCommand.TalentId,     GleamingShield.TalentId),
        TalentSlot.InRow(6, 1,    FrontLineDefender.TalentId,  MasterOfWar.TalentId,        GreaterShockwave.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public const double DragonMaxHealthShare = 0.06;

    public override PerkHeroRow PerkRow => field ??= new(ShieldsUp.AbilityId, Tuned.DragonMaxHealthShare);

    public List<Func<SimulationContext, HelenaAbility, double>> VeteranOfWarMultipliers { get; } = new();

    public double Armor(SimTime now) => Auras.Fold(StatType.Armor, Stats.Armor, now);

    public event Action<SimulationContext, HelenaAbility>? VeteranOfWarApplied;

    public override void Initialize()
    {
        Tunings.NoteRecord(typeof(SecondWind));
        AddResource(Toughness);
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;
        SpiritPointsPerSpiritRefund = Tuned.SpiritPointsPerRefund;

        Abilities.Add(new Attack(this));
        Abilities.Add(new ShieldSlam(this));
        Abilities.Add(new Shockwave(this));
        Abilities.Add(new ShieldThrow(this));
        Abilities.Add(new PowerStrike(this));
        Abilities.Add(new MeasuredStrike(this));
        Abilities.Add(new SweepingStrike(this));
        Abilities.Add(new SweepingStrikeBleed(this));
        Abilities.Add(new HoldTheLine(this));
        Abilities.Add(new ShieldsUp(this));
        Abilities.Add(new Charge(this));
        Abilities.Add(new Bash(this));
        Abilities.Add(new Taunt(this));
        Abilities.Add(new IronWall(this));
        Abilities.Add(new GrandMelee(this));
        Abilities.Add(new Siegebreaker(this));
        BindToughness();
    }

    public double ToughnessShare => ResourceAmount(Toughness) / Toughness.Max;

    public double ToughnessStatMultiplier(SimTime now) =>
        1.0 + ToughnessTuning.MaxToughnessTotalSecondaryStatModifier * (CritChance(now) + GetHaste(now) + Expertise(now) + SpiritPercent(now));

    public void GainToughness(double maximumShare, SimulationContext ctx) => GainResource(Toughness, maximumShare * Toughness.Max, ctx);

    internal void VeteranOfWar(SimulationContext ctx, HelenaAbility source)
    {
        if (source.VeteranOfWarReductions.Count == 0) return;
        var now = ctx.CurrentTime;
        var multiplier = Tuned.VeteranOfWarTooltipMultiplier;
        if (Auras.HasAura(Siegebreaker.Buff, now)) multiplier *= Tuned.SiegebreakerVeteranOfWarMultiplier;
        foreach (var bonus in VeteranOfWarMultipliers) multiplier *= bonus(ctx, source);
        TriggerSpiritRefund(null, 0.0, ctx);
        foreach (var (target, seconds) in source.VeteranOfWarReductions)
        {
            if (AbilityOfType(target) is { } ability) CooldownOf(ability).Reduce(SimTime.FromSeconds(seconds * multiplier), now);
        }
        VeteranOfWarApplied?.Invoke(ctx, source);
    }

    private Ability? AbilityOfType(Type type) => Abilities.FirstOrDefault(a => a.GetType() == type);

    private static readonly ToughnessTiers CompiledTiers = new(Tunings.Default);

    public static double[] ToughnessTierReductions => CompiledTiers.Reductions;

    private ToughnessTiers Tiers => field ??= new ToughnessTiers(Tunings);

    private SecondWind.Tuning ToughnessTuning => field ??= Tunings.Of<SecondWind.Tuning>();

    public double ToughnessReductionBonus { get; set; }

    public static int ToughnessTier(double share) => CompiledTiers.TierAt(share);

    public double ToughnessReduction(int tier) => tier == 0 ? 0.0 : Tiers.ReductionOf(tier) + ToughnessReductionBonus;

    public double ToughnessMaximum(SimTime now) => ToughnessTuning.MaxToughnessStrengthScaler * PrimaryAttribute(now) * ToughnessStatMultiplier(now);

    private readonly AuraDef?[] _toughnessAuras = new AuraDef?[CompiledTiers.Reductions.Length + 1];
    private int _toughnessTier;

    public AuraDef ToughnessAura(int tier) => _toughnessAuras[tier] ??= Register(AuraDef.Internal($"Toughness: tier {tier}", 0,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, 1.0 - ToughnessReduction(tier))));

    public const double LingeringConcussionMultiplierPerStack = 0.97;

    public static readonly AuraDef ToughnessLossProtection = AuraDef.Tuned(t => AuraDef.Internal($"{ShieldsUp.AbilityName}: Toughness loss protection",
        t.Of<ShieldsUp.Tuning>().TemporaryTougnessLossProtectionDurationInSeconds));

    private EnemyTarget? _hitEnemy;
    private ScheduledEvent? _toughnessDecay;
    private PartyMember? _factorMember;

    public event Action<double, SimulationContext>? ToughnessReduced;

    public event Action<double, SimulationContext>? HealthLossMitigated;

    private readonly List<LingeringConcussionLeak> _concussionLeaks = new();

    public double LingeringConcussionFactor(EnemyTarget? enemy, SimTime now)
    {
        _concussionLeaks.RemoveAll(l => l.Enemy.Auras.Get(ShieldSlam.LingeringConcussion, now)?.GainedAt != l.GainedAt);
        var stacks = enemy == null ? 0 : enemy.Auras.GetStacks(ShieldSlam.LingeringConcussion, now);
        foreach (var leak in _concussionLeaks) stacks += leak.Stacks;
        return Math.Pow(Tuned.LingeringConcussionMultiplierPerStack, stacks);
    }

    private void TrackConcussionLeaks(DamageTaken taken, EnemyTarget enemy, SimTime now)
    {
        var stacks = enemy.Auras.GetStacks(ShieldSlam.LingeringConcussion, now);
        if (stacks == 0) return;
        if (taken.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry) _concussionLeaks.Add(new LingeringConcussionLeak(enemy, stacks, enemy.Auras.Get(ShieldSlam.LingeringConcussion, now)!.GainedAt));
        else _concussionLeaks.Clear();
    }

    public bool ToughnessLossProtected(SimTime now) =>
        Auras.HasAura(IronWall.Buff, now) || GetAbility<HoldTheLine>()?.BarrierUp(now) == true || Auras.HasAura(ToughnessLossProtection, now);

    private void BindToughness()
    {
        FightBegun += ctx =>
        {
            _toughnessTier = 0;
            _toughnessDecay = null;
            _concussionLeaks.Clear();
            if (ReferenceEquals(_factorMember, ctx.HeroMember)) return;
            _factorMember = ctx.HeroMember;
            ctx.HeroMember.IncomingDamageFactors += (_, c) =>
            {
                var factor = LingeringConcussionFactor(_hitEnemy, c.CurrentTime);
                return FollowsLog ? factor * (1.0 - ToughnessReduction(_toughnessTier)) : factor;
            };
        };
        OnIncomingHit += (hit, ctx) =>
        {
            _hitEnemy = hit.Enemy;
            var now = ctx.CurrentTime;
            var tier = Tiers.TierAt(ToughnessShare);
            if (FollowsLog)
            {
                _toughnessTier = tier;
                return;
            }
            _toughnessDecay ??= ctx.Schedule(SimTime.FromSeconds(ToughnessTuning.ToughnessDecayPeriod), DecayToughness, "Toughness decay");
            if (tier == _toughnessTier && (tier == 0 || Auras.HasAura(ToughnessAura(tier), now))) return;
            for (var t = 1; t < _toughnessAuras.Length; t++)
            {
                if (_toughnessAuras[t] is { } aura && t != tier) Auras.Remove(aura, now);
            }
            if (tier > 0) Auras.Apply(ToughnessAura(tier), now);
            _toughnessTier = tier;
        };
        OnDied += _ => _concussionLeaks.Clear();
        OnDamageTaken += (taken, hit, ctx) =>
        {
            TrackConcussionLeaks(taken, hit.Enemy, ctx.CurrentTime);
            if (taken.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry) return;
            var reduction = Tiers.ReductionOf(_toughnessTier);
            var damage = taken.Amount + taken.Absorbed;
            if (reduction <= 0 || damage <= 0) return;
            ToughnessReduced?.Invoke(damage * reduction / (1.0 - reduction), ctx);
            if (taken.Outcome == IncomingHitOutcome.Block || ToughnessLossProtected(ctx.CurrentTime)) return;
            var healthChange = damage - taken.HitReduced;
            if (healthChange <= 0) return;
            var mitigated = healthChange * reduction / (1.0 - reduction);
            HealthLossMitigated?.Invoke(mitigated, ctx);
            LoseToughness(mitigated, ctx);
        };
    }

    private void LoseToughness(double damage, SimulationContext ctx)
    {
        var state = Resources.Get(Toughness);
        state.Current = Math.Max(0.0, state.Current - damage / ToughnessMaximum(ctx.CurrentTime) * Toughness.Max);
    }

    private void DecayToughness(SimulationContext ctx)
    {
        if (!ToughnessLossProtected(ctx.CurrentTime))
        {
            var state = Resources.Get(Toughness);
            state.Current = Math.Max(0.0, state.Current - ToughnessTuning.ToughnessDecayFactor * Toughness.Max);
        }
        _toughnessDecay = ctx.Schedule(SimTime.FromSeconds(ToughnessTuning.ToughnessDecayPeriod), DecayToughness, "Toughness decay");
    }

    public override void ResetForIteration() => ResetCombatState();

    public override void FinalizeBuild() => GetTalent<Talents.GleamingShield>()?.SetArmorPerStack(this);
}
