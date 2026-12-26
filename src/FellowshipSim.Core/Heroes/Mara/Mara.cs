using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Core.Heroes.Mara;

public sealed partial class Mara : Hero
{
    public const double EnergyPerSecond = 15.0;

    public const double EnergyTickSeconds = 0.1;

    public static readonly SimTime EnergyLostToTimerRestart = SimTime.FromSeconds(PeriodicEffect.ServerFrameSeconds);

    public static readonly ResourceDef Energy = new("Energy", Max: HeroMaxResources, Initial: HeroResources);

    public static readonly ResourceDef ComboPoints = new("Combo Points", Max: HeroMaxResourcesSecond)
    {
        Aliases = ["cp"],
    };

    public const double GlobalCooldown = 1.0;

    public const double CreepingDeathPerHaste = 0.5;

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    RedLedger.TalentId,          CorrosiveSpill.TalentId,    AssassinsGuile.TalentId),
        TalentSlot.InRow(2, 1,    Bloodrush.TalentId,          VenomousDelight.TalentId,   EfficientKiller.TalentId),
        TalentSlot.InRow(3, 2,    GushingBlood.TalentId,       FeedTheQueen.TalentId,      DeadlyScheme.TalentId),
        TalentSlot.InRow(4, 1,    MacabreStratagemTalent.TalentId, MaidensDoom.TalentId,   SeethingBurst.TalentId),
        TalentSlot.InRow(5, 3,    Hemotoxin.TalentId,          SinnersPride.TalentId,      Malevolence.TalentId),
        TalentSlot.InRow(6, 1,    ArachnidOnslaught.TalentId,  CausticWounds.TalentId,     Puncture.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public bool HasMacabreStratagem { get; internal set; }

    public List<Func<SimTime, double>> EnergyRegenMultipliers { get; } = new();

    public double ComboPointsHeld => ResourceAmount(ComboPoints);

    public bool IsStealthed(SimTime now) => Auras.HasAura(BroodingShadows.Stealth, now);

    public override void Initialize()
    {
        AddResource(Energy, Tuned.HeroMaxResources, Tuned.HeroResources);
        AddResource(ComboPoints, Tuned.HeroMaxResourcesSecond, Tuned.HeroResourcesSecond);
        SpiritRefundResource = ComboPoints;
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;
        GlobalCooldownSeconds = Tuned.GlobalCooldown;
        GlobalCooldownScalesWithHaste = false;

        Hemorrhage = new Hemorrhage(this);
        SeethingPoison = new SeethingPoison(this);
        VolatilePoison = new VolatilePoison(this);
        CausticPoison = new CausticPoison(this);
        PoisonDamageIds.UnionWith([SeethingPoison.DamageLogId, VolatilePoison.DamageLogId, LogIds.Effect(VolatilePoison.EruptionEffectId),
            CausticPoison.DamageLogId]);
        Register(Hemorrhage.Debuff);
        Register(SeethingPoison.Debuff);
        Register(SeethingPoison.PredatorsRush);
        Register(VolatilePoison.Debuff);

        Abilities.Add(new Attack(this));
        Abilities.Add(new Backstab(this));
        Abilities.Add(new StealthBackstab(this));
        Abilities.Add(new WidowsBite(this));
        Abilities.Add(new SkitteringBlades(this));
        Abilities.Add(new StealthSkitteringBlades(this));
        Abilities.Add(new QueensFang(this));
        Abilities.Add(new ArachnidAssault(this));
        Abilities.Add(new HemorrhagingStrike(this));
        Abilities.Add(new BroodingShadows(this));
        Abilities.Add(new Kick(this));
        Abilities.Add(new ShadowWard(this));
        Abilities.Add(new WebCrack(this));
        Abilities.Add(new StalkerStep(this));
        Abilities.Add(new MaidenOfDeath(this));
        Abilities.Add(_matriarch = new MatriarchMacabre(this));
        Abilities.Add(new FinalStratagem(this));
        Abilities.Add(new MacabreStratagem(this));

        OnSpiritRefund += (resource, _, ctx) =>
        {
            if (resource != ComboPoints || _lastFinisherEnergy <= 0) return;
            var energy = _lastFinisherEnergy;
            ctx.Schedule(SimTime.FromSeconds(SpiritRefundDelaySeconds), c => GainEnergy(energy, c), "Spirit Refund");
        };
        Auras.OnGained += (_, _, now) => RegenerateEnergy(now);
        Auras.OnRemoved += (_, now) => RegenerateEnergy(now);
        Auras.OnStacksLost += (_, _, now) => RegenerateEnergy(now);
    }

    private MatriarchMacabre? _matriarch;

    public MatriarchMacabre Matriarch => _matriarch!;

    public Hemorrhage Hemorrhage { get; private set; } = null!;

    public SeethingPoison SeethingPoison { get; private set; } = null!;
    public VolatilePoison VolatilePoison { get; private set; } = null!;
    public CausticPoison CausticPoison { get; private set; } = null!;

    internal MaidenOfDeath.Tuning MaidenTuning => field ??= Tunings.Of<MaidenOfDeath.Tuning>();

    public HashSet<int> PoisonDamageIds { get; } = new();

    private SimTime _energyRegeneratedAt;
    private double _energyRate;
    private double _energyTickRate;

    public double EnergyRate(SimTime now) => EnergyRate(now, 1.0 + GetHaste(now));

    private double EnergyRate(SimTime now, double hasteFactor)
    {
        var rate = Tuned.EnergyPerSecond * hasteFactor;
        foreach (var multiplier in EnergyRegenMultipliers) rate *= multiplier(now);
        return rate;
    }

    private double EnergyTickRate(SimTime now, double hasteFactor) =>
        Auras.HasAura(SeethingPoison.PredatorsRush, now) ? hasteFactor * SeethingPoison.Tuned.PredatorsRushEnergyRegen : hasteFactor;

    public void RegenerateEnergy(SimTime now)
    {
        if (now > _energyRegeneratedAt)
        {
            var seconds = (now - _energyRegeneratedAt).TotalSeconds;
            _energyRegeneratedAt = now;
            var state = Resources.Get(Energy);
            state.Current = Math.Min(state.Max, state.Current + _energyRate * seconds);
        }
        var hasteFactor = 1.0 + GetHaste(now);
        _energyRate = EnergyRate(now, hasteFactor);
        var tickRate = EnergyTickRate(now, hasteFactor);
        if (now == _energyRegeneratedAt && Math.Abs(tickRate - _energyTickRate) > Tolerance.Comparison)
        {
            _energyRegeneratedAt = now + EnergyLostToTimerRestart;
        }
        _energyTickRate = tickRate;
    }

    public override void RegenerateResources(SimTime now) => RegenerateEnergy(now);

    public double EnergyAt(SimTime now)
    {
        RegenerateEnergy(now);
        return ResourceAmount(Energy);
    }

    public double EnergySpentBy(int abilityId) =>
        Abilities.OfType<MaraAbility>().FirstOrDefault(a => a.Id == abilityId)?.NetEnergyCost ?? 0;

    public void SpendEnergy(double amount, SimulationContext ctx)
    {
        RegenerateEnergy(ctx.CurrentTime);
        SpendResource(Energy, amount, ctx);
    }

    public void GainEnergy(double amount, SimulationContext ctx)
    {
        RegenerateEnergy(ctx.CurrentTime);
        GainResource(Energy, amount, ctx);
    }

    public void GainEnergyWithMaiden(double amount, SimulationContext ctx) =>
        GainEnergy(Auras.HasAura(MaidenOfDeath.Buff, ctx.CurrentTime) ? amount * MaidenTuning.EnergyGainMultiplier : amount, ctx);

    protected override void OnFightBegins(SimulationContext ctx)
    {
        _energyRegeneratedAt = ctx.CurrentTime;
        _energyRate = EnergyRate(ctx.CurrentTime);
        _energyTickRate = EnergyTickRate(ctx.CurrentTime, 1.0 + GetHaste(ctx.CurrentTime));
        void Tick(SimulationContext tickContext)
        {
            RegenerateEnergy(tickContext.CurrentTime);
            tickContext.Schedule(SimTime.FromSeconds(Tuned.EnergyTickSeconds), Tick, "Energy regeneration");
        }
        ctx.Schedule(SimTime.FromSeconds(Tuned.EnergyTickSeconds), Tick, "Energy regeneration");
    }

    private double _lastFinisherEnergy;

    public int SpendComboPoints(SimulationContext ctx, double energySpent)
    {
        var points = (int)ComboPointsHeld;
        _lastFinisherEnergy = energySpent;
        SpendResource(ComboPoints, points, ctx);
        _lastFinisherEnergy = 0;
        return points;
    }

    public event Action<SimulationContext, MaraAbility>? AttackedFromStealth;

    internal void RaiseAttackedFromStealth(SimulationContext ctx, MaraAbility attack) => AttackedFromStealth?.Invoke(ctx, attack);

    public void GainComboPoints(double amount, SimulationContext ctx, EnemyTarget? from = null) =>
        GainResource(ComboPoints, amount, ctx, from);

    public double CreepingDeath(SimTime now) => 1.0 + Tuned.CreepingDeathPerHaste * GetHaste(now);

    public override void ResetForIteration()
    {
        ResetCombatState();
        _energyRegeneratedAt = SimTime.Zero;
        _energyRate = 0;
        _lastFinisherEnergy = 0;
        GetAbility<BroodingShadows>()!.ResetState();
    }
}
