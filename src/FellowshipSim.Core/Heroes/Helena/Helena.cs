using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Helena.Talents;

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

    public override PerkHeroRow PerkRow { get; } = new(ShieldsUp.AbilityId, DragonMaxHealthShare);

    public List<Func<SimulationContext, HelenaAbility, double>> VeteranOfWarMultipliers { get; } = new();

    public double Armor(SimTime now) => Auras.Fold(StatType.Armor, Stats.Armor, now);

    public event Action<SimulationContext, HelenaAbility>? VeteranOfWarApplied;

    public override void Initialize()
    {
        AddResource(Toughness);
        ClassDamageTuning = HeroBalancingDamageAura;
        Stats.BaseHealth = HeroBaseHealth;
        Stats.StaminaToMaxHealth = HeroStaminaToMaxHealthMultiplier;
        SpiritPointsPerSpiritRefund = SpiritPointsPerRefund;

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
        1.0 + SecondWind.Constants.MaxToughnessTotalSecondaryStatModifier * (CritChance(now) + GetHaste(now) + Expertise(now) + SpiritPercent(now));

    public void GainToughness(double strengthShare, SimulationContext ctx) =>
        GainResource(Toughness, strengthShare / ToughnessStatMultiplier(ctx.CurrentTime) * Toughness.Max, ctx);

    internal void VeteranOfWar(SimulationContext ctx, HelenaAbility source)
    {
        if (source.VeteranOfWarReductions.Count == 0) return;
        var now = ctx.CurrentTime;
        var multiplier = VeteranOfWarTooltipMultiplier;
        if (Auras.HasAura(Siegebreaker.Buff, now)) multiplier *= SiegebreakerVeteranOfWarMultiplier;
        foreach (var bonus in VeteranOfWarMultipliers) multiplier *= bonus(ctx, source);
        TriggerSpiritRefund(null, 0.0, ctx);
        foreach (var (target, seconds) in source.VeteranOfWarReductions)
        {
            if (AbilityOfType(target) is { } ability) CooldownOf(ability).Reduce(SimTime.FromSeconds(seconds * multiplier), now);
        }
        VeteranOfWarApplied?.Invoke(ctx, source);
    }

    private Ability? AbilityOfType(Type type) => Abilities.FirstOrDefault(a => a.GetType() == type);

    public static readonly double[] ToughnessTierThresholds =
        [SecondWind.Constants.LowerThresholdLevel1, SecondWind.Constants.LowerThresholdLevel2, SecondWind.Constants.LowerThresholdLevel3, SecondWind.Constants.LowerThresholdLevel4];

    public static readonly double[] ToughnessTierReductions =
        [SecondWind.Constants.PhysicalDamageReductionLevel1, SecondWind.Constants.PhysicalDamageReductionLevel2, SecondWind.Constants.PhysicalDamageReductionLevel3, SecondWind.Constants.PhysicalDamageReductionLevel4];

    public double ToughnessReductionBonus { get; set; }

    public static int ToughnessTier(double share)
    {
        var tier = 0;
        while (tier < ToughnessTierThresholds.Length && share >= ToughnessTierThresholds[tier]) tier++;
        return tier;
    }

    public double ToughnessReduction(int tier) => tier == 0 ? 0.0 : ToughnessTierReductions[tier - 1] + ToughnessReductionBonus;

    public double ToughnessMaximum(SimTime now) => SecondWind.Constants.MaxToughnessStrengthScaler * PrimaryAttribute(now) * ToughnessStatMultiplier(now);

    private readonly AuraDef?[] _toughnessAuras = new AuraDef?[ToughnessTierThresholds.Length + 1];
    private int _toughnessTier;

    public AuraDef ToughnessAura(int tier) => _toughnessAuras[tier] ??= Register(AuraDef.Internal($"Toughness: tier {tier}", 0,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, 1.0 - ToughnessReduction(tier))));

    public const double LingeringConcussionMultiplierPerStack = 0.97;

    public static readonly AuraDef ToughnessLossProtection = AuraDef.Internal($"{ShieldsUp.AbilityName}: Toughness loss protection",
        ShieldsUp.Constants.TemporaryTougnessLossProtectionDurationInSeconds);

    private EnemyTarget? _hitEnemy;
    private ScheduledEvent? _toughnessDecay;
    private PartyMember? _factorMember;

    public event Action<double, SimulationContext>? ToughnessReduced;

    public double LingeringConcussionFactor(EnemyTarget? enemy, SimTime now) =>
        enemy == null ? 1.0 : Math.Pow(LingeringConcussionMultiplierPerStack, enemy.Auras.GetStacks(ShieldSlam.LingeringConcussion, now));

    public bool ToughnessLossProtected(SimTime now) =>
        Auras.HasAura(IronWall.Buff, now) || GetAbility<HoldTheLine>()?.BarrierUp(now) == true || Auras.HasAura(ToughnessLossProtection, now);

    private static double BaseReduction(int tier) => tier == 0 ? 0.0 : ToughnessTierReductions[tier - 1];

    private void BindToughness()
    {
        FightBegun += ctx =>
        {
            _toughnessTier = 0;
            _toughnessDecay = null;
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
            var tier = ToughnessTier(ToughnessShare);
            if (FollowsLog)
            {
                _toughnessTier = tier;
                return;
            }
            _toughnessDecay ??= ctx.Schedule(SimTime.FromSeconds(SecondWind.Constants.ToughnessDecayPeriod), DecayToughness, "Toughness decay");
            if (tier == _toughnessTier && (tier == 0 || Auras.HasAura(ToughnessAura(tier), now))) return;
            for (var t = 1; t < _toughnessAuras.Length; t++)
            {
                if (_toughnessAuras[t] is { } aura && t != tier) Auras.Remove(aura, now);
            }
            if (tier > 0) Auras.Apply(ToughnessAura(tier), now);
            _toughnessTier = tier;
        };
        OnDamageTaken += (taken, _, ctx) =>
        {
            if (taken.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry) return;
            var reduction = BaseReduction(_toughnessTier);
            var damage = taken.Amount + taken.Absorbed;
            if (reduction <= 0 || damage <= 0) return;
            var prevented = damage * reduction / (1.0 - reduction);
            ToughnessReduced?.Invoke(prevented, ctx);
            if (taken.Outcome == IncomingHitOutcome.Block || ToughnessLossProtected(ctx.CurrentTime)) return;
            LoseToughness(prevented, ctx);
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
            state.Current = Math.Max(0.0, state.Current - SecondWind.Constants.ToughnessDecayFactor * Toughness.Max);
        }
        _toughnessDecay = ctx.Schedule(SimTime.FromSeconds(SecondWind.Constants.ToughnessDecayPeriod), DecayToughness, "Toughness decay");
    }

    public override void ResetForIteration() => ResetCombatState();

    public override void FinalizeBuild() => GetTalent<Talents.GleamingShield>()?.SetArmorPerStack(this);
}
