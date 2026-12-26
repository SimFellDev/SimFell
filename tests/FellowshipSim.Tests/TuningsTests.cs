using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Tests;

public class TuningsTests
{
    private const int WardEffectId = 9_000_001;

    private const int GuardEffectId = 9_000_002;

    private const int SpiritEffectId = 9_000_003;

    private const int RacingHeroes = 64;

    private static class Constants
    {
        public static readonly double[] AmountByRank = [1, 2, 3, 4];
    }

    private sealed class FocusTuning : RecordTuning
    {
        public double DamagePerCast { get; internal set; } = 10;
        public double Seconds { get; internal set; } = 12;
        public int MaxStacks { get; internal set; } = 3;
        public double Haste { get; internal set; } = 0.1;
        public IReadOnlyList<double> AmountByRank { get; internal set; } = Constants.AmountByRank;
    }

    private sealed class KeeperTuning : RecordTuning
    {
        public double MaxMana { get; internal set; } = 1000;
        public double SpiritSeconds { get; internal set; } = 20;
        public double GuardMultiplier { get; internal set; } = 0.9;
    }

    private static readonly AuraDef Ward = AuraDef.Tuned(t => AuraDef.Effect("Test Ward", WardEffectId, t.Of<FocusTuning>().Seconds,
        t.Of<FocusTuning>().MaxStacks, StatModifier.Add(StatType.Haste, t.Of<FocusTuning>().Haste)));

