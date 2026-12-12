using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Meiko;
using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class DamageTakenTermTests
{
    private static double Hit(AuraDef? aura, DamageSchool school = DamageSchool.Magic)
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Helena", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(hero);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        if (aura != null) hero.Auras.Apply(aura with { Duration = SimTime.Infinite }, ctx.CurrentTime);
        var taken = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Hit", 1000, school, TestFlags.NoRoll, false));
        return taken.Unmitigated - taken.Mitigated;
    }

    private readonly record struct ArmorHitResult(double Armor, double Taken);

    private static ArmorHitResult ArmorHit(AuraDef? aura, double armor = 1705, int stacks = 1)
    {
        var build = new CharacterBuild { Hero = "Helena", PrimaryStat = 200, Stamina = 500, Armor = armor };
        build.Augmentations.Add(new BuildEntry(TheOak.ProtectiveEnchantId, 1, TheOak.ProtectiveEnchantName));
        var hero = HeroImporter.Import(build);
        hero.ResetForIteration();
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        if (aura != null) hero.Auras.Apply(aura with { Duration = SimTime.Infinite, MaxStacks = 99 }, ctx.CurrentTime, setStacks: stacks);
        var heroArmor = ctx.MemberStat(ctx.HeroMember, StatType.Armor);
        var taken = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, 1, "Hit", 1000, DamageSchool.Physical, EffectCalculationFlags.Armor | TestFlags.NoRoll, false));
        return new ArmorHitResult(heroArmor, taken.Unmitigated - taken.Mitigated);
    }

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

    [Fact]
    public void Crush_Armor_Takes_10_Percent_Of_The_Armor_Base_A_Stack()
    {
        var buff = PartyBuffs.Find(1000730);
        Assert.NotNull(buff);
        Assert.Equal(StatModifier.Increased(StatType.Armor, 0.9), buff!.Aura.Modifiers.Single());
        Assert.Equal(99, buff.Aura.MaxStacks);
        Assert.Equal(1295.8, ArmorHit(buff.Aura, stacks: 3).Armor, 6);
    }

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

    [Fact]
    public void Storm_Shield_Halves_A_Hit()
    {
        var buff = PartyBuffs.Find(1002700);
        Assert.NotNull(buff);
        Assert.Equal(0.5, StormShield.Constants.ShieldBuffIncomingDamageMultiplier);
        Assert.Equal(0.5, Hit(buff!.Aura) / Hit(null), 6);
        Assert.Equal(0.5, Hit(buff.Aura, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
    }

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

    [Fact]
    public void The_Dunes_Grace_Reduces_Magic_Hits_By_The_Heros_Row()
    {
        var elarion = TheDune.BuffOf(Elarion.HeroId)!;
        Assert.Equal(1002855, elarion.LogId);
        Assert.Equal(0.6, Hit(elarion) / Hit(null), 6);
        Assert.Equal(1.0, Hit(elarion, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
        Assert.Equal(0.5, Hit(TheDune.BuffOf(Vigour.HeroId)) / Hit(null), 6);
        Assert.Equal(0.75, Hit(TheDune.BuffOf(Helena.HeroId)) / Hit(null), 6);
        Assert.Null(TheDune.BuffOf(Rime.HeroId));
    }

    [Fact]
    public void The_Wolfs_Guile_Reduces_Every_Hit_By_The_Heros_Tier()
    {
        var elarion = TheWolf.BuffOf(Elarion.HeroId)!;
        Assert.Equal(1002857, elarion.LogId);
        Assert.Equal(12.0, elarion.Duration.TotalSeconds, 6);
        Assert.Equal(0.9, Hit(elarion, DamageSchool.Physical) / Hit(null, DamageSchool.Physical), 6);
        Assert.Equal(0.85, Hit(TheWolf.BuffOf(Meiko.HeroId)) / Hit(null), 6);
        Assert.Equal(0.94, Hit(TheWolf.BuffOf(Aeona.HeroId)) / Hit(null), 6);
        Assert.Equal(0.85, Hit(TheWolf.BuffOf(Rime.HeroId)) / Hit(null), 6);
        Assert.Equal(0.88, Hit(TheWolf.BuffOf(Ardeos.HeroId)) / Hit(null), 6);
        Assert.Equal(0.88, Hit(TheWolf.BuffOf(Gunde.HeroId)) / Hit(null), 6);
        Assert.Equal(0.88, Hit(TheWolf.BuffOf(Tariq.HeroId)) / Hit(null), 6);
    }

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
