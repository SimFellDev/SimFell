using FellowshipSim.Core.Heroes.Xavian.Abilities;
using FellowshipSim.Core.Heroes.Xavian.Talents;

namespace FellowshipSim.Core.Heroes.Xavian;

/// <summary>
/// Xavian, the Light of Azamir. His abilities spend Mana. Mana regenerates. Sun Strike, Blinding Slash, Omnistrike and
/// Solar Blades grant Swift Reprieval. With Swift Reprieval, Brilliant Flare turns into the instant Brilliant Flash; with
/// Omega Reprieval, into an enhanced Flash. Abilities are in Abilities/, talents in Talents/.
/// </summary>
public sealed partial class Xavian : Hero
{
    /// <summary>
    /// Effect 2662 (Xavian's Spirit of Heroism): ManaRegenRate x3 and ManaRegenTickTime x0.5, so 6 times the Mana every
    /// second.
    /// </summary>
    public const double SpiritOfHeroismManaRegen = 6.0;

    /// <summary>
    /// Effect 2662 "Spirit of Heroism" (GE_Sune_SpiritTriggeredBuff): "Haste is increased by 30%. Mana regeneration is
    /// increased by 600%." Combat logs (16 Xavian players) give Xavian this effect from Decree of the Sun, never effect
    /// 2253, and keep it 38s with Sapphire's Blessing of the Prophet - II (20s and 18s).
    /// </summary>
    public static readonly AuraDef SpiritOfHeroismBuff = AuraDef.Effect("Spirit of Heroism", 2662, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public override AuraDef SpiritOfHeroismAura => SpiritOfHeroismBuff;

    /// <summary>Every fight starts with full Mana: <see cref="HeroMaxMana"/> and <see cref="HeroMana"/>.</summary>
    public static readonly ResourceDef Mana = new("Mana", Max: HeroMaxMana, Initial: HeroMana);

    /// <summary>
    /// Effect 2663: "Your Brilliant Flare turns into Brilliant Flash, causing it to be instant cast, have no Mana cost ...
    /// Brilliant Flash requires and consumes 1 stack of Swift Reprieval." Combat logs show it as an aura with stacks. Its
    /// most stacks are <see cref="HeroMaxResources"/>. Combat logs (XyGpcHjNaAzgk7mW fight 20, gd6ByNrf81jc9aWw fight 3): 117
    /// gains to 3 stacks, none past it.
    /// </summary>
    public static readonly AuraDef SwiftReprieval = AuraDef.Effect("Swift Reprieval", 2663, maxStacks: HeroMaxResources);

    /// <summary>Xavian's talent tree, as in game (game data talent-slot records, hero Xavian).</summary>
    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        //              row cost  a                               b                          c
        TalentSlot.InRow(1, 2,    SunsTouch.TalentId,             GrandHalo.TalentId,        SolarBurn.TalentId),
        TalentSlot.InRow(2, 1,    TemperedDescent.TalentId,       LightsOath.TalentId,       RisingSun.TalentId),
        TalentSlot.InRow(3, 2,    ImposingPresence.TalentId,      CelestialFavor.TalentId,   GleamingStrikes.TalentId),
        TalentSlot.InRow(4, 1,    SunsVerdict.TalentId,           MagicWard.TalentId,        HallowedShield.TalentId),
        TalentSlot.InRow(5, 3,    VanguardOfVengeance.TalentId,   Invictus.TalentId,         GoldenHour.TalentId),
        TalentSlot.InRow(6, 1,    ZenithTechnique.TalentId,       HealingHalo.TalentId,      ShiftingSpectrum.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    /// <summary>
    /// The Dragon's absorb on Xavian: row <c>Perk.MaxHealthBasedAbsorb.DPS.MaxHealthPercentage</c>, which Xavian's row
    /// (<c>CharacterID.Hero.Sune</c>) of <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c>'s "Hero To Data Map" names.
    /// </summary>
    public const double DragonMaxHealthShare = 0.10;

    /// <summary>
    /// Xavian's row of the protective enchants' "Hero To Data Map" (<c>GA_Perk_Passive_DamageToHeal</c>,
    /// <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c>): the tag <c>CustomAssetTags.Sune.DroppedPulseAoe.Ability</c>, which Shining Halo
    /// alone has (<c>GA_Sune_DroppedPulseAoe</c> AbilityTags), so both trigger on its commit.
    /// </summary>
    public override PerkHeroRow PerkRow { get; } = new(ShiningHalo.AbilityId, DragonMaxHealthShare);

    public override MainStat MainStat => HeroMainStat;

    public double ManaHeld => ResourceAmount(Mana);

    /// <summary>Swift Reprieval stacks held.</summary>
    public int SwiftReprievals(SimTime now) => Auras.GetStacks(SwiftReprieval, now);

    /// <summary>
    /// An Offensive Ability resolved (Golden Hour's trigger): Sun Strike, Blinding Slash, Solar Blades, Omnistrike,
    /// Brilliant Flash on an enemy, Shining Halo and Ruptured Dawn.
    /// </summary>
    public event Action<SimulationContext, Ability>? OffensiveAbilityUsed;

    internal void RaiseOffensiveAbilityUsed(SimulationContext ctx, Ability ability) => OffensiveAbilityUsed?.Invoke(ctx, ability);

    /// <summary>
    /// Xavian parried an enemy's hit in a sim (<see cref="Hero.OnDamageTaken"/> with the outcome
    /// <see cref="IncomingHitOutcome.Parry"/>): the sim-side trigger of his Parry procs, with the enemy. A replay fires those
    /// procs at the log's proofs (<see cref="Hero.AddDefensiveProc"/>), so this is not raised there (<see cref="Hero.FollowsLog"/>).
    /// </summary>
    public event Action<SimulationContext, EnemyTarget>? Parried;

    public override void Initialize()
    {
        AddResource(Mana);
        SpiritRefundResource = Mana;
        ClassDamageTuning = HeroBalancingDamageAura;
        ClassHealTuning = HeroBalancingHealAura;
        Stats.BaseHealth = HeroBaseHealth;
        Stats.StaminaToMaxHealth = HeroStaminaToMaxHealthMultiplier;

        Abilities.Add(new Attack(this));
        Abilities.Add(new SunStrike(this));
        Abilities.Add(new BlindingSlash(this));
        Abilities.Add(SolarBlades = new SolarBlades(this));
        Abilities.Add(new Omnistrike(this));
        Abilities.Add(new BrilliantFlare(this));
        Abilities.Add(BrilliantFlash = new BrilliantFlash(this));
        Abilities.Add(new OmegaReprieval(this));
        Abilities.Add(ShiningHalo = new ShiningHalo(this));
        Abilities.Add(SolarShield = new SolarShield(this));
        Abilities.Add(AuraOfSolace = new AuraOfSolace(this));
        Abilities.Add(new SkyCrash(this));
        Abilities.Add(new RupturedDawn(this));
        Abilities.Add(new DecreeOfTheSun(this));
        Abilities.Add(new Taunt(this));
        Abilities.Add(new Interrupt(this));
        AddDefensiveProc(SolarisProcKey, DealSolaris);
        AddLoggedPulse(AuraOfSolace.PulseProcKey, (ctx, _) => AuraOfSolace.Pulse(ctx));
        OnIncomingHit += (hit, ctx) => FollowEnemyAuras(hit.Enemy, ctx);
        OnDamageTaken += (taken, hit, ctx) =>
        {
            if (taken.Outcome != IncomingHitOutcome.Parry) return;
            // GA_Sune_Passive_Mechanics offsets 4999 to 5274: each Parry takes one Blinded stack off the attacker.
            if (hit.Enemy.Auras.GetStacks(BlindingSlash.Blinded, ctx.CurrentTime) > 0) hit.Enemy.Auras.ConsumeStack(BlindingSlash.Blinded, ctx.CurrentTime);
            if (!FollowsLog) Parried?.Invoke(ctx, hit.Enemy);
        };
        OnHealingDone += (done, _, member, ctx) =>
        {
            if (!FollowsLog && member.IsHero && done.Overheal > 0) Solaris.Strike(ctx, done.Overheal);
        };
        Solaris = new SolarisDamage(this);
        EnemyAuraDependencies.Add((BlindingSlash.Blinded, BlindedParry));
    }

    /// <summary>
    /// <c>GE_Sune_AutoAttackParryDebuff_SelfBuff</c>: each Blinded stack on the attacker (<c>CRActorDependencyComponent</c> of
    /// effect 2555) gives Xavian Parry chance + this against its hits, at most 2 stacks (row
    /// <c>Sune.AutoAttackParryDebuff.ParryChanceIncrease</c>, Additive). Tooltip of ability 1858: "causing their Auto Attacks to
    /// have an additional +20% chance to be Parried by you". Combat logs (1cAfr4DvZKzMqV76 fight 10, qrdKLXWa4yR81gHk fight 2,
    /// d1LvbCpBWXRM8Hcm fight 14, b649dhNptyW132Tm fight 5, YC861NTRgLbmw4Qa fight 31; <c>wp14-xavian/scripts/parry.cs</c>): an
    /// attacker with 2 stacks before its hit is parried 60% of the time (2,450 of 4,050), and a parry logs the stack's removal
    /// before the hit, so the attackers with 1 and 0 stacks are parried 1,821 times against 1,733 at 0.40 and 0.20.
    /// </summary>
    public const double BlindedParryChance = 0.20;

    /// <summary>Blinded's Parry chance on Xavian; the log has no event of it.</summary>
    public static readonly AuraDef BlindedParry = AuraDef.Internal("Blinded: Parry", 0, BlindingSlash.BlindedMaxStacks,
        StatModifier.Add(StatType.ParryChance, BlindedParryChance));

    /// <summary>
    /// Debuffs on enemies, each with the aura on Xavian that its <c>CRActorDependencyComponent</c> gives him against that
    /// enemy: as each enemy hit on him begins (<see cref="Hero.OnIncomingHit"/>), the aura has the attacker's stacks of the
    /// debuff, at most the aura's most.
    /// </summary>
    public List<(AuraDef Debuff, AuraDef Self)> EnemyAuraDependencies { get; } = new();

    private void FollowEnemyAuras(EnemyTarget attacker, SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        foreach (var (debuff, self) in EnemyAuraDependencies)
        {
            int stacks = Math.Min(attacker.Auras.GetStacks(debuff, now), self.MaxStacks);
            if (stacks == Auras.GetStacks(self, now)) continue;
            if (stacks == 0) Auras.Remove(self, now);
            else Auras.Apply(self, now, setStacks: stacks);
        }
    }

    /// <summary>Solaris in a sim: the overhealing of Xavian's heals on himself turned into damage.</summary>
    public SolarisDamage Solaris { get; private set; } = null!;

    /// <summary>
    /// Solaris (<c>GA_Sune_Passive_Mechanics</c>, offsets 89 to 250 and 1353): a heal of Xavian's on himself with overhealing
    /// deals <see cref="SolarisOverhealShare"/> of the overhealing to each enemy within a cylinder of radius 1000 around him,
    /// 0.5 s later, losing damage as sqrt(5/N) beyond <see cref="SolarisTargetThreshold"/> enemies. A replay deals it at the log's
    /// hits (<see cref="SolarisProcKey"/>). Combat logs (16 Xavian players, 74,327 hits): never a crit.
    /// </summary>
    public sealed class SolarisDamage(Xavian owner) : Ability(owner, SolarisLogId, "Solaris")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }

        public void Strike(SimulationContext ctx, double overheal)
        {
            double amount = overheal * SolarisOverhealShare;
            ctx.Schedule(SimTime.FromSeconds(SolarisDelaySeconds), c =>
            {
                if (c.ActiveEnemies.Count == 0) return;
                var struck = c.Outcomes.SelectTargets(SolarisLogId, c.ActiveEnemies, c);
                double falloff = struck.Count > SolarisTargetThreshold ? Math.Sqrt(SolarisTargetThreshold / (double)struck.Count) : 1.0;
                // Preset EnemyMagicalArea: the target's incoming multipliers (IncomingMultipliers), no crit.
                for (int i = 0; i < struck.Count; i++)
                    c.ApplyDamage(Owner, struck[i], amount * falloff * Owner.DamageMultiplierAgainst(struck[i], c.CurrentTime), SolarisLogId, Name,
                        canCrit: false, 0.0, 1.0, forcedCrit: false);
            }, Name);
        }
    }