    private static readonly AuraDef Guard = AuraDef.Tuned(t => AuraDef.Effect("Test Guard", GuardEffectId,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<KeeperTuning>().GuardMultiplier)));

    private sealed class Focus : Talent
    {
        public override string Name => "Focus";
        public override int Id => 0;

        public FocusTuning Tuned => field ??= Tunings.Of<FocusTuning>();

        public override void Bind(Hero hero) => hero.OnCastCompleted += (_, target, now) =>
        {
            hero.Auras.Apply(Ward, now);
            hero.SimContext!.ApplyDamage(hero, target, Tuned.DamagePerCast, WardEffectId, TallyName.Of("Focus"), canCrit: false, 0.0, 1.0);
        };
    }

    private sealed class Keeper : Hero
    {
        public static readonly ResourceDef Mana = new("Mana", Max: 1000, Initial: 1000);

        private static readonly AuraDef Spirit = AuraDef.Tuned(t => AuraDef.Effect("Test Spirit", SpiritEffectId, t.Of<KeeperTuning>().SpiritSeconds));

        public KeeperTuning Tuned => field ??= Tunings.Of<KeeperTuning>();

        public ManaRegeneration Regeneration { get; private set; } = null!;

        public override GameHeroRecord Record => GameHeroData.ByName("Aeona")!;

        public override IReadOnlyList<TalentSlot> TalentTreeSlots => [];

        public override MainStat MainStat => MainStat.Intellect;

        public override AuraDef SpiritOfHeroismAura => Spirit;

        public override void Initialize()
        {
            Regeneration = new ManaRegeneration(this, Mana, 0.01, 1, 0.01, 1);
            AddResource(Mana, Tuned.MaxMana);
            PassiveAuras.Add(Guard);
        }

        public override void ResetForIteration() => ResetCombatState();
    }

    private static Tunings Focused(Action<FocusTuning> change)
    {
        var copies = new TuningCopies();
        change(copies.Of<FocusTuning>());
        return copies.ToTunings();
    }

    private static Keeper NewKeeper(Action<KeeperTuning>? change = null)
    {
        var copies = new TuningCopies();
        if (change != null) change(copies.Of<KeeperTuning>());
        var hero = new Keeper { Tunings = copies.ToTunings() };
        hero.Initialize();
        return hero;
    }

    private static CharacterBuild RimeBuild() => new() { Hero = "Rime", PrimaryStat = 1000, Stamina = 500 };

    private static Hero FocusedRime(Tunings tunings)
    {
        var hero = HeroImporter.Import(RimeBuild(), tunings);
        new Focus { Tunings = hero.Tunings }.Bind(hero);
        return hero;
    }

    private static double Dps(Func<Hero> newHero) =>
        new MonteCarloSimulator(newHero, AplParser.ParseScript("actions=/frost_bolt")).Run(SimTime.FromSeconds(30), 16, degreeOfParallelism: 4).MeanDps;

    private static void AssertCompiled()
    {
        var compiled = Tunings.Default.Of<FocusTuning>();
        Assert.Equal(10, compiled.DamagePerCast);
        Assert.Equal(12, compiled.Seconds);
        Assert.Equal(3, compiled.MaxStacks);
        Assert.Equal(0.1, compiled.Haste);
        Assert.Equal([1, 2, 3, 4], compiled.AmountByRank);
        Assert.Equal(12, Ward.Duration.TotalSeconds);
        Assert.Equal(3, Ward.MaxStacks);
        Assert.Equal(0.1, Assert.Single(Ward.Modifiers).Value, 12);
    }

    [Fact]
    public void An_Override_Changes_The_Sims_Copy_And_No_Compiled_Value()
    {
        var before = Dps(() => FocusedRime(Tunings.Default));
        var reads = 0;
        var changed = Dps(() =>
        {
            var hero = FocusedRime(Focused(tuning =>
            {
                tuning.DamagePerCast = 100_000;
                tuning.Haste = 0.5;
                tuning.AmountByRank = [9, 9, 9, 9];
            }));
            hero.OnCastCompleted += (_, _, _) =>
            {
                AssertCompiled();
                Interlocked.Increment(ref reads);
            };
            return hero;
        });
        Assert.True(reads > 0);
        Assert.True(changed > 2 * before);
        AssertCompiled();
        Assert.Equal(before, Dps(() => FocusedRime(Tunings.Default)));
    }

    [Fact]
    public void A_Record_With_No_Override_Is_The_Compiled_Object()
    {
        var compiled = Tunings.Default.Of<FocusTuning>();
        Assert.Same(compiled, Tunings.Default.Of<FocusTuning>());
        var tunings = Focused(tuning => tuning.Seconds = 30);
        Assert.NotSame(compiled, tunings.Of<FocusTuning>());
        Assert.Same(tunings.Of<FocusTuning>(), tunings.Of<FocusTuning>());
        Assert.Same(Tunings.Default.Of<KeeperTuning>(), tunings.Of<KeeperTuning>());
        Assert.Same(Guard, Tunings.Default.Aura(Guard));
        Assert.Same(Tunings.Default, new TuningCopies().ToTunings());
    }

    [Fact]
    public void Heroes_Built_At_The_Same_Time_Keep_Their_Own_Numbers()
    {
        Parallel.For(0, RacingHeroes, new ParallelOptions { MaxDegreeOfParallelism = 8 }, index =>
        {
            var hero = FocusedRime(index % 2 == 0 ? Tunings.Default : Focused(tuning => tuning.Seconds = 100 + index));
            var expected = index % 2 == 0 ? 12 : 100 + index;
            var ctx = new SimulationContext(hero);
            for (var round = 0; round < 100; round++)
            {
                Assert.Equal(expected, hero.Tunings.Of<FocusTuning>().Seconds);
                Assert.Equal(expected, hero.Auras.Apply(Ward, ctx.CurrentTime).Duration.TotalSeconds);
                hero.Auras.Remove(Ward, ctx.CurrentTime);
            }
        });
        AssertCompiled();
    }

    [Fact]
    public void A_Tuned_Aura_On_The_Hero_A_Member_And_An_Enemy_Has_The_Sims_Numbers_And_Its_Static_Handle()
    {
        var hero = FocusedRime(Focused(tuning => (tuning.Seconds, tuning.MaxStacks, tuning.Haste) = (30, 5, 0.25)));
        var ctx = new SimulationContext(hero);
        ctx.MakeParty([new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700)]);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        foreach (var auras in new[] { hero.Auras, ctx.Party[1].Actor.Auras, enemy.Auras })
        {
            var applied = auras.Apply(Ward, ctx.CurrentTime, stacks: 9);
            Assert.Equal(30, applied.Duration.TotalSeconds);
            Assert.Equal(5, applied.Stacks);
            Assert.Equal(0.25, Assert.Single(applied.Modifiers).Value, 12);
            Assert.Same(applied, auras.Get(Ward, ctx.CurrentTime));
            Assert.Equal(5, auras.GetStacks(Ward, ctx.CurrentTime));
            Assert.True(auras.HasAura(Ward, ctx.CurrentTime));
            Assert.Same(applied, auras.Apply(Ward, ctx.CurrentTime));
            auras.Remove(Ward, ctx.CurrentTime);
            Assert.False(auras.HasAura(Ward, ctx.CurrentTime));
        }
        Assert.Same(hero.Tunings.Aura(Ward), hero.Tunings.Aura(Ward));
        AssertCompiled();
    }

    [Fact]
    public void A_Changed_Copy_Of_A_Tuned_Aura_Keeps_Its_Given_Duration()
    {
        var hero = FocusedRime(Focused(tuning => (tuning.Seconds, tuning.MaxStacks) = (30, 5)));
        var now = new SimulationContext(hero).CurrentTime;
        var applied = hero.Auras.Apply(hero.Tunings.Aura(Ward).WithDuration(7), now);
        Assert.Equal(7, applied.Duration.TotalSeconds);
        Assert.Equal(5, applied.MaxStacks);
        Assert.Same(applied, hero.Auras.Get(Ward, now));
        Assert.Equal(7, hero.Auras.Apply(Ward.WithDuration(7), now).Duration.TotalSeconds);
    }

    [Fact]
    public void Tunings_Set_After_A_Read_Or_Twice_Are_An_Error()
    {
        var tunings = Focused(tuning => tuning.Seconds = 30);
        var hero = new Rime();
        _ = new FrostBolt(hero).Tunings;
        Assert.Throws<InvalidOperationException>(() => hero.Tunings = tunings);
        var talent = new Focus();
        Assert.Equal(12, talent.Tuned.Seconds);
        Assert.Throws<InvalidOperationException>(() => talent.Tunings = tunings);
        var set = new Focus { Tunings = tunings };
        Assert.Throws<InvalidOperationException>(() => set.Tunings = Tunings.Default);
        Assert.Equal(30, set.Tuned.Seconds);
    }

    public static TheoryData<string> HeroNames => [.. Catalog.Heroes.Keys];

    [Theory]
    [MemberData(nameof(HeroNames))]
    public void Every_Record_Of_A_Build_Has_The_Heros_Tunings(string heroName)
    {
        var tunings = Focused(tuning => tuning.Seconds = 30);
        foreach (var weapon in Catalog.AllWeapons)
        {
            var hero = HeroImporter.Import(new CharacterBuild
            {
                Hero = heroName, PrimaryStat = 1000, Stamina = 500, WeaponAbilityId = weapon.WeaponAbilityId,
                Talents = [.. Catalog.CreateHero(heroName).TalentTreeSlots.Select(slot => slot.TalentId)],
                Augmentations = [.. Catalog.AllAugmentations.Select(augmentation => new BuildEntry(augmentation.Id))],
                Glyphs = [.. Catalog.AllGlyphs.Select(glyph => new BuildEntry(glyph.Id))],
                LegendaryItemIds = [.. Catalog.Legendaries(heroName).Select(legendary => legendary.ItemIds[0])],
                Relic1ItemId = Catalog.AllRelicItems.First().Id, Relic2ItemId = Catalog.AllRelicItems.Last().Id,
            }, tunings);
            Assert.Same(tunings, hero.Tunings);
            Assert.Same(tunings, hero.EquippedWeapon!.Tunings);
            Assert.All(hero.Abilities, ability => Assert.Same(tunings, ability.Tunings));
            Assert.NotEmpty(hero.Talents);
            Assert.All(hero.Talents, talent => Assert.Same(tunings, talent.Tunings));
            Assert.Equal(Catalog.AllAugmentations.Count(), hero.Augmentations.Count);
            Assert.All(hero.Augmentations, augmentation => Assert.Same(tunings, augmentation.Tunings));
            Assert.Equal(Catalog.AllGlyphs.Count(), hero.Glyphs.Count);
            Assert.All(hero.Glyphs, glyph => Assert.Same(tunings, glyph.Tunings));
            Assert.Equal(Catalog.Legendaries(heroName).Count(), hero.Legendaries.Count);
            Assert.All(hero.Legendaries, legendary => Assert.Same(tunings, legendary.Tunings));
            Assert.Equal(2, hero.RelicPassives.Count());
            Assert.All(hero.RelicPassives, relic => Assert.Same(tunings, relic.Tunings));
        }
    }

    [Fact]
    public void A_Tuned_Maximum_Is_That_Of_The_Resource_And_Of_Its_Regeneration()
    {
        var compiled = NewKeeper();
        var raised = NewKeeper(tuning => tuning.MaxMana = 2000);
        var lowered = NewKeeper(tuning => tuning.MaxMana = 400);
        Assert.Equal(10, compiled.Regeneration.PerTick(new SimulationContext(compiled)), 9);
        Assert.Equal(20, raised.Regeneration.PerTick(new SimulationContext(raised)), 9);
        Assert.Equal(1000, raised.ResourceAmount(Keeper.Mana));
        Assert.Equal(400, lowered.ResourceAmount(Keeper.Mana));
    }

    [Fact]
    public void Spirit_Of_Heroism_Has_Its_Tuned_Duration_And_The_Bonus()
    {
        var hero = NewKeeper(tuning => tuning.SpiritSeconds = 40);
        hero.SpiritOfHeroismDurationBonus = 5;
        var ctx = new SimulationContext(hero);
        hero.ActivateSpiritOfHeroism(ctx);
        Assert.Equal(45, hero.Auras.Get(hero.SpiritOfHeroismAura, ctx.CurrentTime)!.Duration.TotalSeconds);
    }

    [Theory]
    [InlineData(0.9)]
    [InlineData(0.5)]
    public void A_Passive_Aura_Stays_On_A_Dead_Hero(double multiplier)
    {
        var hero = NewKeeper(tuning => tuning.GuardMultiplier = multiplier);
        var ctx = new SimulationContext(hero);
        hero.ResetForIteration();
        hero.Auras.Apply(Ward, ctx.CurrentTime);
        ctx.Kill(ctx.HeroMember);
        Assert.True(ctx.HeroMember.Health.IsDead);
        Assert.False(hero.Auras.HasAura(Ward, ctx.CurrentTime));
        Assert.Equal(multiplier, Assert.Single(hero.Auras.Get(Guard, ctx.CurrentTime)!.Modifiers).Value, 12);
    }

    [Fact]
    public void Every_Declared_Tuned_Aura_Is_The_Definition_Its_Handle_Retunes()
    {
        static bool IsLost(AuraDef aura) => aura.Retuned is { } retuned && !ReferenceEquals(retuned.Compiled, aura);
        Assert.False(IsLost(Ward));
        Assert.True(IsLost(Ward with { IsProc = true }));
        Assert.DoesNotContain(AuraDef.DeclaredOn(typeof(AuraDef).Assembly.GetTypes()), IsLost);
    }

    private sealed class ToughnessTuning
    {
        public sealed class Tuning : RecordTuning;
    }

    private sealed class NotingHero : Hero
    {
        public override GameHeroRecord Record => GameHeroData.ByName("Helena")!;

        public override IReadOnlyList<TalentSlot> TalentTreeSlots => [];

        public override MainStat MainStat => MainStat.Strength;

        public override void Initialize() => Tunings.NoteRecord(typeof(ToughnessTuning));

        public override void ResetForIteration() => ResetCombatState();
    }

    [Fact]
    public void A_Record_A_Hero_Notes_In_Initialize_Is_In_Every_Build_Of_The_Hero_And_One_It_Reads_Alone_Is_Not()
    {
        var hero = new NotingHero { Tunings = Tunings.Of(EngineOverrides.None.WithEveryRecord()) };
        Assert.False(hero.Tunings.HasRecord(typeof(ToughnessTuning)));
        hero.Initialize();
        _ = hero.Tunings.Of<ToughnessTuning.Tuning>();
        _ = hero.Tunings.Of<HarrowingIce.Tuning>();
        Assert.True(hero.Tunings.HasRecord(typeof(ToughnessTuning)));
        Assert.True(hero.Tunings.HasRecord(typeof(NotingHero)));
        Assert.False(hero.Tunings.HasRecord(typeof(HarrowingIce)));

        var plain = new NotingHero { Tunings = Tunings.Default };
        plain.Initialize();
        Assert.False(Tunings.Default.HasRecord(typeof(ToughnessTuning)));
    }
}
