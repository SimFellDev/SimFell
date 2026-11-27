using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Talents;

namespace FellowshipSim.Core.Heroes.Sylvie;

/// <summary>
/// Sylvie, the Daughter of the Forest: a healer whose Pink Flutterflies heal over time and whose plants (Prickly Vines,
/// Life Petals, Heart Blooms) heal or attack and leave Boomshrooms when they wither. Her abilities spend Mana. Abilities
/// are in Abilities/, talents in Talents/.
/// </summary>
public sealed partial class Sylvie : Hero
{
    /// <summary>Every fight starts with full Mana: <see cref="HeroMaxMana"/> and <see cref="HeroMana"/>.</summary>
    public static readonly ResourceDef Mana = new("Mana", Max: HeroMaxMana, Initial: HeroMana);

    /// <summary>
    /// Effect 2277 "Spirit of Heroism", the healers' (ability 1007, required tag <c>Character.Role.Healer</c>): Haste +0.3,
    /// ManaRegenRate x3, ManaRegenTickTime x0.5, 20 s. Combat logs: Sylvie's is 1002277 (xkGbdm8aNDwTcgjF fight 17, 10
    /// applications; p8VJDcBdxa7ghqG3 fight 124).
    /// </summary>
    public const int SpiritOfHeroismEffectIdHealer = 2277;

    public static readonly AuraDef SpiritOfHeroismBuff = AuraDef.Effect("Spirit of Heroism", SpiritOfHeroismEffectIdHealer, SpiritOfHeroismSeconds,
        modifiers: StatModifier.Add(StatType.Haste, SpiritOfHeroismHaste)) with { KeepsOnDeath = true };

    public override AuraDef SpiritOfHeroismAura => SpiritOfHeroismBuff;

    /// <summary>
    /// The Pink Flutterflies: the record's <see cref="HeroMaxResourcesTertiary"/>. Combat logs: resource type 5 is 400 (4 at
    /// scale 100) at the pull and 0 once a cast of Fluttercall: Heal has sent four (xkGbdm8aNDwTcgjF fight 17 at 18.7 s).
    /// </summary>
    public const int PinkFlutterflies = HeroMaxResourcesTertiary;

