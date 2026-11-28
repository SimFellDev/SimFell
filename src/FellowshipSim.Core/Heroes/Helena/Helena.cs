using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Helena.Talents;

namespace FellowshipSim.Core.Heroes.Helena;

/// <summary>
/// Helena, the Warmaster (hero 22), a Strength tank. Veteran of War: her abilities take time off each other's cooldowns
/// (<see cref="VeteranOfWar"/>). Toughness is her resource: Shield Slam, Shockwave and Shields Up raise it, and a replay
/// takes it from the log. Abilities are in Abilities/ and talents in Talents/.
/// </summary>
public sealed partial class Helena : Hero
{
    /// <summary>
    /// Toughness, as a share of its maximum (0 to 100). Combat logs give it as resource type 3: the amount and the maximum
    /// in hundredths. The maximum follows Strength and the secondary stats ("equal to 770% strength. Every 1% of Critical
    /// Strike, Haste, Expertise, and Spirit you have further increases the final amount by 2%", ability 977).
    /// </summary>
    public static readonly ResourceDef Toughness = new("Toughness", Max: 100);

    /// <summary>
    /// Spirit Points per Spirit Refund: "Each time you trigger the Spirit Refund you gain 1.2 Spirit Points toward your
    /// Spirit Ability charge" (hero 22 spiritAbility, entities.jsonl v26320967).
    /// </summary>
    public const double SpiritPointsPerRefund = 1.2;

    /// <summary>
    /// Veteran of War takes twice the seconds each tooltip names off its targets. Combat logs (18 fights of patch
    /// 0.5.0.0): with the tooltips' seconds the replay finds Shockwave on cooldown at 718 of its logged casts, Shield Throw at
    /// 173 and Shield Slam at 112. With twice them, Shockwave is on cooldown at 3 and Shield Slam at 14. Shield Throw is on
    /// cooldown at one logged cast each in D1fBhVPkwYKXWbpr fight 1, HgamNcX24tJ3qVQA fight 21 and mThk4v1f8WGbBd7Q fight 1,
    /// with 0.12 to 0.38 s left.
    /// </summary>
    public const double VeteranOfWarTooltipMultiplier = 2.0;

    /// <summary>
    /// Veteran of War's reductions while Siegebreaker is up: "the cooldown reduction granted by your Veteran of War is
    /// doubled" (effect 2192).
    /// </summary>
    public const double SiegebreakerVeteranOfWarMultiplier = 2.0;

    /// <summary>
    /// Effect 1350 "Spirit of Heroism": "Haste is increased by 30%", Haste +0.3 for 20s (codex). Combat logs (19 fights): 270
    /// Siegebreaker casts and 240 applications of effect 1350, none of effect 2253.
    /// </summary>
    public const int SiegebreakerHeroismEffectId = 1350;

