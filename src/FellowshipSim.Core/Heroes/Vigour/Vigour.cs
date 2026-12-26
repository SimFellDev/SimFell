using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Talents;

namespace FellowshipSim.Core.Heroes.Vigour;

public sealed partial class Vigour : Hero
{
    public static readonly ResourceDef Mana = new("Mana", Max: HeroMaxMana, Initial: HeroMana);

    public static readonly ResourceDef RadiantRunes = new("Radiant Runes", Max: HeroMaxResources, Initial: HeroResources) { Aliases = ["runes"] };

    public const double SpiritRefundRunes = 1.0;

    public static readonly AuraDef SpiritOfHeroismBuff = AuraDef.Effect("Spirit of Heroism", 2277, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public override AuraDef SpiritOfHeroismAura => SpiritOfHeroismBuff;

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    MasterOfTriage.TalentId,        EnduringLight.TalentId,        RadiantSoul.TalentId),
        TalentSlot.InRow(2, 1,    AlacritousHealing.TalentId,     RupturedSoul.TalentId,         ExpansiveMind.TalentId),
        TalentSlot.InRow(3, 2,    SacredBarrier.TalentId,         CeremonyOfLight.TalentId,      DawnStrider.TalentId),
        TalentSlot.InRow(4, 1,    EnlightenedSoul.TalentId,       ShiningBlast.TalentId,         GreaterRenewal.TalentId),
        TalentSlot.InRow(5, 3,    GrandProliferation.TalentId,    AscendingAvatar.TalentId,      MeticulousRunesmith.TalentId),
        TalentSlot.InRow(6, 1,    DivineLight.TalentId,           RunicRevelations.TalentId,     BeaconInTheDark.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public static readonly double DragonMaxHealthShare = 0.10;

    public override PerkHeroRow PerkRow { get; } = new(Levitate.AbilityId, DragonMaxHealthShare);

    public override MainStat MainStat => HeroMainStat;

    public override bool ReplayReadsDifficulty => true;

    public override IReadOnlyList<AuraDef> MemberAuras { get; } = [CeremonyOfLight.Buff];

    public ManaRegeneration ManaRegeneration { get; private set; } = null!;

    public double ManaMax => Resources.Get(Mana).Max;
    public double ManaHeld => ResourceAmount(Mana);
    public double RunesHeld => ResourceAmount(RadiantRunes);

    public Dawnflare Dawnflare { get; private set; } = null!;
    public RadiantBlast RadiantBlast { get; private set; } = null!;
    public CircleOfLight CircleOfLight { get; private set; } = null!;
    public GreaterHeal GreaterHeal { get; private set; } = null!;
    public RuneOfRenewal RuneOfRenewal { get; private set; } = null!;
    public LuminousBarrier LuminousBarrier { get; private set; } = null!;
    public Soulbrand Soulbrand { get; private set; } = null!;
    public DawnbreakerOrb DawnbreakerOrb { get; private set; } = null!;
    public RunicProliferation RunicProliferation { get; private set; } = null!;
    public AvatarOfLight AvatarOfLight { get; private set; } = null!;
    public Levitate Levitate { get; private set; } = null!;

    public List<Func<SimulationContext, Ability, double>> CastPowers { get; } = new();

    public double TakeCastPower(SimulationContext ctx, Ability ability)
    {
        var power = 1.0;
        foreach (var multiplier in CastPowers) power *= multiplier(ctx, ability);
        return power;
    }

    public event Action<SimulationContext, double>? RunesSpent;

    public event Action<SimulationContext, int>? RunesGenerated;

    public override void Initialize()
    {
        AddResource(Mana, Tuned.HeroMaxMana, Tuned.HeroMana);
        AddResource(RadiantRunes, Tuned.HeroMaxResources, Tuned.HeroResources);
        SpiritRefundResource = Mana;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        ClassHealTuning = Tuned.HeroBalancingHealAura;
        ManaRegeneration = new ManaRegeneration(this, Mana, Tuned.HeroManaRegenRate, Tuned.HeroManaRegenTickTime,
            Tuned.HeroOutOfCombatManaRegenRate, Tuned.HeroOutOfCombatManaRegenTickTime);

        Tunings.NoteRecord(typeof(GrandDesign));
        Abilities.Add(Dawnflare = new Dawnflare(this));
        Abilities.Add(RadiantBlast = new RadiantBlast(this));
        Abilities.Add(CircleOfLight = new CircleOfLight(this));
        Abilities.Add(GreaterHeal = new GreaterHeal(this));
        Abilities.Add(RuneOfRenewal = new RuneOfRenewal(this));
        Abilities.Add(LuminousBarrier = new LuminousBarrier(this));
        Abilities.Add(Soulbrand = new Soulbrand(this));
        Abilities.Add(DawnbreakerOrb = new DawnbreakerOrb(this));
        Abilities.Add(RunicProliferation = new RunicProliferation(this));
        Abilities.Add(new LightshapersWard(this));
        Abilities.Add(AvatarOfLight = new AvatarOfLight(this));
        Abilities.Add(Levitate = new Levitate(this));
        Abilities.Add(new RemoveMagic(this));

        OnSpiritRefund += (_, _, ctx) => GainRunes(Tuned.SpiritRefundRunes, ctx);
    }

    public void GainRunes(double runes, SimulationContext ctx)
    {
        if (runes <= 0) return;
        var before = RunesHeld;
        GainResource(RadiantRunes, runes, ctx);
        var made = (int)Math.Floor(RunesHeld + Tolerance.CountRounding) - (int)Math.Floor(before + Tolerance.CountRounding);
        if (made > 0) RunesGenerated?.Invoke(ctx, made);
    }

    public void SpendRunes(double runes, SimulationContext ctx)
    {
        if (runes <= 0) return;
        SpendResource(RadiantRunes, runes, ctx);
        RunesSpent?.Invoke(ctx, runes);
    }

    public void SpendMana(double amount, SimulationContext ctx) => SpendResource(Mana, amount, ctx);

    public void GainMana(double amount, SimulationContext ctx) => GainResource(Mana, amount, ctx);

    protected override void OnFightBegins(SimulationContext ctx) => ManaRegeneration.Start(ctx);

    public override void ResetForIteration()
    {
        ResetCombatState();
        RuneOfRenewal.ResetState();
        Soulbrand.ResetState();
        DawnbreakerOrb.ResetState();
    }
}
