using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Talents;

namespace FellowshipSim.Core.Heroes.Vigour;

/// <summary>
/// Vigour, the Lightshaper: a healer of Mana and Radiant Runes. Dawnflare, Radiant Blast, Soulbrand's ticks and Dawnbreaker
/// Orb's touches generate Radiant Runes; Rune of Renewal, Luminous Barrier, Soulbrand and Dawnbreaker Orb spend them. Rune of
/// Renewal makes each direct heal of Vigour's on its member echo. Abilities are in Abilities/, talents in Talents/.
/// </summary>
public sealed partial class Vigour : Hero
{
    /// <summary>Every fight starts with full Mana: <see cref="HeroMaxMana"/> and <see cref="HeroMana"/>.</summary>
    public static readonly ResourceDef Mana = new("Mana", Max: HeroMaxMana, Initial: HeroMana);

    /// <summary>
    /// Radiant Runes: <see cref="HeroMaxResources"/> at most and <see cref="HeroResources"/> at the start, in whole runes, gained
    /// in parts of a rune. Combat logs: resource type 2 in hundredths, 300 of 600 at each fight's first cast
    /// (1cAfr4DvZKzMqV76 fight 10 @ 0.634, D1fBhVPkwYKXWbpr fight 1).
    /// </summary>
    public static readonly ResourceDef RadiantRunes = new("Radiant Runes", Max: HeroMaxResources, Initial: HeroResources) { Aliases = ["runes"] };

    /// <summary>
    /// Hero record <c>spiritAbility</c>: "Each time you trigger the Spirit Refund you gain 1 Spirit Point toward your Spirit
    /// Ability charge and generate 1 Radiant Rune."
    /// </summary>
    public const double SpiritRefundRunes = 1.0;