    public static readonly AuraDef SpiritOfHeroismBuff = AuraDef.Effect("Spirit of Heroism", SiegebreakerHeroismEffectId, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public override AuraDef SpiritOfHeroismAura => SpiritOfHeroismBuff;

    /// <summary>Helena's talent tree, as in game (game data talent-slot records, hero Helena).</summary>
    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        //              row cost  a                            b                            c
        TalentSlot.InRow(1, 2,    TheBestDefense.TalentId,     ShieldMastery.TalentId,      SwordAndBoard.TalentId),
        TalentSlot.InRow(2, 1,    LingeringRush.TalentId,      GuardedVeteran.TalentId,     PunishingStrikes.TalentId),
        TalentSlot.InRow(3, 2,    Aftershock.TalentId,         SharpenedBlade.TalentId,     UnscarredSoul.TalentId),
        TalentSlot.InRow(4, 1,    HighCommand.TalentId,        Defiance.TalentId,           SkullCracker.TalentId),
        TalentSlot.InRow(5, 3,    SecondWind.TalentId,         MartialCommand.TalentId,     GleamingShield.TalentId),
        TalentSlot.InRow(6, 1,    FrontLineDefender.TalentId,  MasterOfWar.TalentId,        GreaterShockwave.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    /// <summary>
    /// The Dragon's absorb on Helena, a share of max health: row <c>Perk.MaxHealthBasedAbsorb.Tanks.MaxHealthPercentage</c> 0.06
    /// of her (<c>CharacterID.Hero.Warmaster</c>) entry of <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c>'s "Hero To Data Map"
    /// (ubergraph offsets 236, 566). Combat logs: every absorb of effect 2854 is 0.0600 of <c>maxHitPoints</c> at its
    /// <c>applybuff</c> in Prvc4XmbdHBaVRKy fight 12 (260) and mThk4v1f8WGbBd7Q fight 1 (343).
    /// </summary>
    public const double DragonMaxHealthShare = 0.06;

    /// <summary>
    /// Her entry of the protective enchants' "Hero To Data Map" (<c>GA_Perk_Passive_DamageToHeal</c> offset 721,
    /// <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c> offset 997): the tag <c>CustomAssetTags.Warmaster.DefenceBuff.Ability</c>,
    /// which Shields Up alone has. Combat logs: each of the 133 gains of The Viper's buff in 5 Helena slices follows a Shields
    /// Up cast (<c>data/research/tank-healer/wp14-helena/viper-dragon.txt</c>).
    /// </summary>
    public override PerkHeroRow PerkRow { get; } = new(ShieldsUp.AbilityId, DragonMaxHealthShare);

    /// <summary>
    /// Multipliers on every Veteran of War reduction of one cast, read as the cast resolves (Punishing Strikes). Siegebreaker
    /// is in <see cref="VeteranOfWar"/> itself.
    /// </summary>
    public List<Func<SimulationContext, HelenaAbility, double>> VeteranOfWarMultipliers { get; } = new();

    /// <summary>Armor now, for damage that reads it: the Armor attribute, its base with the modifiers of Helena's auras.</summary>
    public double Armor(SimTime now) => Auras.Fold(StatType.Armor, Stats.Armor, now);

    /// <summary>A Veteran of War source cast took time off its targets' cooldowns.</summary>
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

    /// <summary>Toughness now, as a share of its maximum (0 to 1).</summary>
    public double ToughnessShare => ResourceAmount(Toughness) / Toughness.Max;

    /// <summary>
    /// The maximum Toughness over 770% of Strength: "Every 1% of Critical Strike, Haste, Expertise, and Spirit you have
    /// further increases the final amount by 2%" (ability 977).
    /// </summary>
    public double ToughnessStatMultiplier(SimTime now) =>
        1.0 + 2.0 * (CritChance(now) + GetHaste(now) + Expertise(now) + SpiritPercent(now));

    /// <summary>
    /// Gains Toughness worth <paramref name="strengthShare"/> of the 770% of Strength the maximum is built on (the game
    /// data's "generates ... shareOfMaximum"): a smaller share of a maximum the secondary stats have raised.
    /// </summary>
    public void GainToughness(double strengthShare, SimulationContext ctx) =>
        GainResource(Toughness, strengthShare / ToughnessStatMultiplier(ctx.CurrentTime) * Toughness.Max, ctx);

    /// <summary>
    /// Veteran of War: <paramref name="source"/>'s cast takes its reductions off its targets' cooldowns, doubled while
    /// Siegebreaker is up, and by <see cref="VeteranOfWarMultipliers"/>. The cast rolls its Spirit Refund.
    /// </summary>
    internal void VeteranOfWar(SimulationContext ctx, HelenaAbility source)
    {
        if (source.VeteranOfWarReductions.Count == 0) return;
        var now = ctx.CurrentTime;
        double multiplier = VeteranOfWarTooltipMultiplier;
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

    // ------------------------------------------------------------------ Toughness's damage reduction

    /// <summary>
    /// The lowest share of the maximum Toughness of each tier, 1 to 4 (tuning <c>LowerThresholdLevel1</c> to <c>4</c> of
    /// ability 960, Toughness).
    /// </summary>
    public static readonly double[] ToughnessTierThresholds =
        [SecondWind.Constants.LowerThresholdLevel1, SecondWind.Constants.LowerThresholdLevel2, SecondWind.Constants.LowerThresholdLevel3, SecondWind.Constants.LowerThresholdLevel4];

    /// <summary>
    /// The damage reduction of each tier, 1 to 4 (tuning <c>PhysicalDamageReductionLevel1</c> to <c>4</c> of ability 960):
    /// 0.05, 0.15, 0.25, 0.35. Combat logs: a hit's Toughness drop over its amount before the absorbs is r / (1 − r) of its
    /// tier's r, 0.0526, 0.1765, 0.3333 and 0.5385, for physical and magic hits alike (19 Helena slices,
    /// <c>data/research/tank-healer/wp14-helena/toughness-drops.txt</c>).
    /// </summary>
    public static readonly double[] ToughnessTierReductions =
        [SecondWind.Constants.PhysicalDamageReductionLevel1, SecondWind.Constants.PhysicalDamageReductionLevel2, SecondWind.Constants.PhysicalDamageReductionLevel3, SecondWind.Constants.PhysicalDamageReductionLevel4];

    /// <summary>Reduction added to each tier's (Front Line Defender).</summary>
    public double ToughnessReductionBonus { get; set; }

    /// <summary>The Toughness tier at <paramref name="share"/> of the maximum (0 to 1): 0 under the first threshold, else 1 to 4.</summary>
    public static int ToughnessTier(double share)
    {
        int tier = 0;
        while (tier < ToughnessTierThresholds.Length && share >= ToughnessTierThresholds[tier]) tier++;
        return tier;
    }

    /// <summary>The damage reduction of <paramref name="tier"/>, with <see cref="ToughnessReductionBonus"/>; 0 at tier 0.</summary>
    public double ToughnessReduction(int tier) => tier == 0 ? 0.0 : ToughnessTierReductions[tier - 1] + ToughnessReductionBonus;

    /// <summary>
    /// The maximum Toughness in damage: 770% of Strength times <see cref="ToughnessStatMultiplier"/> (tuning
    /// <c>MaxToughnessStrengthScaler</c> 7.7 of ability 960). Combat logs give it in hundredths as resource type 3's maximum.
    /// </summary>
    public double ToughnessMaximum(SimTime now) => SecondWind.Constants.MaxToughnessStrengthScaler * PrimaryAttribute(now) * ToughnessStatMultiplier(now);

    private readonly AuraDef?[] _toughnessAuras = new AuraDef?[ToughnessTierThresholds.Length + 1];
    private int _toughnessTier;

    /// <summary>
    /// The aura of Toughness's reduction at <paramref name="tier"/> (1 to 4): damage taken × (1 − reduction), MultiplyCompound
    /// on <see cref="StatType.IncomingDamageMultiplier"/> (effect 1249 <c>GE_Warmaster_Toughness</c>, magnitude
    /// <c>GMMC_Warmaster_Toughness_DamageReduction</c>: 1 − the tier's reduction and Front Line Defender's bonus, of the
    /// current Toughness). The log shows no event of 1249.
    /// </summary>
    public AuraDef ToughnessAura(int tier) => _toughnessAuras[tier] ??= Register(AuraDef.Internal($"Toughness: tier {tier}", 0,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, 1.0 - ToughnessReduction(tier))));

    /// <summary>
    /// Lingering Concussion's damage taken multiplier on Helena a stack of the hitting enemy's debuff: effect 2476,
    /// IncomingDamageMultiplier MultiplyCompound 0.97 (tuning <c>OutgoingDamageScalePerStack</c>), which the debuff's
    /// <c>CRActorDependencyComponent</c> applies. UNVERIFIED: whether it acts on the debuffed enemy's hits alone.
    /// </summary>
    public const double LingeringConcussionMultiplierPerStack = 0.97;

    /// <summary>
    /// The seconds after a Shields Up cast with no Toughness loss: effect 2475 (tuning
    /// <c>TemporaryTougnessLossProtection.DurationInSeconds</c> 1.1 of ability 984) grants
    /// <c>CustomGrantedTags.Warmaster.NoResourceLossSelfBuffActive</c>.
    /// </summary>
    public static readonly AuraDef ToughnessLossProtection = AuraDef.Internal($"{ShieldsUp.AbilityName}: Toughness loss protection",
        ShieldsUp.Constants.TemporaryTougnessLossProtectionDurationInSeconds);

    private EnemyTarget? _hitEnemy;
    private ScheduledEvent? _toughnessDecay;
    private PartyMember? _factorMember;

    /// <summary>
    /// The damage Toughness reduced on a hit on Helena (Second Wind): |the hit's amount before the absorbs| × (1 / (1 − r) − 1),
    /// r the tier's reduction without Front Line Defender's, for every hit that lands, a blocked one among them
    /// (<c>GE_Warmaster_Talent_ToughnessBuff_Stacker</c>).
    /// </summary>
    public event Action<double, SimulationContext>? ToughnessReduced;

    /// <summary>The factor of the enemy's Lingering Concussion stacks on its hit: 0.97 ^ stacks.</summary>
    public double LingeringConcussionFactor(EnemyTarget? enemy, SimTime now) =>
        enemy == null ? 1.0 : Math.Pow(LingeringConcussionMultiplierPerStack, enemy.Auras.GetStacks(ShieldSlam.LingeringConcussion, now));

    /// <summary>
    /// True while Helena loses no Toughness (<c>NoResourceLossSelfBuffActive</c>): under Iron Wall, the Empowered Shield Slam
    /// barrier, or the 1.1 s after Shields Up (<see cref="ToughnessLossProtection"/>).
    /// </summary>
    public bool ToughnessLossProtected(SimTime now) =>
        Auras.HasAura(IronWall.Buff, now) || GetAbility<HoldTheLine>()?.BarrierUp(now) == true || Auras.HasAura(ToughnessLossProtection, now);

    /// <summary>The tier reduction without Front Line Defender's bonus, which the cost and Second Wind read.</summary>
    private static double BaseReduction(int tier) => tier == 0 ? 0.0 : ToughnessTierReductions[tier - 1];

    /// <summary>
    /// Before each hit on Helena, the aura of the tier of her Toughness then. After it, the Toughness the reduction cost
    /// (<c>GA_Warmaster_ToughnessMonitor.ReduceToughness</c>): the hit's amount before the absorbs × r / (1 − r), r the tier's
    /// reduction without Front Line Defender's. A blocked hit costs none, and none while <see cref="ToughnessLossProtected"/>.
    /// The cost is a share of <see cref="ToughnessMaximum"/>. From the first hit of a fight Toughness decays by 1% of its
    /// maximum each 10 s (tuning <c>ToughnessDecayFactor</c>, <c>ToughnessDecayPeriod</c>), outside the protection. A replay
    /// (<see cref="Hero.FollowsLog"/>) takes Toughness from the log before each cast, has no decay, and has the tier's
    /// reduction as a factor of Helena's member (<see cref="PartyMember.IncomingDamageFactors"/>) in place of the aura, so a
    /// replayed hit changes no aura of hers. The hitting enemy's Lingering Concussion is a factor of her member in both.
    /// </summary>
    private void BindToughness()
    {
        FightBegun += ctx =>
        {
            _toughnessTier = 0;
            _toughnessDecay = null;
            // A context of several fights keeps its member: one factor for it.
            if (ReferenceEquals(_factorMember, ctx.HeroMember)) return;
            _factorMember = ctx.HeroMember;
            ctx.HeroMember.IncomingDamageFactors += (_, c) =>
            {
                double factor = LingeringConcussionFactor(_hitEnemy, c.CurrentTime);
                return FollowsLog ? factor * (1.0 - ToughnessReduction(_toughnessTier)) : factor;
            };
        };
        OnIncomingHit += (hit, ctx) =>
        {
            _hitEnemy = hit.Enemy;
            var now = ctx.CurrentTime;
            int tier = ToughnessTier(ToughnessShare);
            if (FollowsLog)
            {
                _toughnessTier = tier;
                return;
            }
            _toughnessDecay ??= ctx.Schedule(SimTime.FromSeconds(SecondWind.Constants.ToughnessDecayPeriod), DecayToughness, "Toughness decay");
            if (tier == _toughnessTier && (tier == 0 || Auras.HasAura(ToughnessAura(tier), now))) return;
            for (int t = 1; t < _toughnessAuras.Length; t++)
            {
                if (_toughnessAuras[t] is { } aura && t != tier) Auras.Remove(aura, now);
            }
            if (tier > 0) Auras.Apply(ToughnessAura(tier), now);
            _toughnessTier = tier;
        };
        OnDamageTaken += (taken, _, ctx) =>
        {
            if (taken.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry) return;
            double r = BaseReduction(_toughnessTier);
            double damage = taken.Amount + taken.Absorbed;
            if (r <= 0 || damage <= 0) return;
            double prevented = damage * r / (1.0 - r);
            ToughnessReduced?.Invoke(prevented, ctx);
            if (taken.Outcome == IncomingHitOutcome.Block || ToughnessLossProtected(ctx.CurrentTime)) return;
            LoseToughness(prevented, ctx);
        };
    }

    /// <summary>Takes <paramref name="damage"/> of Toughness (a share of <see cref="ToughnessMaximum"/>) off Helena's Toughness.</summary>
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

    /// <summary>Gleaming Shield's Armor a stack, from the whole build's Armor base and gems.</summary>
    public override void FinalizeBuild() => GetTalent<Talents.GleamingShield>()?.SetArmorPerStack(this);
}
