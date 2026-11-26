using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// The gem powers and Gilded Broach with an effect on the damage the hero takes, on its health or on its healing. Each value is a
/// number of the power's record (codex gem abilities 298 to 347, effects 1923 to 1969, relic passive 782).
/// </summary>
public class GemPowerTests
{
    private static (SimulationContext Ctx, EnemyTarget Enemy) Fight(CharacterBuild build, bool deaths = true)
    {
        build.Hero = "Rime";
        build.Stamina = 500;
        build.Armor = 539;
        var hero = HeroImporter.Import(build);
        var ctx = new SimulationContext(hero) { Deaths = deaths };
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        return (ctx, enemy);
    }

    private static CharacterBuild Gem(GemColor color, double power)
    {
        var build = new CharacterBuild();
        build.GemPower[color] = power;
        return build;
    }

    private static IncomingHit Hit(EnemyTarget enemy, double amount, DamageSchool school = DamageSchool.Physical,
        EffectCalculationFlags flags = EffectCalculationFlags.None) => new(enemy, 1, "Attack", amount, school, flags);

    private static void Lose(SimulationContext ctx, double share) => ctx.HeroMember.Health.Lose(share * ctx.HeroMember.Health.Max, ctx);

    private static double Share(SimulationContext ctx) => ctx.HeroMember.Health.Share;