    /// <summary>
    /// Effect 2277 "Spirit of Heroism", the healers' (ability 1505's commit trigger with <c>Character.Role.Healer</c>):
    /// Haste +30% and Mana regeneration ×6 (<see cref="ManaRegeneration.SpiritOfHeroismMultiplier"/>) for 20 seconds. Combat
    /// logs: Vigour has 1002277 at each Avatar of Light (92 casts, 92 applications over the 24 fights of the patch).
    /// </summary>
    public static readonly AuraDef SpiritOfHeroismBuff = AuraDef.Effect("Spirit of Heroism", 2277, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public override AuraDef SpiritOfHeroismAura => SpiritOfHeroismBuff;

    /// <summary>Vigour's talent tree, as in game (game data talent-slot records, hero Vigour).</summary>
    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        //              row cost  a                               b                              c
        TalentSlot.InRow(1, 2,    MasterOfTriage.TalentId,        EnduringLight.TalentId,        RadiantSoul.TalentId),
        TalentSlot.InRow(2, 1,    AlacritousHealing.TalentId,     RupturedSoul.TalentId,         ExpansiveMind.TalentId),
        TalentSlot.InRow(3, 2,    SacredBarrier.TalentId,         CeremonyOfLight.TalentId,      DawnStrider.TalentId),
        TalentSlot.InRow(4, 1,    EnlightenedSoul.TalentId,       ShiningBlast.TalentId,         GreaterRenewal.TalentId),
        TalentSlot.InRow(5, 3,    GrandProliferation.TalentId,    AscendingAvatar.TalentId,      MeticulousRunesmith.TalentId),
        TalentSlot.InRow(6, 1,    DivineLight.TalentId,           RunicRevelations.TalentId,     BeaconInTheDark.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    /// <summary>
    /// The Dragon's absorb on Vigour: row <c>Perk.MaxHealthBasedAbsorb.VigorMosse.MaxHealthPercentage</c> 0.1, which Vigour's
    /// entry (<c>CharacterID.Hero.Vigor</c>) of <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c>'s "Hero To Data Map" names
    /// (game-data-authority).
    /// </summary>
    public const double DragonMaxHealthShare = 0.10;

    /// <summary>
    /// Vigour's entry of <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c>'s "Hero To Data Map": the tag
    /// <c>CustomAssetTags.Vigor.ChargedMovementSpeedSelfBuff.Ability</c> of <c>GA_Vigor_ChargedMovementSpeedSelfBuff</c>,
    /// Levitate (ability 1003). UNVERIFIED: the same entry in The Viper's map (<c>GA_Perk_Passive_DamageToHeal</c>).
    /// </summary>
    public override PerkHeroRow PerkRow { get; } = new(Levitate.AbilityId, DragonMaxHealthShare);

    public override MainStat MainStat => HeroMainStat;

    /// <summary>Dawnbreaker Orb's damage reads the enemy's difficulty (<see cref="DawnbreakerOrb.DamageScale"/>).</summary>
    public override bool ReplayReadsDifficulty => true;

    /// <summary>Ceremony of Light's area on members: where each member stands, the log's in a replay.</summary>
    public override IReadOnlyList<AuraDef> MemberAuras { get; } = [CeremonyOfLight.Buff];

    /// <summary>The Mana regeneration of the hero record's rates.</summary>
    public ManaRegeneration ManaRegeneration { get; private set; } = null!;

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

    /// <summary>
    /// Multipliers a cast of Soulbrand, Rune of Renewal, Luminous Barrier or Dawnbreaker Orb takes once as it resolves, with
    /// the ability cast (Harmonizing Refractions spends a stack).
    /// </summary>
    public List<Func<SimulationContext, Ability, double>> CastPowers { get; } = new();

    /// <summary>The product of <see cref="CastPowers"/> for a cast of <paramref name="ability"/> now.</summary>
    public double TakeCastPower(SimulationContext ctx, Ability ability)
    {
        double power = 1.0;
        foreach (var multiplier in CastPowers) power *= multiplier(ctx, ability);
        return power;
    }

    /// <summary>Radiant Runes were spent by a rune ability (Dawn Strider), with the runes spent.</summary>
    public event Action<SimulationContext, double>? RunesSpent;

    /// <summary>Radiant Runes were gained, with the runes the gain made whole (Master of Triage: "each time you generate a Radiant Rune").</summary>
    public event Action<SimulationContext, int>? RunesGenerated;

    public override void Initialize()
    {
        AddResource(Mana);
        AddResource(RadiantRunes);
        SpiritRefundResource = Mana;
        ClassDamageTuning = HeroBalancingDamageAura;
        ClassHealTuning = HeroBalancingHealAura;
        ManaRegeneration = new ManaRegeneration(this, Mana, HeroManaRegenRate, HeroManaRegenTickTime,
            HeroOutOfCombatManaRegenRate, HeroOutOfCombatManaRegenTickTime);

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

        OnSpiritRefund += (_, _, ctx) => GainRunes(SpiritRefundRunes, ctx);
    }

    /// <summary>
    /// Adds <paramref name="runes"/> Radiant Runes (a part of a rune for most sources), up to the maximum, and raises
    /// <see cref="RunesGenerated"/> with each whole rune the gain completes.
    /// </summary>
    public void GainRunes(double runes, SimulationContext ctx)
    {
        if (runes <= 0) return;
        double before = RunesHeld;
        GainResource(RadiantRunes, runes, ctx);
        int made = (int)Math.Floor(RunesHeld + 1e-9) - (int)Math.Floor(before + 1e-9);
        if (made > 0) RunesGenerated?.Invoke(ctx, made);
    }

    /// <summary>Spends <paramref name="runes"/> Radiant Runes for a rune ability.</summary>
    public void SpendRunes(double runes, SimulationContext ctx)
    {
        if (runes <= 0) return;
        SpendResource(RadiantRunes, runes, ctx);
        RunesSpent?.Invoke(ctx, runes);
    }

    /// <summary>Spends Mana (a Spirit Refund may give it back).</summary>
    public void SpendMana(double amount, SimulationContext ctx) => SpendResource(Mana, amount, ctx);

    /// <summary>Adds Mana.</summary>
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
