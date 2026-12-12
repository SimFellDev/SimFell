using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class ManaRegenerationTests
{
    private sealed class ManaHero : Hero
    {
        public static readonly ResourceDef Mana = new("Mana", Max: 1440);

        public override GameHeroRecord Record => GameHeroData.ByName("Sylvie")!;
        public override IReadOnlyList<TalentSlot> TalentTreeSlots => [];
        public override MainStat MainStat => MainStat.Intellect;
        public override void Initialize() => AddResource(Mana);
        public override void ResetForIteration() => ResetCombatState();
    }

    private readonly record struct FightSetup(SimulationContext Ctx, ManaHero Hero, ManaRegeneration Regen);

    private static FightSetup Fight()
    {
        var hero = new ManaHero();
        hero.Initialize();
        var ctx = new SimulationContext(hero);
        var regen = new ManaRegeneration(hero, ManaHero.Mana, 0.0005, 0.1, 0.0036, 0.1);
        return new(ctx, hero, regen);
    }

    [Fact]
    public void In_Combat_It_Is_A_Share_Of_Max_Mana_Each_Tick()
    {
        var (ctx, _, regen) = Fight();
        ctx.AddEnemy(1, 1, "Enemy");
        Assert.Equal(7.2, regen.PerSecond(ctx), 9);
    }

    [Fact]
    public void Out_Of_Combat_It_Is_The_Out_Of_Combat_Share()
    {
        var (ctx, _, regen) = Fight();
        Assert.Equal(51.84, regen.PerSecond(ctx), 9);
    }

    [Fact]
    public void Spirit_Of_Heroism_And_A_Multiplier_Scale_It()
    {
        var (ctx, hero, regen) = Fight();
        ctx.AddEnemy(1, 1, "Enemy");
        hero.Auras.Apply(hero.SpiritOfHeroismAura, SimTime.Zero);
        Assert.Equal(32.4, regen.PerSecond(ctx), 9);
        regen.Multipliers.Add(_ => 1.5);
        Assert.Equal(48.6, regen.PerSecond(ctx), 9);
    }

    [Fact]
    public void Its_Ticks_Give_The_Mana_Of_Each_Tick()
    {
        var (ctx, hero, regen) = Fight();
        ctx.AddEnemy(1, 1, "Enemy");
        regen.Start(ctx);
        ctx.RunUntil(SimTime.FromSeconds(10));
        Assert.Equal(72.0, hero.ResourceAmount(ManaHero.Mana), 6);
    }
}
