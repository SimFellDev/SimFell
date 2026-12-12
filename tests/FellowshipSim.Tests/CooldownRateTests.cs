using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class CooldownRateTests
{
    private static readonly AuraDef ThirtyHaste = AuraDef.Internal("test haste", 0, 1, StatModifier.Add(StatType.Haste, 0.3));

    private static Hero Fight(string name)
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = name, PrimaryStat = 1000 });
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        return hero;
    }

    [Fact]
    public void Multiplier_Sources_Add_And_Event_Horizon_Multiplies_Their_Sum()
    {
        var hero = Fight("Elarion");
        hero.Auras.Apply(ThirtyHaste, SimTime.Zero);
        var haste = 1.0 + hero.GetHaste(SimTime.Zero);
        hero.Auras.Apply(Chronoshift.Barrier, SimTime.Zero);
        hero.Auras.Apply(EventHorizon.Buff, SimTime.Zero);
        hero.Auras.Apply(FatedStrike.GloriousPurpose, SimTime.Zero);

        Assert.Equal(10.0 * haste, hero.CooldownRate(hero.GetAbility<SkystridersGrace>()!, SimTime.Zero), 9);
    }

    [Fact]
    public void Haste_On_A_Charge_Effect_Adds_Outside_The_Compound()
    {
        var hero = Fight("Elarion");
        hero.Auras.Apply(ThirtyHaste, SimTime.Zero);
        var haste = hero.GetHaste(SimTime.Zero);
        hero.Auras.Apply(EventHorizon.Buff, SimTime.Zero);

        Assert.Equal(1.0 + haste + haste, hero.CooldownRate(hero.GetAbility<HighwindArrow>()!, SimTime.Zero), 9);
    }

    [Fact]
    public void A_Static_Cooldown_And_A_Weapon_Ability_Run_Outside_Cooldown_Recovery()
    {
        var hero = Fight("Mara");
        hero.Auras.Apply(Chronoshift.Barrier, SimTime.Zero);

        Assert.Equal(1.0, hero.CooldownRate(hero.GetAbility<Kick>()!, SimTime.Zero));
        Assert.Equal(1.0, hero.CooldownRate(new Chronoshift(hero), SimTime.Zero));
    }

    private readonly record struct HeroAbilities(string Hero, string[] Abilities);

    private static readonly HeroAbilities[] OutsideCooldownRecovery =
    [
        new("Aeona", ["Revert Magic"]),
        new("Elarion", ["Shoot"]),
        new("Gunde", ["Jawbreaker", "Attack"]),
        new("Helena", ["Bash", "Attack"]),
        new("Mara", ["Kick", "Attack"]),
        new("Meiko", ["Stagger", "Attack"]),
        new("Rime", ["Brain Freeze"]),
        new("Sylvie", ["Cure Ailment"]),
        new("Tariq", ["Wild Swing"]),
        new("Vigour", ["Remove Magic"]),
        new("Xavian", ["Interrupt", "Attack"]),
    ];

    private static readonly string[] CommonOutsideCooldownRecovery =
    [
        "Revive", "Major Dispel", "Chickenize!", "Major Invisibility", "Bloodrite Fervor", "Conjure Portal", "Rejuvenate",
        "Restore Mana", "Obsidian Skin", "Sanctuary", "Anchor",
    ];

    [Fact]
    public void Warping_Burden_Leaves_Relics_Static_Cooldowns_Weapon_Abilities_And_Swings_At_Rate_1()
    {
        foreach (var (name, abilities) in OutsideCooldownRecovery)
        {
            var hero = Fight(name);
            hero.Auras.Apply(GreaterWarpstones.WarpingBurden, SimTime.Zero);
            foreach (var ability in abilities.Concat(CommonOutsideCooldownRecovery))
                Assert.Equal(1.0, hero.CooldownRate(hero.GetAbility(ability)!, SimTime.Zero));
            Assert.Equal(1.0, hero.CooldownRate(new Chronoshift(hero), SimTime.Zero));
        }
    }

    private static double SecondsAfterTrigger(Hero hero, Ability ability)
    {
        ability.TriggerCooldown(hero.SimContext!);
        return (hero.CooldownOf(ability).NextChargeAt - hero.SimContext!.CurrentTime).TotalSeconds;
    }

    [Theory]
    [InlineData("Aeona", "Revert Magic", 6)]
    [InlineData("Gunde", "Jawbreaker", 16)]
    [InlineData("Helena", "Bash", 12)]
    [InlineData("Mara", "Kick", 16)]
    [InlineData("Meiko", "Stagger", 12)]
    [InlineData("Rime", "Brain Freeze", 20)]
    [InlineData("Sylvie", "Cure Ailment", 6)]
    [InlineData("Vigour", "Remove Magic", 6)]
    [InlineData("Xavian", "Interrupt", 12)]
    [InlineData("Rime", "Anchor", 0.667)]
    public void Ultimatum_Leaves_A_Static_Cooldown_Unchanged(string name, string ability, double seconds)
    {
        var hero = Fight(name);
        DungeonAffix.ById(16)!.ApplyToHero(hero);

        Assert.Equal(seconds, SecondsAfterTrigger(hero, hero.GetAbility(ability)!), 3);
    }

    [Theory]
    [InlineData("Helena")]
    [InlineData("Meiko")]
    [InlineData("Xavian")]
    public void Taunt_Has_Cooldown_Reduction_And_Cooldown_Recovery(string name)
    {
        var hero = Fight(name);
        DungeonAffix.ById(16)!.ApplyToHero(hero);
        var taunt = hero.GetAbility("Taunt")!;
        Assert.Equal(2, taunt.MaxCharges);
        Assert.Equal(7.2, SecondsAfterTrigger(hero, taunt), 3);

        hero.Auras.Apply(GreaterWarpstones.WarpingBurden, SimTime.Zero);
        Assert.Equal(0.9, hero.CooldownRate(taunt, SimTime.Zero), 9);
    }

    [Theory]
    [InlineData("Elarion", 2.4)]
    [InlineData("Gunde", 1.0)]
    [InlineData("Helena", 2.5)]
    [InlineData("Mara", 1.5)]
    [InlineData("Meiko", 1.9)]
    [InlineData("Xavian", 3.0)]
    public void A_Swing_Takes_Its_Base_Over_Haste_With_No_Cooldown_Reduction(string name, double seconds)
    {
        var hero = Fight(name);
        hero.Auras.Apply(ThirtyHaste, SimTime.Zero);
        DungeonAffix.ById(16)!.ApplyToHero(hero);

        Assert.Equal(seconds / (1.0 + hero.GetHaste(SimTime.Zero)), SecondsAfterTrigger(hero, hero.GetAbility(name == "Elarion" ? "Shoot" : "Attack")!), 3);
    }

    [Fact]
    public void Twilight_Skybolt_Recharges_With_Haste_And_Cooldown_Reduction_And_No_Cooldown_Recovery()
    {
        var hero = Fight("Sylvie");
        hero.Auras.Apply(ThirtyHaste, SimTime.Zero);
        hero.Auras.Apply(GreaterWarpstones.WarpingBurden, SimTime.Zero);
        DungeonAffix.ById(16)!.ApplyToHero(hero);
        var haste = hero.GetHaste(SimTime.Zero);
        Assert.True(haste >= 0.3);
        var skybolt = new TwilightSkybolt(hero);

        Assert.Equal(1.0 + haste, hero.CooldownRate(skybolt, SimTime.Zero), 9);
        Assert.Equal(18.0 / (1.0 + haste), SecondsAfterTrigger(hero, skybolt), 3);
    }

    [Fact]
    public void A_Weapon_Ability_Has_Cooldown_Reduction_And_No_Haste()
    {
        var hero = Fight("Mara");
        hero.Auras.Apply(ThirtyHaste, SimTime.Zero);
        DungeonAffix.ById(16)!.ApplyToHero(hero);
        var strike = new FatedStrike(hero);

        Assert.Equal(1.0, hero.CooldownRate(strike, SimTime.Zero));
        Assert.Equal(0.9 * strike.Cooldown.TotalSeconds, SecondsAfterTrigger(hero, strike), 3);
    }

    [Fact]
    public void Warping_Burden_Slows_A_Cooldown_A_Hasted_Cooldown_And_A_Charge_By_0_1()
    {
        var hero = Fight("Elarion");
        hero.Auras.Apply(ThirtyHaste, SimTime.Zero);
        hero.Auras.Apply(GreaterWarpstones.WarpingBurden, SimTime.Zero);
        var haste = hero.GetHaste(SimTime.Zero);

        Assert.Equal(0.9, hero.CooldownRate(hero.GetAbility<SkystridersGrace>()!, SimTime.Zero), 9);
        Assert.Equal(1.0 + haste - 0.1, hero.CooldownRate(hero.GetAbility<HighwindArrow>()!, SimTime.Zero), 9);

        var tariq = Fight("Tariq");
        tariq.Auras.Apply(ThirtyHaste, SimTime.Zero);
        tariq.Auras.Apply(GreaterWarpstones.WarpingBurden, SimTime.Zero);
        Assert.Equal(0.9, tariq.CooldownRate(tariq.GetAbility<HeavyStrike>()!, SimTime.Zero), 9);

        var helena = Fight("Helena");
        helena.Auras.Apply(GreaterWarpstones.WarpingBurden, SimTime.Zero);
        Assert.Equal(0.9, helena.CooldownRate(helena.GetAbility("Taunt")!, SimTime.Zero), 9);
    }

    [Fact]
    public void Skylit_Grace_Counts_Each_Volley_Falling()
    {
        var hero = Fight("Elarion");
        var ctx = hero.SimContext!;
        var enemy = ctx.AddEnemy(100, 1, "Dummy", 1e12);
        new SkylitGrace().Bind(hero);
        var grace = hero.GetAbility<SkystridersGrace>()!;
        var starfall = hero.GetAbility<StarfallVolley>()!;

        starfall.Execute(ctx, enemy);
        Assert.Equal(1.0 + SkylitGrace.Acceleration, hero.CooldownRate(grace, ctx.CurrentTime), 9);

        ctx.RunUntil(SimTime.FromSeconds(4));
        starfall.Execute(ctx, enemy);
        Assert.Equal(2, starfall.ActiveCount);
        Assert.Equal(1.0 + 2 * SkylitGrace.Acceleration, hero.CooldownRate(grace, ctx.CurrentTime), 9);

        ctx.RunUntil(SimTime.FromSeconds(9));
        Assert.Equal(1, starfall.ActiveCount);
        Assert.Equal(1.0 + SkylitGrace.Acceleration, hero.CooldownRate(grace, ctx.CurrentTime), 9);

        ctx.RunUntil(SimTime.FromSeconds(13));
        Assert.Equal(0, starfall.ActiveCount);
        Assert.Equal(1.0, hero.CooldownRate(grace, ctx.CurrentTime));
    }

    [Fact]
    public void A_Slavebind_Totem_Death_Gives_Breaker_Of_Chains_For_12_Seconds()
    {
        var hero = Fight("Mara");
        var ctx = hero.SimContext!;
        var other = ctx.AddEnemy(100, 1, "Dummy", 1e12);
        var totem = ctx.AddEnemy(101, 1, BreakerOfChains.CreatureName, 1e12);
        var ward = hero.GetAbility<ShadowWard>()!;

        ctx.RemoveEnemy(other, defeated: true);
        Assert.Equal(1.0, hero.CooldownRate(ward, ctx.CurrentTime));

        ctx.RemoveEnemy(totem, defeated: true);
        Assert.Equal(1.3, hero.CooldownRate(ward, ctx.CurrentTime), 9);
        Assert.Equal(1.0, hero.CooldownRate(ward, ctx.CurrentTime + SimTime.FromSeconds(13)));
    }

    [Fact]
    public void Kill_Em_All_Adds_Its_Effect_Record_Value_Outside_Cooldown_Recovery()
    {
        var hero = Fight("Tariq");
        new KillEmAll().Bind(hero);
        hero.Auras.Apply(KillEmAll.Buff, SimTime.Zero);
        hero.Auras.Apply(FatedStrike.GloriousPurpose, SimTime.Zero);

        Assert.Equal(3.0 + 1.6, hero.CooldownRate(hero.GetAbility<HeavyStrike>()!, SimTime.Zero), 9);
    }
}