    [Theory]
    [InlineData(150, 40)]
    [InlineData(800, 120)]
    public void Stoics_Teachings_Reached_In_A_Fight_Adds_Its_Armor_To_A_Hit(double power, double armor)
    {
        // The build's Armor has the node's already: a power change in the fight moves it by the node's difference.
        var (ctx, enemy) = Fight(Gem(GemColor.Diamond, 100));
        Assert.Equal(539, ctx.MemberStat(ctx.HeroMember, StatType.Armor));
        ctx.Player.Gems[0].ChangePower(power, SimTime.Zero);

        Assert.Equal(539 + armor, ctx.MemberStat(ctx.HeroMember, StatType.Armor));
        Assert.Equal(1000 * DamageTakenFormula.ArmorMultiplier(539 + armor),
            ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, flags: EffectCalculationFlags.Armor)).Amount, 6);
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(150, 40)]
    [InlineData(799, 40)]
    [InlineData(800, 120)]
    public void Stoics_Teachings_Armor_Is_The_Nodes_At_The_Power(double power, double armor) =>
        Assert.Equal(armor, Diamond.StoicsTeachingsArmorAt(power));

    [Fact]
    public void A_Bound_Stoics_Teachings_Leaves_The_Builds_Armor_As_It_Is()
    {
        var (ctx, _) = Fight(Gem(GemColor.Diamond, 800));
        Assert.Equal(539, ctx.MemberStat(ctx.HeroMember, StatType.Armor));
    }

    [Theory]
    [InlineData(300, 1.03)]
    [InlineData(1250, 1.09)]
    public void Titans_Blood_Raises_Stamina_And_So_Max_Health(double power, double multiplier)
    {
        var plain = Fight(new CharacterBuild());
        var (ctx, _) = Fight(Gem(GemColor.Ruby, power));

        Assert.Equal(multiplier, ctx.Player.Stats.StaminaMultiplier, 9);
        // Max health is (BaseHealth + Stamina x its multiplier) of the hero's record; the Ruby nodes' flat Stamina adds to the 600.
        var record = ctx.Player.Record;
        Assert.Equal(record.BaseMaxHealth(ctx.Player.Stats.Stamina * multiplier), ctx.HeroMember.Health.Max, 6);
        Assert.Equal(ctx.Player.Stats.Stamina * multiplier, ctx.Player.Stats.TotalStamina, 6);
        Assert.True(ctx.HeroMember.Health.Max > plain.Ctx.HeroMember.Health.Max);
    }

    [Theory]
    [InlineData(220, 0.92)]
    [InlineData(1000, 0.76)]
    public void Tranquil_Resolve_Reduces_Magic_Damage_After_A_Magic_Hit_For_6_Seconds_And_Locks_For_20(double power, double multiplier)
    {
        var (ctx, enemy) = Fight(Gem(GemColor.Diamond, power), deaths: false);
        double magic = ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier);
        Assert.Equal(1.0, magic);

        // A physical hit gives nothing; the Magic hit that gives it is itself unreduced.
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);
        Assert.Equal(1.0, ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier));
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, DamageSchool.Magic)).Amount, 6);
        Assert.Equal(multiplier, ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier), 9);
        Assert.Equal(1000 * multiplier, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, DamageSchool.Magic)).Amount, 6);
        // The physical school is not reduced.
        Assert.Equal(1000, ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount, 6);

        // Over at 6 s; the lockout holds to 20 s, then the next Magic hit gives it again.
        ctx.RunUntil(SimTime.FromSeconds(7));
        Assert.Equal(1.0, ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier));
        ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, DamageSchool.Magic));
        Assert.Equal(1.0, ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier));
        ctx.RunUntil(SimTime.FromSeconds(20.5));
        ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, DamageSchool.Magic));
        Assert.Equal(multiplier, ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier), 9);
    }

    [Fact]
    public void Tranquil_Resolve_Is_Not_Given_By_A_Hit_That_Missed()
    {
        var (ctx, enemy) = Fight(Gem(GemColor.Diamond, 220));
        ((ScriptedIncomingHits)ctx.Outcomes).Outcome = IncomingHitOutcome.Miss;
        ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000, DamageSchool.Magic));
        Assert.Equal(1.0, ctx.MemberStat(ctx.HeroMember, StatType.MagicalIncomingDamageMultiplier));
    }

    [Theory]
    [InlineData(1000, 0.35, 0.91)] // node 8: 3 steps of 0.03
    [InlineData(1000, 0.349, 0.91)] // 34.9 rounds to 35 and floors to 3 steps: the log's rounding
    [InlineData(1000, 0.04, 1.0)]
    [InlineData(1000, 0.95, 0.73)] // 9 steps
    [InlineData(220, 0.35, 0.97)] // node 3: 3 steps of 0.01
    public void Resonating_Soul_Reduces_Damage_By_Each_10_Percent_Of_Missing_Health(double power, double missing, double multiplier)
    {
        var (ctx, enemy) = Fight(Gem(GemColor.Sapphire, power), deaths: false);
        double baseMultiplier = ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier);
        Lose(ctx, missing);

        Assert.Equal(baseMultiplier * multiplier, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
        double hit = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 1000)).Amount;
        Assert.Equal(1000 * baseMultiplier * multiplier, hit, 6);
    }

    [Fact]
    public void Resonating_Soul_Follows_Every_Health_Change_Up_And_Down()
    {
        var (ctx, _) = Fight(Gem(GemColor.Sapphire, 1000), deaths: false);
        double baseMultiplier = ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier);
        Lose(ctx, 0.5);
        Assert.Equal(baseMultiplier * 0.85, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
        ctx.HeroMember.Health.Restore(0.3 * ctx.HeroMember.Health.Max, ctx);
        Assert.Equal(baseMultiplier * 0.94, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
        ctx.HeroMember.Health.Restore(0.3 * ctx.HeroMember.Health.Max, ctx);
        Assert.Equal(baseMultiplier, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
    }

    [Theory]
    [InlineData(220, 0.007)]
    [InlineData(1000, 0.021)]
    public void Unyielding_Vitality_Heals_A_Share_Of_Max_Health_Every_2_Seconds(double power, double share)
    {
        var (ctx, _) = Fight(Gem(GemColor.Ruby, power));
        Lose(ctx, 0.5);
        double max = ctx.HeroMember.Health.Max, healed = 0;
        ctx.Player.OnHealingDone += (done, _, _, _) => healed += done.Amount;

        ctx.RunUntil(SimTime.FromSeconds(1.9));
        Assert.Equal(0, healed);
        ctx.RunUntil(SimTime.FromSeconds(2.1));
        Assert.Equal(share * max, healed, 6);
        ctx.RunUntil(SimTime.FromSeconds(6.5));
        Assert.Equal(3 * share * max, healed, 6);
    }

    [Theory]
    [InlineData(220, 0.01)]
    [InlineData(1000, 0.03)]
    public void Reapers_Reprieve_Heals_12_Ticks_Of_Max_Health_After_An_Enemy_Dies(double power, double tick)
    {
        var (ctx, enemy) = Fight(Gem(GemColor.Amethyst, power));
        Lose(ctx, 0.9);
        double max = ctx.HeroMember.Health.Max, healed = 0;
        int ticks = 0;
        ctx.Player.OnHealingDone += (done, _, _, _) => { healed += done.Amount; ticks++; };

        ctx.RemoveEnemy(enemy, defeated: true);
        ctx.RunUntil(SimTime.FromSeconds(1.4));
        Assert.Equal(0, ticks);
        ctx.RunUntil(SimTime.FromSeconds(1.6));
        Assert.Equal(tick * max, healed, 6);
        ctx.RunUntil(SimTime.FromSeconds(30));
        Assert.Equal(12, ticks);
        Assert.Equal(12 * tick * max, healed, 6);
    }

    [Fact]
    public void Reapers_Reprieve_Of_A_Hero_Hurt_Later_Heals_The_Ticks_Still_To_Come()
    {
        var (ctx, enemy) = Fight(Gem(GemColor.Amethyst, 220));
        ctx.RemoveEnemy(enemy, defeated: true);
        ctx.RunUntil(SimTime.FromSeconds(5.0));
        double max = ctx.HeroMember.Health.Max, healed = 0;
        int ticks = 0;
        ctx.Player.OnHealingDone += (done, _, _, _) => { healed += done.Amount; ticks++; };

        // The effect began at 0 with a tick every 1.5 seconds to 18: the ticks at 6, 7.5 ... 18 are 9.
        Lose(ctx, 0.5);
        ctx.RunUntil(SimTime.FromSeconds(30));
        Assert.Equal(9, ticks);
        Assert.Equal(9 * 0.01 * max, healed, 6);
    }

    [Theory]
    [InlineData(220, 0.08)]
    [InlineData(1000, 0.24)]
    public void Rogues_Resurgence_Heals_Under_Half_Health_Once_Every_20_Seconds(double power, double share)
    {
        var (ctx, _) = Fight(Gem(GemColor.Topaz, power));
        double max = ctx.HeroMember.Health.Max;

        Lose(ctx, 0.4);
        Assert.Equal(0.6, Share(ctx), 9);
        Lose(ctx, 0.2);
        // 0.4 after the loss, healed by the share.
        Assert.Equal(0.4 + share, Share(ctx), 9);
        // The lockout: a loss in it heals nothing.
        Lose(ctx, 0.1);
        Assert.Equal(0.3 + share, Share(ctx), 9);
        ctx.RunUntil(SimTime.FromSeconds(20.5));
        double before = Share(ctx);
        Lose(ctx, 0.1);
        Assert.Equal(before - 0.1 + share, Share(ctx), 9);
        Assert.Equal(max, ctx.HeroMember.Health.Max);
    }

    [Theory]
    [InlineData(220, 0.05)]
    [InlineData(1000, 0.15)]
    public void Sentinels_Bastion_Absorbs_A_Share_Of_Max_Health_At_Half_Damage_Every_60_Seconds(double power, double share)
    {
        var (ctx, enemy) = Fight(Gem(GemColor.Emerald, power));
        double max = ctx.HeroMember.Health.Max;

        // Nothing hits the hero yet: the absorb of the window comes with the first hit, for the rest of the window's 60 seconds.
        Assert.Empty(ctx.HeroMember.Absorbs);
        ctx.RunUntil(SimTime.FromSeconds(0.001));
        var firstHit = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 0));
        Assert.Equal(0, firstHit.Amount);
        var absorb = Assert.Single(ctx.HeroMember.Absorbs);
        // The absorb is the share of max health with no Expertise term (the logs' 0.1500), though the Emerald nodes give Expertise.
        const double expertise = 1.0;
        Assert.True(ctx.Player.Expertise(SimTime.Zero) > 0.0);
        Assert.Equal(share * max, absorb.Amount, 6);
        Assert.Equal(power >= 1000 ? "Sentinel's Bastion - II" : "Sentinel's Bastion", absorb.Ability?.Name);
        Assert.Equal(power >= 1000 ? 347 : 346, absorb.Ability?.Id);
        Assert.Equal(0.5, absorb.ConsumptionScaler);
        Assert.Equal(power >= 1000 ? Emerald.SentinelsBastionIIEffectId : Emerald.SentinelsBastionEffectId, absorb.EffectId);
        // A hit of 100 is spared by a share of 50, which uses 25 of it.
        var taken = ctx.DealDamageTo(ctx.HeroMember, Hit(enemy, 100));
        Assert.Equal(50, taken.Absorbed, 6);
        Assert.Equal(0, taken.Amount, 6);
        Assert.Equal(share * max * expertise - 25, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
        // At 60 s a new absorb replaces it.
        ctx.RunUntil(SimTime.FromSeconds(60.5));
        Assert.Equal(share * max * expertise, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
    }

    [Fact]
    public void Gilded_Broach_Heals_40_Percent_Of_Max_Health_When_Dipping_Under_20_Percent_Once_Every_180_Seconds()
    {
        var (ctx, _) = Fight(new CharacterBuild { Relic1ItemId = GildedBroach.RelicItemId });

        // A loss that stays over 20% heals nothing.
        Lose(ctx, 0.7);
        Assert.Equal(0.3, Share(ctx), 9);
        Lose(ctx, 0.15);
        Assert.Equal(0.15 + GildedBroach.Constants.HealMaxHealthFraction, Share(ctx), 9);
        Assert.Equal(0.4, GildedBroach.Constants.HealMaxHealthFraction);
        Assert.Equal(0.2, GildedBroach.Constants.HealthThreshold);

        // Locked for 180 s.
        Lose(ctx, 0.4);
        Assert.Equal(0.15, Share(ctx), 9);
        ctx.RunUntil(SimTime.FromSeconds(179));
        ctx.HeroMember.Health.Restore(0.1 * ctx.HeroMember.Health.Max, ctx);
        Lose(ctx, 0.1);
        Assert.Equal(0.15, Share(ctx), 9);
        ctx.RunUntil(SimTime.FromSeconds(181));
        ctx.HeroMember.Health.Restore(0.1 * ctx.HeroMember.Health.Max, ctx);
        Lose(ctx, 0.1);
        Assert.Equal(0.55, Share(ctx), 9);
        Assert.Equal(180, GildedBroach.RelicPassiveCooldown);
    }

    [Fact]
    public void Might_Of_The_Minotaur_Is_Up_Only_Above_80_Percent_Health()
    {
        var (ctx, _) = Fight(Gem(GemColor.Ruby, 80), deaths: false);
        var aura = Ruby.AllNodes[0].Grants!;
        bool Up() => ctx.Player.Auras.HasAura(aura, ctx.CurrentTime);

        Assert.True(Up());
        Lose(ctx, 0.19);
        Assert.True(Up());
        Lose(ctx, 0.02);
        Assert.False(Up());
        ctx.HeroMember.Health.Restore(0.05 * ctx.HeroMember.Health.Max, ctx);
        Assert.True(Up());
    }

    [Fact]
    public void A_Fight_Without_Hits_Keeps_The_Hero_At_Full_Health_With_Every_Power_On()
    {
        var build = new CharacterBuild();
        foreach (var color in Enum.GetValues<GemColor>()) build.GemPower[color] = 1000;
        build.Relic1ItemId = GildedBroach.RelicItemId;
        var (ctx, _) = Fight(build);

        ctx.RunUntil(SimTime.FromSeconds(300));
        Assert.Equal(1.0, Share(ctx), 9);
        Assert.True(ctx.Player.Auras.HasAura(Ruby.AllNodes[5].Grants!, ctx.CurrentTime));
    }
}
