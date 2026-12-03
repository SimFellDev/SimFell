using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;

namespace FellowshipSim.Core.Heroes.Gunde;

public sealed partial class Gunde : Hero
{
    public const int FeathersPerSpiritRefund = 5;

    public const double FeatherChancePerRendTick = 0.15;

    public const double FeatherChanceOnDeath = 0.25;

    public const double FeatherPickupSeconds = 0.5;

    public const string FeatherProcKey = "blood_feather";

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    DeathsArc.TalentId,         RavensPrecision.TalentId,    GrimHarvest.TalentId),
        TalentSlot.InRow(2, 1,    SunderedFlesh.TalentId,     CrimsonStrikes.TalentId,     DeepRend.TalentId),
        TalentSlot.InRow(3, 2,    DarkeningHearts.TalentId,   MurderOfCrows.TalentId,      Massacre.TalentId),
        TalentSlot.InRow(4, 1,    SlayersGrin.TalentId,       FrenziedReign.TalentId,      Bloodbath.TalentId),
        TalentSlot.InRow(5, 3,    Bloodcraze.TalentId,        Oathshatter.TalentId,        Carnage.TalentId),
        TalentSlot.InRow(6, 1,    SuperiorSerration.TalentId, AncestralInstinct.TalentId,  HarvestersToll.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public Rend Rend { get; }

    public double SerratedEdgeShare { get; set; } = BloodArc.SerratedEdgeShare;

    public List<Func<SimTime, double>> RendShareBonuses { get; } = new();

    public List<Func<SimulationContext, GundeAbility, double>> RendCastMultipliers { get; } = new();

    public event Action<SimulationContext, GundeAbility>? RendPulse;

    internal void RaiseRendPulse(SimulationContext ctx, GundeAbility ability) => RendPulse?.Invoke(ctx, ability);

    public event Action<SimulationContext>? FeatherCollected;

    public Gunde()
    {
        Rend = new Rend(this);
        Register(Rend.Debuff);
    }

    public override void Initialize()
    {
        ClassDamageTuning = HeroBalancingDamageAura;
        Stats.BaseHealth = HeroBaseHealth;
        Stats.StaminaToMaxHealth = HeroStaminaToMaxHealthMultiplier;
        SituationalAuras.Add(OwedInBlood.Buff);

        Abilities.Add(new Attack(this));
        Abilities.Add(new DoubleStrike(this));
        Abilities.Add(new BloodArc(this));
        Abilities.Add(new ReaversEdge(this));
        Abilities.Add(new HeartSplitter(this));
        Abilities.Add(new GrimCarve(this));
        Abilities.Add(new Rupture(this));
        Abilities.Add(new Slaughter(this));
        Abilities.Add(new ReignInBlood(this));
        Abilities.Add(new BloodboundSpirit(this));
        Abilities.Add(new OwedInBlood(this));
        Abilities.Add(new Warbound(this));
        Abilities.Add(new ButchersHook(this));
        Abilities.Add(new Jawbreaker(this));
        Abilities.Add(new RecklessAbandon(this));

        Rend.Ticked += (ctx, _) =>
        {
            if (ctx.Outcomes.RollProc(FeatherProcKey, FeatherChancePerRendTick, ctx)) CollectFeathers(ctx, 1);
        };
        Rend.EnemyDiedWithRend += (ctx, _) =>
        {
            if (ctx.Outcomes.RollProc(FeatherProcKey, FeatherChanceOnDeath, ctx)) CollectFeathers(ctx, 1);
        };
        Auras.OnGained += (aura, _, now) =>
        {
            if (aura.Def == OwedInBlood.Buff && SimContext is { } ctx && now > SimTime.Zero) FeatherCollected?.Invoke(ctx);
        };
    }

    internal void RendCastLanded(SimulationContext ctx)
    {
        if (!TriggerSpiritRefund(null, 0.0, ctx)) return;
        for (int i = 0; i < FeathersPerSpiritRefund; i++)
        {
            if (ctx.Outcomes.RollProc(FeatherProcKey, 1.0, ctx)) CollectFeathers(ctx, 1);
        }
    }

    public void CollectFeathers(SimulationContext ctx, int count) =>
        ctx.Schedule(SimTime.FromSeconds(FeatherPickupSeconds), c =>
        {
            for (int i = 0; i < count; i++) Auras.Apply(OwedInBlood.Buff, c.CurrentTime);
        }, "Blood Feather");

    internal Action<SimulationContext, EnemyTarget, double>? SunderedFleshCheck { get; set; }

    internal void CheckSunderedFlesh(SimulationContext ctx, EnemyTarget target, double held) => SunderedFleshCheck?.Invoke(ctx, target, held);

    public override void ResetForIteration()
    {
        ResetCombatState();
        Rend.Reset();
    }
}
