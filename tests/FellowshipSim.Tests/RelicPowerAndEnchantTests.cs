using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.CommonAbilities;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// The relic powers and protective enchants that change the damage the hero takes or heal it: each value as a number, on a
/// scripted hit through <see cref="SimulationContext.DealDamageTo"/>.
/// </summary>
public class RelicPowerAndEnchantTests
{
    private const EffectCalculationFlags None = EffectCalculationFlags.None;

    private static (SimulationContext Ctx, EnemyTarget Enemy) Fight(double armor = 0, params int[] enchantIds)
    {
        var build = new CharacterBuild { Hero = "Rime", Armor = armor, Stamina = 500 };
        build.Augmentations.AddRange(enchantIds.Select(id => new BuildEntry(id)));
        var hero = HeroImporter.Import(build);
        hero.ResetForIteration();
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        hero.BeginFight(ctx);
        ctx.MakeParty([new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 0)]);
        return (ctx, ctx.AddEnemy(1, 1, "Enemy"));
    }

    private static IncomingHit Hit(EnemyTarget enemy, double amount, EffectCalculationFlags flags = None, DamageSchool school = DamageSchool.Physical) =>
        new(enemy, 1, "Attack", amount, school, flags);

    private static T Power<T>(SimulationContext ctx) where T : Ability => ctx.Player.Abilities.OfType<T>().Single();

    private static double CooldownSeconds(SimulationContext ctx, Ability ability, SimTime start) =>
        (ctx.Player.CooldownOf(ability).NextChargeAt - start).TotalSeconds;

    // ------------------------------------------------------------------ relic powers

    [Fact]
    public void Obsidian_Skin_Takes_30_Percent_Off_A_Hit_For_9_Seconds_On_A_60_Second_Cooldown()
    {
        var (ctx, enemy) = Fight();
        var skin = Power<ObsidianSkin>(ctx);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);

        ctx.BeginCast(ctx.Player, skin, null);

        Assert.Equal(700, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);
        Assert.Equal(60, CooldownSeconds(ctx, skin, SimTime.Zero), 6);
        ctx.RunUntil(SimTime.FromSeconds(8.9));
        Assert.Equal(700, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);
        ctx.RunUntil(SimTime.FromSeconds(9.1));
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);
    }

    [Fact]
    public void Sanctuary_Takes_15_Percent_Off_A_Hit_On_Each_Member_For_15_Seconds_On_A_180_Second_Cooldown()
    {
        var (ctx, enemy) = Fight();
        var sanctuary = Power<Sanctuary>(ctx);
        var other = ctx.Party[1];

        ctx.BeginCast(ctx.Player, sanctuary, null);

        Assert.Equal(850, ctx.DealDamageTo(other, Hit(enemy, 1000)).Amount, 6);
        Assert.Equal(850, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);
        Assert.Equal(180, CooldownSeconds(ctx, sanctuary, SimTime.Zero), 6);
        ctx.RunUntil(SimTime.FromSeconds(14.9));
        Assert.Equal(850, ctx.DealDamageTo(other, Hit(enemy, 1000)).Amount, 6);
        ctx.RunUntil(SimTime.FromSeconds(15.1));
        Assert.Equal(1000, ctx.DealDamageTo(other, Hit(enemy, 1000)).Amount, 6);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);
    }

    [Fact]
    public void Revive_Brings_A_Dead_Member_Back_At_40_Percent_After_A_2_Second_Cast_On_A_300_Second_Cooldown()
    {
        var (ctx, _) = Fight();
        var revive = Power<Revive>(ctx);
        var member = ctx.Party[1];
        ctx.Kill(member);
        Assert.Equal(AbilityTargetKind.DeadMember, revive.TargetKind);

        ctx.BeginCast(ctx.Player, revive, null, member: member);

        ctx.RunUntil(SimTime.FromSeconds(1.9));
        Assert.True(member.Health.IsDead);
        ctx.RunUntil(SimTime.FromSeconds(2.1));
        Assert.False(member.Health.IsDead);
        Assert.Equal(0.4 * member.Health.Max, member.Health.Current, 6);
        Assert.Equal(300, CooldownSeconds(ctx, revive, SimTime.FromSeconds(2.0)), 1);
    }

    [Fact]
    public void Revive_Of_A_Living_Member_Starts_No_Cooldown()
    {
        var (ctx, _) = Fight();
        var revive = Power<Revive>(ctx);

        ctx.BeginCast(ctx.Player, revive, null, member: ctx.Party[1]);
        ctx.RunUntil(SimTime.FromSeconds(2.1));

        Assert.True(ctx.Player.CooldownOf(revive).NextChargeAt <= SimTime.FromSeconds(2.1));
    }

    [Fact]
    public void Rejuvenate_Heals_40_Percent_Of_Max_Health_On_A_120_Second_Cooldown()
    {
        var (ctx, _) = Fight();
        var rejuvenate = Power<Rejuvenate>(ctx);
        var hero = ctx.HeroMember;
        hero.Health.Lose(0.5 * hero.Health.Max, ctx);

        ctx.BeginCast(ctx.Player, rejuvenate, null);

        Assert.Equal(0.9 * hero.Health.Max, hero.Health.Current, 6);
        Assert.Equal(120, CooldownSeconds(ctx, rejuvenate, SimTime.Zero), 6);
    }

    [Fact]
    public void An_Action_List_Casts_The_Relic_Powers_By_Their_Names()
    {
        var actions = AplParser.ParseScript(
            "actions=obsidian_skin\nactions+=/sanctuary\nactions+=/rejuvenate\nactions+=/frost_bolt");
        var rolled = new MonteCarloSimulator(() => HeroImporter.Import(new CharacterBuild { Hero = "Rime", PrimaryStat = 200, Stamina = 500 }), actions)
            .RollFight(0, SimTime.FromSeconds(30));

        var names = rolled.Casts.Select(c => c.Name).ToHashSet();
        Assert.Contains("Obsidian Skin", names);
        Assert.Contains("Sanctuary", names);
        Assert.Contains("Rejuvenate", names);
    }

    // ------------------------------------------------------------------ protective enchants

    [Fact]
    public void The_Beetle_Takes_30_Percent_Off_A_Hit_Of_40_Percent_Of_Max_Health_Or_More_Once_In_20_Seconds()
    {
        var (ctx, enemy) = Fight(0, TheBeetle.ProtectiveEnchantId);
        var member = ctx.HeroMember;
        double max = member.Health.Max;
        Assert.Equal(0.4, TheBeetle.MaxHealthShare);
        Assert.Equal(0.3, TheBeetle.DamageReduction);
        Assert.Equal(20, TheBeetle.CooldownSeconds);

        // Under 40%: unchanged, and the cooldown stays ready.
        var under = ctx.DealDamageTo(member, Hit(enemy, 0.39 * max));
        Assert.Equal(0.39 * max, under.Amount, 6);
        member.Health.Restore(max, ctx);

        // 40% and over: 30% off, counted as absorbed.
        var over = ctx.DealDamageTo(member, Hit(enemy, 0.4 * max));
        Assert.Equal(0.28 * max, over.Amount, 6);
        Assert.Equal(0.12 * max, over.Absorbed, 6);
        Assert.Equal(0.4 * max, over.Unmitigated, 6);
        member.Health.Restore(max, ctx);

        // In its cooldown.
        ctx.RunUntil(SimTime.FromSeconds(19.9));
        Assert.Equal(0.5 * max, ctx.DealDamageTo(member, Hit(enemy, 0.5 * max)).Amount, 6);
        member.Health.Restore(max, ctx);
        ctx.RunUntil(SimTime.FromSeconds(20.1));
        Assert.Equal(0.35 * max, ctx.DealDamageTo(member, Hit(enemy, 0.5 * max)).Amount, 6);
    }

    [Fact]
    public void The_Mountain_Keeps_A_Killing_Hit_At_1_Health_With_3_Seconds_Of_Immunity_Once_In_480_Seconds()
    {
        var (ctx, enemy) = Fight(0, TheMountain.ProtectiveEnchantId);
        var member = ctx.HeroMember;
        double max = member.Health.Max;
        Assert.Equal(3, TheMountain.ImmuneSeconds);
        Assert.Equal(480, TheMountain.CooldownSeconds);

        ctx.DealDamageTo(member, Hit(enemy, 10 * max));

        Assert.False(member.Health.IsDead);
        Assert.Equal(1, member.Health.Current);
        // Immune: the next hit does nothing.
        Assert.Equal(0, ctx.DealDamageTo(member, Hit(enemy, 1000)).Amount, 6);
        ctx.RunUntil(SimTime.FromSeconds(2.9));
        Assert.Equal(0, ctx.DealDamageTo(member, Hit(enemy, 1000)).Amount, 6);
        Assert.Equal(1, member.Health.Current);

        // The immunity is over and the cooldown runs: the next killing hit kills.
        ctx.RunUntil(SimTime.FromSeconds(3.1));
        ctx.DealDamageTo(member, Hit(enemy, 10 * max));
        Assert.True(member.Health.IsDead);
    }

    [Fact]
    public void The_Mountain_Works_Again_After_Its_Cooldown()
    {
        var (ctx, enemy) = Fight(0, TheMountain.ProtectiveEnchantId);
        var member = ctx.HeroMember;
        double max = member.Health.Max;
        ctx.DealDamageTo(member, Hit(enemy, 10 * max));
        ctx.RunUntil(SimTime.FromSeconds(479.9));
        member.Health.Restore(max, ctx);
        ctx.DealDamageTo(member, Hit(enemy, 10 * max));
        Assert.True(member.Health.IsDead);

        var (ctx2, enemy2) = Fight(0, TheMountain.ProtectiveEnchantId);
        var member2 = ctx2.HeroMember;
        ctx2.DealDamageTo(member2, Hit(enemy2, 10 * max));
        ctx2.RunUntil(SimTime.FromSeconds(480.1));
        member2.Health.Restore(max, ctx2);
        ctx2.DealDamageTo(member2, Hit(enemy2, 10 * max));
        Assert.False(member2.Health.IsDead);
        Assert.Equal(1, member2.Health.Current);
    }

    [Fact]
    public void The_Shadow_Adds_10_Percent_Magic_Damage_Reduction()
    {
        var (ctx, enemy) = Fight(0, TheShadow.ProtectiveEnchantId);
        Assert.Equal(0.1, TheShadow.Constants.PerkPassiveIncreasedIncomingMagicDamageAdditionalReduction);

        Assert.Equal(900, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, school: DamageSchool.Magic)).Amount, 6);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, school: DamageSchool.Physical)).Amount, 6);
    }

    [Fact]
    public void The_Lake_Takes_20_Percent_Off_A_Hit_With_The_Avoidance_Flag()
    {
        var (ctx, enemy) = Fight(0, TheLake.ProtectiveEnchantId);
        Assert.Equal(0.2, TheLake.Constants.AdditionalReduction);

        Assert.Equal(800, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.Avoidance)).Amount, 6);
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);
    }

    [Fact]
    public void The_Oak_Is_In_The_Builds_Armor_And_Adds_To_The_Other_Armor_Increases()
    {
        Assert.Equal(1.25, TheOak.Constants.ArmorMultiplier);
        var (without, enemy) = Fight(539);
        // A build with The Oak has its 1.25 in its Armor, as a combatantinfo's armor has: 673.75 is 539 × 1.25.
        var (with, enemy2) = Fight(673.75, TheOak.ProtectiveEnchantId);

        Assert.Equal(539, without.MemberStat(without.HeroMember, StatType.Armor), 6);
        Assert.Equal(539, with.Player.Stats.Armor, 6);
        Assert.Equal(673.75, with.MemberStat(with.HeroMember, StatType.Armor), 6);
        Assert.Equal(1000 * DamageTakenFormula.ArmorMultiplier(539), without.DealDamageTo(without.HeroMember, Hit(enemy, 1000, EffectCalculationFlags.Armor)).Amount, 6);
        Assert.Equal(1000 * DamageTakenFormula.ArmorMultiplier(673.75), with.DealDamageTo(with.HeroMember, Hit(enemy2, 1000, EffectCalculationFlags.Armor)).Amount, 6);

        // Another Multiplicitive increase adds to The Oak's: three stacks of 1.2 give 539 × (1 + 0.25 + 0.6).
        var stones = AuraDef.Effect("Three stones", 1574, 0, 3, StatModifier.Increased(StatType.Armor, 1.2));
        with.Player.Auras.Apply(stones, with.CurrentTime, setStacks: 3);
        Assert.Equal(997.15, with.MemberStat(with.HeroMember, StatType.Armor), 6);
    }
}
