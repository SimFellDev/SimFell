using FellowshipSim.Core.Heroes.Xavian.Abilities;
using FellowshipSim.Core.Heroes.Xavian.Talents;

namespace FellowshipSim.Core.Heroes.Xavian;

public sealed partial class Xavian : Hero
{
    public const double SpiritOfHeroismManaRegen = 6.0;

    public static readonly AuraDef SpiritOfHeroismBuff = AuraDef.Effect("Spirit of Heroism", 2662, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public override AuraDef SpiritOfHeroismAura => SpiritOfHeroismBuff;

    public static readonly ResourceDef Mana = new("Mana", Max: HeroMaxMana, Initial: HeroMana);

    public const int SwiftReprievalEffectId = 2663;

    public static readonly AuraDef SwiftReprieval = AuraDef.Tuned(t => AuraDef.Effect("Swift Reprieval", SwiftReprievalEffectId,
        maxStacks: t.Of<Tuning>().HeroMaxResources));

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    SunsTouch.TalentId,             GrandHalo.TalentId,        SolarBurn.TalentId),
        TalentSlot.InRow(2, 1,    TemperedDescent.TalentId,       LightsOath.TalentId,       RisingSun.TalentId),
        TalentSlot.InRow(3, 2,    ImposingPresence.TalentId,      CelestialFavor.TalentId,   GleamingStrikes.TalentId),
        TalentSlot.InRow(4, 1,    SunsVerdict.TalentId,           MagicWard.TalentId,        HallowedShield.TalentId),
        TalentSlot.InRow(5, 3,    VanguardOfVengeance.TalentId,   Invictus.TalentId,         GoldenHour.TalentId),
        TalentSlot.InRow(6, 1,    ZenithTechnique.TalentId,       HealingHalo.TalentId,      ShiftingSpectrum.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public static readonly double DragonMaxHealthShare = 0.10;

    public override PerkHeroRow PerkRow { get; } = new(ShiningHalo.AbilityId, DragonMaxHealthShare);

    public override MainStat MainStat => HeroMainStat;

    public double ManaHeld => ResourceAmount(Mana);

    public int SwiftReprievals(SimTime now) => Auras.GetStacks(SwiftReprieval, now);

    public event Action<SimulationContext, Ability>? OffensiveAbilityUsed;

    internal void RaiseOffensiveAbilityUsed(SimulationContext ctx, Ability ability) => OffensiveAbilityUsed?.Invoke(ctx, ability);

    public event Action<SimulationContext, EnemyTarget>? Parried;

    public override void Initialize()
    {
        AddResource(Mana, Tuned.HeroMaxMana, Tuned.HeroMana);
        SpiritRefundResource = Mana;
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        ClassHealTuning = Tuned.HeroBalancingHealAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;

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
            if (hit.Enemy.Auras.GetStacks(BlindingSlash.Blinded, ctx.CurrentTime) > 0) hit.Enemy.Auras.ConsumeStack(BlindingSlash.Blinded, ctx.CurrentTime);
            if (!FollowsLog) Parried?.Invoke(ctx, hit.Enemy);
        };
        OnHealingDone += (done, _, member, ctx) =>
        {
            if (!FollowsLog && member.IsHero && done is { Overheal: > 0, NotReflectable: false }) Solaris.Strike(ctx, done.Overheal);
        };
        Solaris = new SolarisDamage(this);
        EnemyAuraDependencies.Add(new EnemyAuraDependency(BlindingSlash.Blinded, Tunings.Aura(BlindedParry)));
    }

    public const double BlindedParryChance = 0.20;

    public static readonly AuraDef BlindedParry = AuraDef.Tuned(t => AuraDef.Internal("Blinded: Parry", 0,
        t.Of<BlindingSlash.Tuning>().BlindedMaxStacks, StatModifier.Add(StatType.ParryChance, t.Of<Tuning>().BlindedParryChance)));

    public List<EnemyAuraDependency> EnemyAuraDependencies { get; } = new();

    private void FollowEnemyAuras(EnemyTarget attacker, SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        foreach (var (debuff, self) in EnemyAuraDependencies)
        {
            var stacks = Math.Min(attacker.Auras.GetStacks(debuff, now), self.MaxStacks);
            if (stacks == Auras.GetStacks(self, now)) continue;
            if (stacks == 0) Auras.Remove(self, now);
            else Auras.Apply(self, now, setStacks: stacks);
        }
    }