    /// <summary>Solaris's share of the overhealing: <c>SetByCaller.Damage</c> = overheal × 0.05 (<c>GA_Sune_Passive_Mechanics</c>).</summary>
    public const double SolarisOverhealShare = 0.05;

    /// <summary>Solaris's delay: applied 0.5 s after the heal (<c>GA_Sune_Passive_Mechanics</c> offset 1353; NOTES.md).</summary>
    public const double SolarisDelaySeconds = 0.5;

    /// <summary>Solaris's target falloff threshold (<c>GA_Sune_Passive_Mechanics</c>).</summary>
    public const int SolarisTargetThreshold = 5;

    /// <summary>
    /// Solaris (ability 1850, effect 2553; GE_Sune_OverhealToAoeDamage): Xavian's overhealing turned into damage on nearby
    /// enemies. Overhealing triggers it, so it is a defensive proc: a replay deals it at the log's hits, with the log's
    /// amounts (exact replay the matched log hit, free dice the nearest log hit within 0.1s). Combat logs (16 Xavian players, 74,327 hits): never a crit.
    /// </summary>
    public const int SolarisEffectId = 2553;
    public const string SolarisProcKey = "solaris";
    public static int SolarisLogId => LogIds.Effect(SolarisEffectId);

    private void DealSolaris(SimulationContext ctx, EnemyTarget? _)
    {
        foreach (var enemy in ctx.Outcomes.SelectTargets(SolarisLogId, ctx.ActiveEnemies, ctx))
        {
            DealDefensiveProcHit(ctx, enemy, SolarisLogId, "Solaris");
        }
    }

