using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime;

public sealed partial class Rime : Hero
{
    public const int MaxWinterOrbs = 5;
    public const double AnimaPerWinterOrb = 9.0;
    public const int SwallowsPerWinterOrb = 3;

    public static readonly ResourceDef Anima = new("Anima", Max: 100);

    public static readonly ResourceDef WinterOrbsResource = new("Winter Orbs", Max: MaxWinterOrbs)
    {
        Aliases = ["worb"],
    };

    public const double SpiritPointsPerRefund = 2.0;

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    Avalanche.TalentId,          CoalescingFrost.TalentId,      GlacialAssault.TalentId),
        TalentSlot.InRow(2, 1,    ColdShower.TalentId,         ChillingFinesse.TalentId,      Burstbolter.TalentId),
        TalentSlot.InRow(3, 2,    CascadingBlitz.TalentId,     HarrowingIce.TalentId,         IcyFlow.TalentId),
        TalentSlot.InRow(4, 1,    BurstingSwallows.TalentId,   GreaterGlacialBlast.TalentId,  NavirsKeeper.TalentId),
        TalentSlot.InRow(5, 3,    IcyTalons.TalentId,          FrostweaversWrath.TalentId,    SoulfrostTorrent.TalentId),
        TalentSlot.InRow(6, 1,    BitingCold.TalentId,         SupremeTorrent.TalentId,       WisdomOfTheNorth.TalentId));

    public bool HasIcyTalons { get; internal set; }

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public int WinterOrbs
    {
        get => (int)(ResourceAmount(WinterOrbsResource) + Tolerance.CountRounding);
        set => Resources.Get(WinterOrbsResource).Current = value;
    }

    public bool HasWinterOrbs(double cost) => ResourceAmount(WinterOrbsResource) + Tolerance.Comparison >= cost;

    public int GlacialAssaultStacks => Auras.GetStacks(GlacialAssault.Buff);

    public override void Initialize()
    {
        AddResource(Anima);
        AddResource(WinterOrbsResource, Tuned.MaxWinterOrbs);
        SpiritRefundResource = WinterOrbsResource;
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;
        SpiritPointsPerSpiritRefund = Tuned.SpiritPointsPerRefund;

        Abilities.Add(new ColdSnap(this));
        Abilities.Add(new GlacialBlast(this));
        Abilities.Add(new TalonStrike(this));
        Abilities.Add(new RisingTalons(this));
        Abilities.Add(_burstingIce = new BurstingIce(this));
        Abilities.Add(new FreezingTorrent(this));
        Abilities.Add(new FrostBolt(this));
        Abilities.Add(new IceComet(this));
        Abilities.Add(new IceBlitz(this));
        Abilities.Add(new WintersBlessing(this));
        Abilities.Add(_flightOfTheNavir = new FlightOfTheNavir(this));
        Abilities.Add(new WrathOfWinter(this));
        Abilities.Add(_frostSwallows = new FrostSwallows(this));
        Abilities.Add(new IceDash(this));
        Abilities.Add(new BrainFreeze(this));
        Abilities.Add(new FrostWard(this));
        Abilities.Add(new FrigidWinds(this));
    }

    private BurstingIce? _burstingIce;
    private FlightOfTheNavir? _flightOfTheNavir;
    private FrostSwallows? _frostSwallows;

    public void SpendWinterOrbs(double amount, SimulationContext? ctx = null) => SpendResource(WinterOrbsResource, amount, ctx);

    public void GenerateWinterOrbs(int count, SimulationContext? ctx = null, EnemyTarget? target = null)
    {
        for (var i = 0; i < count; i++)
        {
            if (ctx != null) _frostSwallows?.AttackEnemies(ctx, Tuned.SwallowsPerWinterOrb);
            GainResource(WinterOrbsResource, 1, ctx, target);
        }
    }

    public void AddAnima(double amount, SimulationContext? ctx = null, EnemyTarget? target = null)
    {
        var primaryTarget = target ?? CurrentTarget ?? ctx?.ActiveEnemies.FirstOrDefault();
        GainResource(Anima, amount, ctx, primaryTarget);

        while (ResourceAmount(Anima) >= Tuned.AnimaPerWinterOrb)
        {
            Resources.Consume(Anima, Tuned.AnimaPerWinterOrb);
            GenerateWinterOrbs(1, ctx, primaryTarget);
        }
    }

    public override void ResetForIteration()
    {
        ResetCombatState();
        _burstingIce?.ResetState();
        _flightOfTheNavir?.ResetState();
    }
}