    public SolarisDamage Solaris { get; private set; } = null!;

    public sealed class SolarisDamage(Xavian owner) : Ability(owner, SolarisLogId, "Solaris")
    {
        private Tuning Tuned => field ??= Owner.Tunings.Of<Tuning>();

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }

        public void Strike(SimulationContext ctx, double overheal)
        {
            var amount = overheal * Tuned.SolarisOverhealShare;
            ctx.Schedule(SimTime.FromSeconds(Tuned.SolarisDelaySeconds), c =>
            {
                if (c.ActiveEnemies.Count == 0) return;
                var struck = c.Outcomes.SelectTargets(SolarisLogId, c.ActiveEnemies, c);
                var falloff = struck.Count > Tuned.SolarisTargetThreshold ? Math.Sqrt(Tuned.SolarisTargetThreshold / (double)struck.Count) : 1.0;
                for (var i = 0; i < struck.Count; i++)
                    c.ApplyDamage(Owner, struck[i], amount * falloff * Owner.DamageMultiplierAgainst(struck[i], c.CurrentTime), SolarisLogId, TallyName,
                        canCrit: false, 0.0, 1.0, forcedCrit: false);
            }, Name);
        }
    }

    public const double SolarisOverhealShare = 0.05;

    public const double SolarisDelaySeconds = 0.5;

    public const int SolarisTargetThreshold = 5;

    public const int SolarisEffectId = 2553;
    public static readonly ProcKey SolarisProcKey = ProcKey.Of("solaris");
    private static readonly TallyName SolarisName = TallyName.Of("Solaris");
    public static int SolarisLogId => LogIds.Effect(SolarisEffectId);

    private void DealSolaris(SimulationContext ctx, EnemyTarget? _)
    {
        foreach (var enemy in ctx.Outcomes.SelectTargets(SolarisLogId, ctx.ActiveEnemies, ctx))
        {
            DealDefensiveProcHit(ctx, enemy, SolarisLogId, SolarisName);
        }
    }

    public SolarBlades SolarBlades { get; private set; } = null!;
    public BrilliantFlash BrilliantFlash { get; private set; } = null!;
    public ShiningHalo ShiningHalo { get; private set; } = null!;
    public SolarShield SolarShield { get; private set; } = null!;
    public AuraOfSolace AuraOfSolace { get; private set; } = null!;

    public void GrantSwiftReprieval(SimulationContext ctx) => Auras.Apply(SwiftReprieval, ctx.CurrentTime);

    public void GainMana(double amount, SimulationContext ctx, EnemyTarget? target = null) => GainResource(Mana, amount, ctx, target);

    public void SpendMana(double amount, SimulationContext ctx) => SpendResource(Mana, amount, ctx);

    public void DrainMana(double amount, SimulationContext ctx)
    {
        var state = Resources.Get(Mana);
        state.Current = Math.Max(0.0, state.Current - amount);
        NotifyResourceSpent(Mana, amount, ctx.CurrentTime);
    }

    public bool RollBrilliantSpirit(SimulationContext ctx) => TriggerSpiritRefund(null, 0.0, ctx);

    public double ManaPerSecond(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var inCombat = ctx.ActiveEnemies.Count > 0;
        var rate = inCombat ? Tuned.HeroManaRegenRate : Tuned.HeroOutOfCombatManaRegenRate;
        var tick = inCombat ? Tuned.HeroManaRegenTickTime : Tuned.HeroOutOfCombatManaRegenTickTime;
        var perSecond = Tuned.HeroMaxMana * rate / tick * (1.0 + SpiritPercent(now));
        if (Auras.HasAura(SpiritOfHeroismBuff, now)) perSecond *= Tuned.SpiritOfHeroismManaRegen;
        return perSecond;
    }

    protected override void OnFightBegins(SimulationContext ctx)
    {
        void Tick(SimulationContext tickContext)
        {
            GainMana(ManaPerSecond(tickContext) * Tuned.HeroManaRegenTickTime, tickContext);
            tickContext.Schedule(SimTime.FromSeconds(Tuned.HeroManaRegenTickTime), Tick, "Mana regeneration");
        }
        ctx.Schedule(SimTime.FromSeconds(Tuned.HeroManaRegenTickTime), Tick, "Mana regeneration");
    }

    public override void ResetForIteration()
    {
        ResetCombatState();
        AuraOfSolace.ResetState();
        ShiningHalo.ResetState();
        SolarShield.ResetState();
    }
}