    public SolarBlades SolarBlades { get; private set; } = null!;
    public BrilliantFlash BrilliantFlash { get; private set; } = null!;
    public ShiningHalo ShiningHalo { get; private set; } = null!;
    public SolarShield SolarShield { get; private set; } = null!;
    public AuraOfSolace AuraOfSolace { get; private set; } = null!;

    /// <summary>Grants one Swift Reprieval stack.</summary>
    public void GrantSwiftReprieval(SimulationContext ctx) => Auras.Apply(SwiftReprieval, ctx.CurrentTime);

    /// <summary>Adds Mana (from <paramref name="target"/>, if a hit on it earned it).</summary>
    public void GainMana(double amount, SimulationContext ctx, EnemyTarget? target = null) => GainResource(Mana, amount, ctx, target);

    /// <summary>Spends Mana (a Spirit Refund may give it back).</summary>
    public void SpendMana(double amount, SimulationContext ctx) => SpendResource(Mana, amount, ctx);

    /// <summary>Takes Mana with no ability cast behind it (Aura of Solace's upkeep), so no Spirit Refund. UNVERIFIED.</summary>
    public void DrainMana(double amount, SimulationContext ctx)
    {
        var state = Resources.Get(Mana);
        state.Current = Math.Max(0.0, state.Current - amount);
        NotifyResourceSpent(Mana, amount, ctx.CurrentTime);
    }

