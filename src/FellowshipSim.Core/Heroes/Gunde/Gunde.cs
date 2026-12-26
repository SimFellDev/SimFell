using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;

namespace FellowshipSim.Core.Heroes.Gunde;

public sealed partial class Gunde : Hero
{
    public const int FeathersPerSpiritRefund = 5;

    public static readonly IReadOnlyList<double> FeatherChancePerRendTickByEnemies = [1.0, 0.5, 0.33, 0.25, 0.2, 0.1667, 0.15];

    public const int MaxFeathersAlive = 20;

    public const double FeatherSecondsAfterPickup = 0.5;

    public const double FeatherChanceOnDeath = 0.25;

    public const double FeatherPickupSeconds = 0.5;

    public static readonly ProcKey FeatherProcKey = ProcKey.Of("blood_feather");

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    DeathsArc.TalentId,         RavensPrecision.TalentId,    GrimHarvest.TalentId),
        TalentSlot.InRow(2, 1,    SunderedFlesh.TalentId,     CrimsonStrikes.TalentId,     DeepRend.TalentId),
        TalentSlot.InRow(3, 2,    DarkeningHearts.TalentId,   MurderOfCrows.TalentId,      Massacre.TalentId),
        TalentSlot.InRow(4, 1,    SlayersGrin.TalentId,       FrenziedReign.TalentId,      Bloodbath.TalentId),
        TalentSlot.InRow(5, 3,    Bloodcraze.TalentId,        Oathshatter.TalentId,        Carnage.TalentId),
        TalentSlot.InRow(6, 1,    SuperiorSerration.TalentId, AncestralInstinct.TalentId,  HarvestersToll.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public Rend Rend { get; private set; } = null!;

    public double SerratedEdgeShare { get; set; }

    public List<Func<SimTime, double>> RendShareBonuses { get; } = new();

    public List<Func<SimulationContext, GundeAbility, double>> RendCastMultipliers { get; } = new();

    public event Action<SimulationContext, GundeAbility>? RendPulse;

    internal void RaiseRendPulse(SimulationContext ctx, GundeAbility ability) => RendPulse?.Invoke(ctx, ability);

    public event Action<SimulationContext>? FeatherCollected;

    private OwedInBlood _owedInBlood = null!;

    private readonly ControlledRandomBool _featherPerTick = new();
    private readonly ControlledRandomBool _feathersPerTickOfOneEnemy = new();
    private readonly ControlledRandomBool _featherPerDeath = new();
    private int _feathersAlive;

    public double FeatherGroupChanceOnOneEnemy { get; set; }

    public int FeathersPerGroupOnOneEnemy { get; set; }

    public override void Initialize()
    {
        Rend = new Rend(this);
        Register(Rend.Debuff);
        SerratedEdgeShare = Tunings.Of<BloodArc.Tuning>().SerratedEdgeShare;
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;
        SituationalAuras.Add(Tunings.Aura(OwedInBlood.Buff));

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
        _owedInBlood = new OwedInBlood(this);
        Abilities.Add(_owedInBlood);
        Abilities.Add(new Warbound(this));
        Abilities.Add(new ButchersHook(this));
        Abilities.Add(new Jawbreaker(this));
        Abilities.Add(new RecklessAbandon(this));

        Rend.Ticked += (ctx, _, enemies) =>
        {
            if (PulsesFollowLog) return;
            if (enemies == 1 && FeatherGroupChanceOnOneEnemy > 0
                && _feathersPerTickOfOneEnemy.Roll(ctx, FeatherProcKey, FeatherGroupChanceOnOneEnemy))
            {
                CollectFeathers(ctx, FeathersPerGroupOnOneEnemy);
                return;
            }
            var chances = FeatherChancePerRendTickByEnemies;
            if (_featherPerTick.Roll(ctx, FeatherProcKey, chances[Math.Min(enemies, chances.Count) - 1])) CollectFeathers(ctx, 1);
        };
        OnEnemyDefeated += (ctx, _) =>
        {
            if (!PulsesFollowLog && _featherPerDeath.Roll(ctx, FeatherProcKey, Tuned.FeatherChanceOnDeath)) SpawnFeathers(ctx, 1);
        };
        OnDied += ctx =>
        {
            if (!PulsesFollowLog) _owedInBlood.LoseStacksOnDeath(ctx.CurrentTime);
        };
        Auras.OnGained += (aura, before, now) =>
        {
            if (aura.Id == OwedInBlood.Buff.Id && aura.Stacks >= before && SimContext is { } ctx && now > SimTime.Zero) FeatherCollected?.Invoke(ctx);
        };
    }

    internal void RendCastLanded(SimulationContext ctx)
    {
        if (!TriggerSpiritRefund(null, 0.0, ctx) || PulsesFollowLog) return;
        var feathers = 0;
        for (var i = 0; i < Tuned.FeathersPerSpiritRefund; i++)
        {
            if (ctx.Outcomes.RollProc(FeatherProcKey, 1.0, ctx)) feathers++;
        }
        if (feathers > 0) CollectFeathers(ctx, feathers);
    }

    public void CollectFeathers(SimulationContext ctx, int count)
    {
        if (_feathersAlive < Tuned.MaxFeathersAlive) SpawnFeathers(ctx, count);
    }

    private void SpawnFeathers(SimulationContext ctx, int count)
    {
        if (PulsesFollowLog) return;
        _feathersAlive += count;
        ctx.Schedule(SimTime.FromSeconds(Tuned.FeatherPickupSeconds), c =>
        {
            for (var i = 0; i < count; i++) Auras.Apply(_owedInBlood.Held, c.CurrentTime);
        }, "Blood Feather");
        ctx.Schedule(SimTime.FromSeconds(Tuned.FeatherPickupSeconds + Tuned.FeatherSecondsAfterPickup), _ => _feathersAlive -= count, "Blood Feather");
    }

    internal Action<SimulationContext, EnemyTarget, double>? SunderedFleshCheck { get; set; }

    internal void CheckSunderedFlesh(SimulationContext ctx, EnemyTarget target, double held) => SunderedFleshCheck?.Invoke(ctx, target, held);

    public override void ResetForIteration()
    {
        ResetCombatState();
        Rend.Reset();
        _featherPerTick.Reset();
        _feathersPerTickOfOneEnemy.Reset();
        _featherPerDeath.Reset();
        _feathersAlive = 0;
    }
}