    /// <summary>Sylvie's talent tree, as in game (game data talent-slot records, hero Sylvie).</summary>
    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        //              row cost  a                               b                                c
        TalentSlot.InRow(1, 2,    NettleToThePetal.TalentId,      SynchronizedFluttering.TalentId, VerdantRestoration.TalentId),
        TalentSlot.InRow(2, 1,    BloominBoomshrooms.TalentId,    NaturalKnowledge.TalentId,       EveryOtherFlutter.TalentId),
        TalentSlot.InRow(3, 2,    Symbiosis.TalentId,             SavingGrace.TalentId,            ShimmeringWings.TalentId),
        TalentSlot.InRow(4, 1,    SproutingNettles.TalentId,      NurturedHaven.TalentId,          BlueysGambit.TalentId),
        TalentSlot.InRow(5, 3,    NaturalProtector.TalentId,      Flutterswift.TalentId,           FlowerPower.TalentId),
        TalentSlot.InRow(6, 1,    RowdyRootsap.TalentId,          TrailingRestoration.TalentId,    InBloom.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    /// <summary>
    /// The Dragon's absorb on Sylvie: row <c>Perk.MaxHealthBasedAbsorb.VigorMosse.MaxHealthPercentage</c> 0.1, which Sylvie's
    /// entry (<c>CharacterID.Hero.Mosse</c>) of <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c>'s "Hero To Data Map" names
    /// (game-data-authority).
    /// </summary>
    public const double DragonMaxHealthShare = 0.10;

    /// <summary>
    /// Sylvie's entry of <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c>'s "Hero To Data Map": the tag
    /// <c>CustomAssetTags.Mosse.InstantSelfEscapeBuff.Ability</c> of <c>GA_Mosse_InstantSelfEscapeBuff</c>, Hidden Trail
    /// (ability 1071). The Viper's map (<c>GA_Perk_Passive_DamageToHeal</c>) is taken to have the same entry: combat logs, the
    /// Sylvie slices, 2,040 of the log's 2,244 heals of The Viper's Strike (1002860) pair with the exact replay's.
    /// </summary>
    public override PerkHeroRow PerkRow { get; } = new(HiddenTrail.AbilityId, DragonMaxHealthShare);

    public override MainStat MainStat => HeroMainStat;

    /// <summary>
    /// Safe Haven's healing taken and Dryad's Haven's reduction on the members standing in the haven: a replay follows the log's
    /// members (1,135 applications of 1002269 for 233 casts in the 21 Sylvie slices: members walk in and out).
    /// </summary>
    public override IReadOnlyList<AuraDef> MemberAuras { get; } = [SafeHaven.Buff, Customization.Legendaries.DryadsHaven.Reduction];

    public double ManaHeld => ResourceAmount(Mana);

    /// <summary>Sylvie's passive Mana regeneration, at her record's rates (combat logs: 7.2 Mana a second in combat).</summary>
    public ManaRegeneration ManaRegeneration { get; private set; } = null!;

    public FluttercallHeal FluttercallHeal { get; private set; } = null!;
    public FluttercallRestoreLife RestoreLife { get; private set; } = null!;
    public LifePetal LifePetal { get; private set; } = null!;
    public HeartBloom HeartBloom { get; private set; } = null!;
    public SafeHaven SafeHaven { get; private set; } = null!;
    public IronleafWard IronleafWard { get; private set; } = null!;
    public PricklyVine PricklyVine { get; private set; } = null!;
    public Nettlebolt Nettlebolt { get; private set; } = null!;
    public Shroomsplosion Shroomsplosion { get; private set; } = null!;
    public FluttercallProtect Protect { get; private set; } = null!;

    /// <summary>The plants and Boomshrooms of the fight.</summary>
    public SylvieGarden Garden { get; } = new();

    /// <summary>Factors of each heal that counts as Flutterfly Healing on a member, beside the Blue Flutterfly's and the vines'.</summary>
    public List<Func<PartyMember, SimTime, double>> FlutterflyHealMultipliers { get; } = new();

    /// <summary>Factors of each Mana cost, beside the Blue Flutterfly's.</summary>
    public List<Func<Ability, SimTime, double>> ManaCostMultipliers { get; } = new();

    /// <summary>A heal that counts as Flutterfly Healing restored health or overhealed (Heart Bloom's store, Sprouting Nettles).</summary>
    public event Action<SimulationContext, PartyMember, HealingDone>? FlutterflyHealed;

    internal void RaiseFlutterflyHealed(SimulationContext ctx, PartyMember member, HealingDone done) => FlutterflyHealed?.Invoke(ctx, member, done);

    /// <summary>
    /// The factor of Flutterfly Healing on <paramref name="member"/> now: the Blue Flutterfly's (<see cref="FluttercallProtect"/>),
    /// 1 + 0.03 for each Prickly Vine (<see cref="PricklyVine.FlutterflyHealingPerVine"/>), and each of
    /// <see cref="FlutterflyHealMultipliers"/>.
    /// </summary>
    public double FlutterflyHealing(PartyMember member, SimTime now)
    {
        double factor = Protect.FlutterflyHealing(member, now) * (1.0 + PricklyVine.FlutterflyHealingPerVine * Garden.Vines(now));
        for (int i = 0; i < FlutterflyHealMultipliers.Count; i++) factor *= FlutterflyHealMultipliers[i](member, now);
        return factor;
    }

    /// <summary>The Mana <paramref name="ability"/> costs now: its cost times the Blue Flutterfly's factor and each of <see cref="ManaCostMultipliers"/>.</summary>
    public double ManaCostOf(Ability ability, double cost, SimTime now)
    {
        double factor = Protect.ManaCostFactor(now);
        for (int i = 0; i < ManaCostMultipliers.Count; i++) factor *= ManaCostMultipliers[i](ability, now);
        return cost * factor;
    }

    public void SpendMana(double amount, SimulationContext ctx) => SpendResource(Mana, amount, ctx);

    public void GainMana(double amount, SimulationContext ctx) => GainResource(Mana, amount, ctx);

    public override void Initialize()
    {
        AddResource(Mana);
        SpiritRefundResource = Mana;
        ClassDamageTuning = HeroBalancingDamageAura;
        ClassHealTuning = HeroBalancingHealAura;
        ManaRegeneration = new ManaRegeneration(this, Mana, HeroManaRegenRate, HeroManaRegenTickTime, HeroOutOfCombatManaRegenRate,
            HeroOutOfCombatManaRegenTickTime);

        Abilities.Add(FluttercallHeal = new FluttercallHeal(this));
        Abilities.Add(RestoreLife = new FluttercallRestoreLife(this));
        Abilities.Add(LifePetal = new LifePetal(this));
        Abilities.Add(HeartBloom = new HeartBloom(this));
        Abilities.Add(SafeHaven = new SafeHaven(this));
        Abilities.Add(IronleafWard = new IronleafWard(this));
        Abilities.Add(PricklyVine = new PricklyVine(this));
        Abilities.Add(Nettlebolt = new Nettlebolt(this));
        Abilities.Add(Shroomsplosion = new Shroomsplosion(this));
        Abilities.Add(new FluttercallJubilee(this));
        Abilities.Add(new EnfeeblingRootsap(this));
        Abilities.Add(new CureAilment(this));
        Abilities.Add(new HiddenTrail(this));
        Abilities.Add(Protect = new FluttercallProtect(this));
        Abilities.Add(new FluttercallEmbrace(this));

        // "Each time you trigger the Spirit Refund you ... spawn a Prickly Vine next to you" (hero 14's spiritAbility text).
        OnSpiritRefund += (_, _, ctx) => PricklyVine.Spawn(ctx, CurrentTarget);
    }

    protected override void OnFightBegins(SimulationContext ctx)
    {
        ManaRegeneration.Start(ctx);
        Protect.BeginFight(ctx);
    }

    public override void ResetForIteration()
    {
        ResetCombatState();
        Garden.Reset();
        FluttercallHeal.ResetState();
        RestoreLife.ResetState();
        LifePetal.ResetState();
        HeartBloom.ResetState();
    }
}