    /// <summary>
    /// "Xavian's Brilliant Flash ability has a chance equal to your Spirit to trigger a Spirit Refund even though it does
    /// not have a Mana cost. When it does, you instantly gain 50 Mana." The roll is the Spirit Refund's own.
    /// </summary>
    public bool RollBrilliantSpirit(SimulationContext ctx) => TriggerSpiritRefund(null, 0.0, ctx);

    /// <summary>
    /// Mana every second: the maximum times <see cref="HeroManaRegenRate"/> each <see cref="HeroManaRegenTickTime"/> in
    /// combat, and times <see cref="HeroOutOfCombatManaRegenRate"/> each <see cref="HeroOutOfCombatManaRegenTickTime"/> out of
    /// combat, raised by Spirit ("Xavian's passive Mana Generation is increased by an amount equal to your Spirit") and by
    /// Spirit of Heroism.
    /// </summary>
    public double ManaPerSecond(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        bool inCombat = ctx.ActiveEnemies.Count > 0;
        double rate = inCombat ? HeroManaRegenRate : HeroOutOfCombatManaRegenRate;
        double tick = inCombat ? HeroManaRegenTickTime : HeroOutOfCombatManaRegenTickTime;
        double perSecond = HeroMaxMana * rate / tick * (1.0 + SpiritPercent(now));
        if (Auras.HasAura(SpiritOfHeroismBuff, now)) perSecond *= SpiritOfHeroismManaRegen;
        return perSecond;
    }

    protected override void OnFightBegins(SimulationContext ctx)
    {
        void Tick(SimulationContext c)
        {
            GainMana(ManaPerSecond(c) * HeroManaRegenTickTime, c);
            c.Schedule(SimTime.FromSeconds(HeroManaRegenTickTime), Tick, "Mana regeneration");
        }
        // One tick period in and out of combat: HeroOutOfCombatManaRegenTickTime is HeroManaRegenTickTime.
        ctx.Schedule(SimTime.FromSeconds(HeroManaRegenTickTime), Tick, "Mana regeneration");
    }

    public override void ResetForIteration()
    {
        ResetCombatState();
        AuraOfSolace.ResetState();
        ShiningHalo.ResetState();
        SolarShield.ResetState();
    }
}
