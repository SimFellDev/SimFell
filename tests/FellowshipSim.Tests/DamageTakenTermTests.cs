using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// The damage taken terms common to several heroes: the auras of the environment, of enemies and of other players on the
/// followed hero that a replay applies from the log (<see cref="PartyBuffs"/>). Each test deals one hit with and without the
/// aura and checks the share.
/// </summary>
public class DamageTakenTermTests
{
    /// <summary>Damage after mitigation of one magic hit of 1000 on a fresh Helena, with <paramref name="aura"/> up when given.</summary>
    private static double Hit(AuraDef? aura, DamageSchool school = DamageSchool.Magic)
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Helena", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(hero);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        if (aura != null) hero.Auras.Apply(aura with { Duration = SimTime.Infinite }, ctx.CurrentTime);
        var taken = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Hit", 1000, school, TestFlags.NoRoll, false));
        return taken.Unmitigated - taken.Mitigated;
    }

    /// <summary>
    /// One physical hit of 1000 with the Armor flag on a fresh Helena of build Armor <paramref name="armor"/> with The Oak, with
    /// <paramref name="aura"/> at <paramref name="stacks"/> when given: the hero's Armor and the damage after mitigation.
    /// </summary>
    private static (double Armor, double Taken) ArmorHit(AuraDef? aura, double armor = 1705, int stacks = 1)
    {
        var build = new CharacterBuild { Hero = "Helena", PrimaryStat = 200, Stamina = 500, Armor = armor };
        build.Augmentations.Add(new BuildEntry(TheOak.ProtectiveEnchantId, 1, TheOak.ProtectiveEnchantName));
        var hero = HeroImporter.Import(build);
        hero.ResetForIteration();
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        if (aura != null) hero.Auras.Apply(aura with { Duration = SimTime.Infinite, MaxStacks = 99 }, ctx.CurrentTime, setStacks: stacks);
        double heroArmor = ctx.MemberStat(ctx.HeroMember, StatType.Armor);
        var taken = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Hit", 1000, DamageSchool.Physical, EffectCalculationFlags.Armor | TestFlags.NoRoll, false));
        return (heroArmor, taken.Unmitigated - taken.Mitigated);
    }

    /// <summary>
    /// Piercing Strike (Cruel Warden, 1002209): Armor Multiplicitive 0.8, which adds to The Oak's 1.25: a build Armor of
    /// 1705 (1364 × 1.25) is 1364 × (1 + 0.25 − 0.2) = 1432.2 under it.
    /// </summary>
    [Fact]
    public void Piercing_Strike_Takes_20_Percent_Of_The_Armor_Base()
    {
        var buff = PartyBuffs.Find(1002209);
        Assert.NotNull(buff);
        Assert.Equal(StatModifier.Increased(StatType.Armor, 0.8), buff!.Aura.Modifiers.Single());
        var without = ArmorHit(null);
        Assert.Equal(1705, without.Armor, 6);
        var (armor, taken) = ArmorHit(buff.Aura);
        Assert.Equal(1432.2, armor, 6);
        Assert.Equal(DamageTakenFormula.ArmorMultiplier(1432.2) / DamageTakenFormula.ArmorMultiplier(1705), taken / without.Taken, 9);
    }

    /// <summary>
    /// Crush Armor (Barbarous Lasher, 1000730): Armor Multiplicitive 0.9 a stack, each stack adding −0.1 to The Oak's 1.25: at
    /// 3 stacks a build Armor of 1705 is 1364 × (1 + 0.25 − 0.3) = 1295.8.
    /// </summary>
    [Fact]
    public void Crush_Armor_Takes_10_Percent_Of_The_Armor_Base_A_Stack()
    {
        var buff = PartyBuffs.Find(1000730);
        Assert.NotNull(buff);
        Assert.Equal(StatModifier.Increased(StatType.Armor, 0.9), buff!.Aura.Modifiers.Single());
        Assert.Equal(99, buff.Aura.MaxStacks);
        Assert.Equal(1295.8, ArmorHit(buff.Aura, stacks: 3).Armor, 6);
    }

    /// <summary>
    /// Ferocious Bite (Dire Wolf): the logged bleed 1002881 carries its debuff 2882's PhysicalIncomingDamageMultiplier
    /// Multiplicitive 1.05 a stack: × 1.15 on a physical hit at 3 stacks, × 1 on a magic hit.
    /// </summary>
    [Fact]
    public void Ferocious_Bite_Adds_5_Percent_Physical_Damage_Taken_A_Stack()
    {
        var buff = PartyBuffs.Find(1002881);
        Assert.NotNull(buff);
        Assert.Equal(StatModifier.Increased(StatType.PhysicalIncomingDamageMultiplier, 1.05), buff!.Aura.Modifiers.Single());
        Assert.Equal(3, buff.Aura.MaxStacks);
        var three = buff.Aura with { MaxStacks = 3 };
        Assert.Equal(1.0, Hit(buff.Aura) / Hit(null), 9);
        Assert.Equal(1.05, Hit(buff.Aura, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 9);
        Assert.Equal(1.15, ArmorHit(three, stacks: 3).Taken / ArmorHit(null).Taken, 9);
    }

    /// <summary>
    /// Shadow Lord's Weakness (1002219): 1 + 0.05 a stack on the Shadow Lord's Aura's pulses (ability 1530) alone, and an
    /// aura with no modifier of its own.
    /// </summary>
    [Fact]
    public void Shadow_Lords_Weakness_Raises_The_Aura_Pulses_Alone()
    {
        var buff = PartyBuffs.Find(1002219);
        Assert.NotNull(buff);
        Assert.Empty(buff!.Aura.Modifiers);
        Assert.Equal(1.05, Core.Dungeons.ShadowLordsWeakness.IncomingDamagePerStack, 9);
        Assert.Equal(1.5, Core.Dungeons.ShadowLordsWeakness.FactorOn(1530, 10), 9);
        Assert.Equal(2.5, Core.Dungeons.ShadowLordsWeakness.FactorOn(1530, 30), 9);
        Assert.Equal(1.0, Core.Dungeons.ShadowLordsWeakness.FactorOn(1530, 0), 9);
        Assert.Equal(1.0, Core.Dungeons.ShadowLordsWeakness.FactorOn(1528, 10), 9);
    }

    /// <summary>
    /// Storm Shield (1002700) halves every hit on the player: effect 2698's IncomingDamageMultiplier 0.5. Logs: Helena's
    /// hits under it in her 18 fights (2,386) and Meiko's in her 16 (1,205).
    /// </summary>
    [Fact]
    public void Storm_Shield_Halves_A_Hit()
    {
        var buff = PartyBuffs.Find(1002700);
        Assert.NotNull(buff);
        Assert.Equal(0.5, StormShield.Constants.ShieldBuffIncomingDamageMultiplier);
        Assert.Equal(0.5, Hit(buff!.Aura) / Hit(null), 6);
        Assert.Equal(0.5, Hit(buff.Aura, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
    }

    /// <summary>
    /// Helena's auras on another player: Martial Command (1001240) × 0.825 on both schools at her Toughness level 4, and Grand
    /// Melee's friendly aura (1002205) × 0.8 on magic hits alone.
    /// </summary>
    [Fact]
    public void Helenas_Auras_On_An_Ally_Reduce_Its_Hits()
    {
        var command = PartyBuffs.Find(1001240);
        var melee = PartyBuffs.Find(1002205);
        Assert.NotNull(command);
        Assert.NotNull(melee);
        Assert.Equal(0.825, Core.Heroes.Helena.Talents.MartialCommand.AllyMultiplierAtTopLevel, 6);
        Assert.Equal(0.825, Hit(command!.Aura) / Hit(null), 6);
        Assert.Equal(0.825, Hit(command.Aura, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
        Assert.Equal(0.8, Hit(melee!.Aura) / Hit(null), 6);
        Assert.Equal(1.0, Hit(melee.Aura, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
    }

    /// <summary>
    /// Runic Aegis (1003033) is the generated record's 0.01 on Unholy Hymn's hits (2177) alone, and the replay follows its aura.
    /// </summary>
    [Fact]
    public void Runic_Aegis_Is_A_Hundredth_On_Unholy_Hymn_Alone()
    {
        var applies = XurathFistOfTheWardenGameCreature.Abilities.Single(a => a.AbilityId == Core.Dungeons.RunicAegis.HymnAbilityId)
            .Applies.Single(e => e.Id == Core.Dungeons.RunicAegis.EffectId);
        Assert.Equal(0.01, Core.Dungeons.RunicAegis.HymnDamageTakenFactor);
        Assert.Equal(Core.Dungeons.RunicAegis.HymnDamageTakenFactor, applies.Modifiers.Single().Value);
        Assert.Equal(0.01, Core.Dungeons.RunicAegis.FactorOn(2177));
        Assert.Equal(1.0, Core.Dungeons.RunicAegis.FactorOn(2178));
        Assert.NotNull(PartyBuffs.Find(1003033));
        Assert.Empty(PartyBuffs.Find(1003033)!.Aura.Modifiers);
    }

    /// <summary>The Stag's two auras: a tank's 0.88 for 8 s (2862) and any other role's 0.8 (2863), on every school.</summary>
    [Fact]
    public void The_Stags_Auras_Reduce_Every_Hit()
    {
        Assert.Equal(1002862, TheStag.TankBuff.LogId);
        Assert.Equal(1002863, TheStag.Buff.LogId);
        Assert.Equal(8.0, TheStag.TankBuff.Duration.TotalSeconds, 6);
        Assert.Equal(0.88, Hit(TheStag.TankBuff) / Hit(null), 6);
        Assert.Equal(0.88, Hit(TheStag.TankBuff, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
        Assert.Equal(0.8, Hit(TheStag.Buff) / Hit(null), 6);
    }

    /// <summary>The Dune's Grace (2855) reduces magic hits alone, by the hero's row: 0.6 for Elarion, 0.5 for Vigour, 0.75 for Helena.</summary>
    [Fact]
    public void The_Dunes_Grace_Reduces_Magic_Hits_By_The_Heros_Row()
    {
        var elarion = TheDune.BuffOf("Elarion")!;
        Assert.Equal(1002855, elarion.LogId);
        Assert.Equal(0.6, Hit(elarion) / Hit(null), 6);
        Assert.Equal(1.0, Hit(elarion, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
        Assert.Equal(0.5, Hit(TheDune.BuffOf("Vigour")) / Hit(null), 6);
        Assert.Equal(0.75, Hit(TheDune.BuffOf("Helena")) / Hit(null), 6);
        Assert.Null(TheDune.BuffOf("Rime"));
    }

    /// <summary>The Wolf's Guile (2857) for 12 s, by the hero's tier: 0.85 for Meiko, 0.9 for Elarion, 0.94 for Aeona.</summary>
    [Fact]
    public void The_Wolfs_Guile_Reduces_Every_Hit_By_The_Heros_Tier()
    {
        var elarion = TheWolf.BuffOf("Elarion")!;
        Assert.Equal(1002857, elarion.LogId);
        Assert.Equal(12.0, elarion.Duration.TotalSeconds, 6);
        Assert.Equal(0.9, Hit(elarion, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
        Assert.Equal(0.85, Hit(TheWolf.BuffOf("Meiko")) / Hit(null), 6);
        Assert.Equal(0.94, Hit(TheWolf.BuffOf("Aeona")) / Hit(null), 6);
    }

    /// <summary>A hero with The Dune and The Wolf has their auras among the ones a replay follows the log for.</summary>
    [Fact]
    public void The_Enchants_Auras_Are_Modeled_For_Their_Hero()
    {
        var build = new CharacterBuild { Hero = "Elarion", PrimaryStat = 200, Stamina = 500 };
        build.Augmentations.AddRange([new BuildEntry(TheStag.ProtectiveEnchantId), new BuildEntry(TheDune.ProtectiveEnchantId),
            new BuildEntry(TheWolf.ProtectiveEnchantId)]);
        var ids = ModeledAuras.LogIds(HeroImporter.Import(build));
        Assert.Contains(1002855, ids);
        Assert.Contains(1002857, ids);
        Assert.Contains(1002863, ids);
    }

    /// <summary>
    /// The White Witch's Boon: Shield (1002492) halves every hit on the player: its linked effect 2491's
    /// IncomingDamageMultiplier 0.5. Logs: 7Zmfx9gq6HjvThzc fight 1, Spiritual Surge on Meiko at 563,818 ms, 29,872 against
    /// the engine's 59,744 without the term.
    /// </summary>
    [Fact]
    public void The_White_Witchs_Boon_Shield_Halves_A_Hit()
    {
        var buff = PartyBuffs.Find(1002492);
        Assert.NotNull(buff);
        Assert.Equal(0.5, EiraTheWhiteWitch.WinterRuneShieldIncomingDamageMultiplier);
        Assert.Equal(60, buff!.Aura.Duration.TotalSeconds, 6);
        Assert.Equal(0.5, Hit(buff.Aura) / Hit(null), 6);
        Assert.Equal(1002492, HealthReplay.BoonShieldLogId);
    }
}
