using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Talents;

namespace FellowshipSim.Core.Heroes.Meiko;

public sealed partial class Meiko : Hero
{
    public const double GlobalCooldown = 1.0;

    public const double SpiritPointsPerRefund = 2.0;

    public const double ChargeRefundDelaySeconds = 0.2;

    public static readonly ResourceDef ComboPoints = new("Combo Points", Max: HeroMaxResourcesSecond)
    {
        Aliases = ["cp"],
    };

    public const double DragonMaxHealthShare = 0.06;

    public override PerkHeroRow PerkRow => field ??= new(StoneShield.AbilityId, Tuned.DragonMaxHealthShare);

    public const int SpiritArmorEffectId = 2420;

    public const double SpiritArmorSeconds = 12;

    public const double SpiritArmorMultiplier = 1.2;

    public static readonly AuraDef SpiritArmor = AuraDef.Tuned(t => AuraDef.Effect("Spirit Armor", SpiritArmorEffectId,
        t.Of<Tuning>().SpiritArmorSeconds, modifiers: StatModifier.More(StatType.Armor, t.Of<Tuning>().SpiritArmorMultiplier)));

    public static readonly AuraDef KickTechnique = AuraDef.Internal("Kick Technique", 0);

    public static readonly AuraDef FistTechnique = AuraDef.Internal("Fist Technique", 0);

    public static readonly AuraDef PalmTechnique = AuraDef.Internal("Palm Technique", 0);

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    ResonanceOfEarth.TalentId,     StoneGuard.TalentId,           Earthwell.TalentId),
        TalentSlot.InRow(2, 1,    PerfectStorm.TalentId,         WillOfStone.TalentId,          WhippingApex.TalentId),
        TalentSlot.InRow(3, 2,    DebilitatingVortex.TalentId,   GuardiansFluidity.TalentId,    HarshWinds.TalentId),
        TalentSlot.InRow(4, 1,    Slipstream.TalentId,           Earthbourne.TalentId,          HarmonicResidual.TalentId),
        TalentSlot.InRow(5, 3,    WardenOfTheTemple.TalentId,    ShatteringObelisk.TalentId,    ForbiddenTechnique.TalentId),
        TalentSlot.InRow(6, 1,    Peacefield.TalentId,           RumblingStone.TalentId,        ConclusiveStrikes.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public Technique? FirstBuilder { get; private set; }
    public Technique? SecondBuilder { get; private set; }

    public event Action<SimulationContext, MeikoFinisher, EnemyTarget>? Finished;

    public event Action<SimulationContext, AuraDef>? ChargeConsumed;

    public override void Initialize()
    {
        AddResource(ComboPoints, Tuned.HeroMaxResourcesSecond);
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;
        GlobalCooldownSeconds = Tuned.GlobalCooldown;
        GlobalCooldownScalesWithHaste = false;
        SpiritPointsPerSpiritRefund = Tuned.SpiritPointsPerRefund;

        Abilities.Add(new Attack(this));
        Abilities.Add(new WindKick(this));
        Abilities.Add(new EarthFist(this));
        Abilities.Add(new SpiritPalm(this));
        Abilities.Add(new RisingStorm(this));
        Abilities.Add(new LashingStormkick(this));
        Abilities.Add(new PerfectStormStrike(this));
        Abilities.Add(new RisingEarth(this));
        Abilities.Add(new EarthfistBarrage(this));
        Abilities.Add(new DoublePalmStrike(this));
        Abilities.Add(new SpiritedVortex(this));
        Abilities.Add(new StoneShield(this));
        Abilities.Add(new ShatterEarth(this));
        Abilities.Add(new StoneStomp(this));
        Abilities.Add(new Serenity(this));
        Abilities.Add(new TwinSoulsBulwark(this));
        Abilities.Add(new TwinSoulsArmyOfOne(this));
        Abilities.Add(new Gust(this));
        Abilities.Add(new Cyclone(this));
        Abilities.Add(new Stagger(this));
        Abilities.Add(new Taunt(this));
        OnSpiritRefund += (_, _, ctx) => Auras.Apply(SpiritArmor, ctx.CurrentTime);
    }

    public void AddBuilder(Technique technique, SimulationContext ctx)
    {
        if (SecondBuilder != null) FirstBuilder = SecondBuilder;
        if (FirstBuilder == null) FirstBuilder = technique;
        else SecondBuilder = technique;
        SetCombo(ctx.CurrentTime);
    }

    public bool HasCombo(Technique first, Technique second) => FirstBuilder == first && SecondBuilder == second;

    public void ClearCombo(SimulationContext ctx)
    {
        FirstBuilder = null;
        SecondBuilder = null;
        SetCombo(ctx.CurrentTime);
    }

    private void SetCombo(SimTime now)
    {
        Resources.Get(ComboPoints).Current = (FirstBuilder != null ? 1 : 0) + (SecondBuilder != null ? 1 : 0);
        SetTechniqueAura(KickTechnique, Technique.Kick, now);
        SetTechniqueAura(FistTechnique, Technique.Fist, now);
        SetTechniqueAura(PalmTechnique, Technique.Palm, now);
    }

    private void SetTechniqueAura(AuraDef aura, Technique technique, SimTime now)
    {
        var open = FirstBuilder == technique;
        if (open && !Auras.HasAura(aura, now)) Auras.Apply(aura, now);
        else if (!open && Auras.HasAura(aura, now)) Auras.Remove(aura, now);
    }

    internal void RaiseFinished(SimulationContext ctx, MeikoFinisher finisher, EnemyTarget target) => Finished?.Invoke(ctx, finisher, target);

    public bool ConsumeCharge(AuraDef charge, SimulationContext ctx, double refundAfterSeconds = 0.0)
    {
        var now = ctx.CurrentTime;
        if (!Auras.HasAura(charge, now)) return false;
        Auras.ConsumeStack(charge, now);
        ChargeConsumed?.Invoke(ctx, charge);
        if (refundAfterSeconds > 0.0) ctx.Schedule(SimTime.FromSeconds(refundAfterSeconds), c => RefundCharge(charge, c), "Spirit Refund");
        else RefundCharge(charge, ctx);
        return true;
    }

    private void RefundCharge(AuraDef charge, SimulationContext ctx)
    {
        if (!TriggerSpiritRefund(null, 0.0, ctx)) return;
        ctx.Schedule(SimTime.FromSeconds(Tuned.ChargeRefundDelaySeconds), c => Auras.Apply(charge, c.CurrentTime), "Spirit Refund");
    }

    public override void ResetForIteration()
    {
        ResetCombatState();
        FirstBuilder = null;
        SecondBuilder = null;
        GetAbility<TwinSoulsBulwark>()?.Reset();
        GetAbility<StoneShield>()?.Reset();
        GetAbility<LashingStormkick>()?.Reset();
        GetAbility<SpiritedVortex>()?.Reset();
    }
}
