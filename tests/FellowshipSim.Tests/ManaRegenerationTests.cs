using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>A hero's passive Mana regeneration (<see cref="ManaRegeneration"/>), at the healers' record values.</summary>
public class ManaRegenerationTests
{
    /// <summary>A hero of Sylvie's record with a Mana of 1440 at 0 and no ability.</summary>
    private sealed class ManaHero : Hero
    {
        public static readonly ResourceDef Mana = new("Mana", Max: 1440);

        public override GameHeroRecord Record => GameHeroData.ByName("Sylvie")!;
        public override IReadOnlyList<TalentSlot> TalentTreeSlots => [];
        public override MainStat MainStat => MainStat.Intellect;
        public override void Initialize() => AddResource(Mana);
        public override void ResetForIteration() => ResetCombatState();
    }

    // Game data: hero 14 Sylvie, base attributes ManaRegenRate 0.0005, ManaRegenTickTime 0.1,
    // OutOfCombatManaRegenRate 0.0036, OutOfCombatManaRegenTickTime 0.1 (Vigour and Aeona have the same).
    private static (SimulationContext Ctx, ManaHero Hero, ManaRegeneration Regen) Fight()
    {
        var hero = new ManaHero();
        hero.Initialize();
        var ctx = new SimulationContext(hero);
        var regen = new ManaRegeneration(hero, ManaHero.Mana, 0.0005, 0.1, 0.0036, 0.1);
        return (ctx, hero, regen);
    }

    [Fact]
    public void In_Combat_It_Is_A_Share_Of_Max_Mana_Each_Tick()
    {
        var (ctx, _, regen) = Fight();
        ctx.AddEnemy(1, 1, "Enemy");
        // 1440 x 0.0005 / 0.1 = 7.2 a second.
        Assert.Equal(7.2, regen.PerSecond(ctx), 9);
    }

    [Fact]
    public void Out_Of_Combat_It_Is_The_Out_Of_Combat_Share()
    {
        var (ctx, _, regen) = Fight();
        // No enemy in combat: 1440 x 0.0036 / 0.1 = 51.84 a second.
        Assert.Equal(51.84, regen.PerSecond(ctx), 9);
    }

    [Fact]
    public void Spirit_Of_Heroism_And_A_Multiplier_Scale_It()
    {
        var (ctx, hero, regen) = Fight();
        ctx.AddEnemy(1, 1, "Enemy");
        hero.Auras.Apply(hero.SpiritOfHeroismAura, SimTime.Zero);
        // x 6 (ManaRegenRate x 3, ManaRegenTickTime x 0.5): 43.2.
        Assert.Equal(43.2, regen.PerSecond(ctx), 9);
        regen.Multipliers.Add(_ => 1.5);
        Assert.Equal(64.8, regen.PerSecond(ctx), 9);
    }

    [Fact]
    public void Its_Ticks_Give_The_Mana_Of_Each_Tick()
    {
        var (ctx, hero, regen) = Fight();
        ctx.AddEnemy(1, 1, "Enemy");
        regen.Start(ctx);
        // 100 ticks of 0.72 in 10 s.
        ctx.RunUntil(SimTime.FromSeconds(10));
        Assert.Equal(72.0, hero.ResourceAmount(ManaHero.Mana), 6);
    }
}
