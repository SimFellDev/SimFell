using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;

namespace FellowshipSim.Core.Heroes.Tariq;

public sealed partial class Tariq : Hero
{
    public static readonly ResourceDef Fury = new("Fury", Max: HeroMaxResources);

    public const double SpiritPointsPerRefund = 1.0;

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    LeftHandPath.TalentId,     RideTheLightning.TalentId, SquareHammer.TalentId),
        TalentSlot.InRow(2, 1,    HighRoad.TalentId,         BloodAndThunder.TalentId,  Bloodline.TalentId),
        TalentSlot.InRow(3, 2,    TheMotherload.TalentId,    MouthForWar.TalentId,      Thunderstruck.TalentId),
        TalentSlot.InRow(4, 1,    Pneuma.TalentId,           Sledgehammer.TalentId,     FarBeyondDriven.TalentId),
        TalentSlot.InRow(5, 3,    KillEmAll.TalentId,        AceOfSpades.TalentId,      Schism.TalentId),
        TalentSlot.InRow(6, 1,    ThemBones.TalentId,        CrackTheSky.TalentId,      KillingInTheName.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public FocusedWrath FocusedWrath { get; private set; } = null!;

    public double LightningCritChance { get; internal set; }

    public double FuryPerSecond { get; internal set; }

    public bool IsCharged(SimTime now) => Auras.HasAura(ThunderCall.Buff, now) || Auras.HasAura(RagingTempest.Buff, now);

    public override void Initialize()
    {
        AddResource(Fury, Tuned.HeroMaxResources);
        SpiritRefundResource = Fury;
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;
        SpiritPointsPerSpiritRefund = Tuned.SpiritPointsPerRefund;

        Abilities.Add(new WildSwing(this));
        Abilities.Add(new FaceBreaker(this));
        Abilities.Add(new HeavyStrike(this));
        Abilities.Add(new SkullCrusher(this));
        Abilities.Add(new HammerStorm(this));
        Abilities.Add(new CullingStrike(this));
        Abilities.Add(new ChainLightning(this));
        Abilities.Add(new LeapSmash(this));
        Abilities.Add(new ThunderCall(this));
        Abilities.Add(FocusedWrath = new FocusedWrath(this));
        Abilities.Add(new RagingTempest(this));
    }

    public void GainFury(double amount, SimulationContext ctx, EnemyTarget? target = null) => GainResource(Fury, amount, ctx, target);

    public void SpendFury(double amount, SimulationContext ctx) => SpendResource(Fury, amount, ctx);

    protected override void OnFightBegins(SimulationContext ctx)
    {
        if (FuryPerSecond <= 0) return;
        var period = SimTime.FromSeconds(Tunings.Of<Bloodline.Tuning>().PassiveResourceGenerationPeriod);
        void Regen(SimulationContext tickContext)
        {
            if (tickContext.ActiveEnemies.Count > 0) GainFury(FuryPerSecond, tickContext);
            tickContext.Schedule(period, Regen, Bloodline.TalentName);
        }
        ctx.Schedule(period, Regen, Bloodline.TalentName);
    }

    public override void ResetForIteration() => ResetCombatState();
}
