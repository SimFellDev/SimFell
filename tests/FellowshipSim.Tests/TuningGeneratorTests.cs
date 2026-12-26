using System.Reflection;
using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Generators;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace FellowshipSim.Tests;

public class TuningGeneratorTests
{
    private const string Members = "public Tuning Tuned => field ??= Tunings.Of<Tuning>();";

    private static readonly SampleSource[] Samples =
    [
        new("IceLance.g.cs", $$"""
            namespace FellowshipSim.Core.Heroes.Sample.Abilities;
            partial class IceLance
            {
                public const int AbilityId = 900;
                public const string AbilityName = "Lance of Ice";
                public const double AbilityCastTime = 1.5;
                public const int AbilityDuration = 8;
                public static class Constants
                {
                    public const int Duration = 4;
                    public const double DamageMultiplier = 1.25;
                    public const double Coefficient = 2.5;
                    public const int ResourceGain = 3;
                    public const double Unread = 7;
                    public static readonly double[] BonusByRank = [0.1, 0.2, 0.3, 0.4];
                }
                public sealed partial class Tuning : RecordTuning
                {
                    public double AbilityDuration { get; internal set; } = IceLance.AbilityDuration;
                    public double Duration { get; internal set; } = Constants.Duration;
                    public double DamageMultiplier { get; internal set; } = Constants.DamageMultiplier;
                    public double Coefficient { get; internal set; } = Constants.Coefficient;
                    public double ResourceGain { get; internal set; } = Constants.ResourceGain;
                    public double Unread { get; internal set; } = Constants.Unread;
                    public IReadOnlyList<double> BonusByRank { get; internal set; } = Constants.BonusByRank;
                }
                {{Members}}
            }
            """),
        new("IceLance.cs", """
            namespace FellowshipSim.Core.Heroes.Sample.Abilities;
            public partial class IceLance(Hero owner) : Ability(owner, AbilityId, AbilityName)
            {
                public const int SlowEffectId = 17;
                public const int SlowTalentIds = 18;
                public const int SlowStacks = 2;
                public const int SlowDelay = 3;
                public const string SlowName = "Slow";
                private const double SlowFraction = 0.5, SlowSeconds = -6;

                public double Total => Tuned.AbilityDuration + Tuned.Duration + Tuned.DamageMultiplier + Tuned.Coefficient + Tuned.BonusByRank[0]
                    + Tuned.SlowStacks + Tuned.SlowFraction + Tuned.SlowDelay;

                public double Seconds(Tuning? tuning) => tuning?.SlowSeconds ?? 0;

                public override void Execute(SimulationContext ctx, EnemyTarget target) { }
            }
            """),
        new("GlacialLance.g.cs", """
            namespace FellowshipSim.Core.Heroes.Sample.Abilities;
            partial class GlacialLance
            {
                public new const int AbilityId = 901;
                public new static class Constants { public const int ResourceGain = 5; }
                public new sealed partial class Tuning : RecordTuning { public double ResourceGain { get; internal set; } = Constants.ResourceGain; }
                public new Tuning Tuned => field ??= Tunings.Of<Tuning>();
            }
            """),
        new("GlacialLance.cs", """
            namespace FellowshipSim.Core.Heroes.Sample.Abilities;
            public partial class GlacialLance(Hero owner) : IceLance(owner)
            {
                public double Gain => Tuned.ResourceGain;
                public double BaseGain => Owner.Tunings.Of<IceLance.Tuning>().ResourceGain;
            }
            """),
        new("Shard.cs", $$"""
            namespace FellowshipSim.Core.Heroes.Sample.Talents;
            public partial class Shard : Talent
            {
                private const int HitCount = 4;
                public const double Fraction = 0.25;
                public sealed partial class Tuning : RecordTuning { public double Fraction { get; internal set; } = Shard.Fraction; }
                {{Members}}
                public override string Name => "Shard of Ice";
                public override int Id => 902;
                public override void Bind(Hero hero) => hero.OnCastCompleted += (_, _, _) => hero.GlobalCooldownSeconds = Tuned.HitCount * Tuned.Fraction;
            }
            """),
        new("Pool.cs", $$"""
            namespace FellowshipSim.Core.Customization.Legendaries;
            public partial class Pool
            {
                public const double Fraction = 0.75;
                public sealed partial class Tuning : RecordTuning;
                public double Read(Tunings tunings) => tunings.Of<Tuning>().Fraction;
            }
            """),
    ];

    private readonly record struct Generated(Compilation Compilation, IReadOnlyList<Diagnostic> Diagnostics, string Tunings, string Table);

    private readonly record struct Row(OverrideKind Kind, string Record, string? Name, string Slug, double Default, bool IsWhole, bool IsByRank);

    private readonly record struct Change(Type Tuning, PropertyInfo Property);

    private static Generated Generate(params SampleSource[] sources)
    {
        var driver = CSharpGeneratorDriver.Create([new TuningGenerator().AsSourceGenerator()], parseOptions: SampleCompilation.Parsing)
            .RunGeneratorsAndUpdateCompilation(SampleCompilation.Of(sources), out var compilation, out var diagnostics);
        var written = driver.GetRunResult().GeneratedTrees.ToDictionary(tree => Path.GetFileName(tree.FilePath), tree => tree.ToString());
        return new Generated(compilation, diagnostics, written["Tuning.g.cs"], written["TunedValues.g.cs"]);
    }

    private static Assembly SampleAssembly()
    {
        var generated = Generate(Samples);
        Assert.Empty(generated.Diagnostics);
        return SampleCompilation.Load(generated.Compilation);
    }

    private static IReadOnlyList<TunedValue> TableOf(Assembly assembly) =>
        (IReadOnlyList<TunedValue>)assembly.GetType(typeof(TunedValues).FullName!)!.GetProperty(nameof(TunedValues.All))!.GetValue(null)!;

    private static Row RowOf(TunedValue value) =>
        new(value.Kind, value.Record.Name, value.RecordName, value.Slug, value.Defaults[0], value.IsWhole, value.IsByRank);

    private static RecordTuning TuningOf(object holder, Type tuning) =>
        (RecordTuning)holder.GetType().GetMethod(nameof(Tunings.Of), 1, [])!.MakeGenericMethod(tuning).Invoke(holder, null)!;

    private static double[] NumbersOf(object? value) => value is IEnumerable<double> numbers ? [.. numbers] : [Convert.ToDouble(value)];

    private static Change ChangeOf(TunedValue value, double amount)
    {
        var tuning = value.Record.GetNestedType("Tuning")!;
        var copies = new TuningCopies();
        value.Replace(copies, amount);
        var compiled = TuningOf(Tunings.Default, tuning);
        var changed = TuningOf(copies, tuning);
        var property = Assert.Single(tuning.GetProperties(), found => !NumbersOf(found.GetValue(compiled)).SequenceEqual(NumbersOf(found.GetValue(changed))));
        Assert.All(NumbersOf(property.GetValue(changed)), number => Assert.Equal(amount, number));
        return new Change(tuning, property);
    }

    private static double[] ConstantOf(Type tuning, string name)
    {
        const BindingFlags Declared = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var record = tuning.DeclaringType!;
        var field = record.GetField(name, Declared) ?? record.GetNestedType("Constants", Declared)!.GetField(name, Declared)!;
        return NumbersOf(field.GetValue(null));
    }

    private static void AssertTable(IReadOnlyList<TunedValue> table)
    {
        Assert.Equal(table.Count, table.DistinctBy(value => $"{value.Record.FullName}.{value.Slug}").Count());
        foreach (var value in table)
        {
            var (tuning, property) = ChangeOf(value, 1234);
            Assert.Equal(ConstantOf(tuning, property.Name), value.Defaults);
            Assert.Equal(value.IsWhole, property.PropertyType == typeof(int));
            Assert.Equal(value.IsByRank, property.PropertyType == typeof(IReadOnlyList<double>));
        }
    }

    [Fact]
    public void The_Table_Has_Each_Value_That_Code_Reads()
    {
        var rows = TableOf(SampleAssembly()).Select(RowOf);
        Assert.Equal(
        [
            new Row(OverrideKind.Legendary, "Pool", null, "fraction", 0.75, false, false),
            new Row(OverrideKind.Ability, "GlacialLance", "Lance of Ice", "resource_gain", 5, false, false),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "bonus", 0.1, false, true),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "damage_multiplier_constant", 1.25, false, false),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "duration", 8, false, false),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "duration_constant", 4, false, false),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "resource_gain", 3, false, false),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "slow_delay", 3, false, false),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "slow_fraction", 0.5, false, false),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "slow_seconds", -6, false, false),
            new Row(OverrideKind.Ability, "IceLance", "Lance of Ice", "slow_stacks", 2, true, false),
            new Row(OverrideKind.Talent, "Shard", "Shard of Ice", "fraction", 0.25, false, false),
            new Row(OverrideKind.Talent, "Shard", "Shard of Ice", "hit_count", 4, true, false),
        ], rows);
    }

    [Fact]
    public void A_Hand_Written_Number_Is_A_Tuning_Value_And_An_Id_Or_A_Declared_Property_Is_Not()
    {
        var generated = Generate(Samples);
        Assert.Contains("public int SlowStacks { get; internal set; } = IceLance.SlowStacks;", generated.Tunings);
        Assert.Contains("public double SlowDelay { get; internal set; } = IceLance.SlowDelay;", generated.Tunings);
        Assert.Contains("public double SlowSeconds { get; internal set; } = IceLance.SlowSeconds;", generated.Tunings);
        Assert.Contains("public int HitCount { get; internal set; } = Shard.HitCount;", generated.Tunings);
        Assert.Contains("public double Fraction { get; internal set; } = Pool.Fraction;", generated.Tunings);
        Assert.DoesNotContain("Shard.Fraction", generated.Tunings);
        Assert.DoesNotContain("Id", generated.Tunings);
        Assert.DoesNotContain("SlowName", generated.Tunings);
        Assert.DoesNotContain("AbilityDuration", generated.Tunings);
    }

    [Fact]
    public void The_Hand_Written_Values_Need_No_Generated_Half()
    {
        var withHalves = Generate(Samples);
        var alone = Generate([.. Samples.Where(source => !source.Path.EndsWith(".g.cs"))]);
        Assert.Equal(withHalves.Tunings, alone.Tunings);
    }

    [Fact]
    public void A_Class_With_No_Tuning_Outside_The_Record_Folders_Has_No_Values()
    {
        var generated = Generate(new SampleSource("Clock.cs", "namespace FellowshipSim.Core.Engine; public partial class Clock { public const int Ticks = 3; }"));
        Assert.DoesNotContain("Clock", generated.Tunings);
        Assert.DoesNotContain("Value0", generated.Table);
    }

    [Fact]
    public void Two_Values_With_One_Name_Are_An_Error()
    {
        var generated = Generate(new SampleSource("Shard.cs", $$"""
            namespace FellowshipSim.Core.Heroes.Sample.Talents;
            public abstract partial class Shard : Talent
            {
                public const double Bonus = 1;
                public sealed partial class Tuning : RecordTuning { public IReadOnlyList<double> BonusByRank { get; internal set; } = [1, 2]; }
                {{Members}}
                public double Total => Tuned.Bonus + Tuned.BonusByRank[0];
            }
            """));
        Assert.Equal(TuningGenerator.SharedSlugId, Assert.Single(generated.Diagnostics).Id);
    }

    [Fact]
    public void Each_Row_Of_The_Samples_Sets_One_Value_And_Starts_At_Its_Constant() => AssertTable(TableOf(SampleAssembly()));

    [Fact]
    public void Each_Row_Of_The_Game_Sets_One_Value_And_Starts_At_Its_Constant() => AssertTable(TunedValues.All);

    [Fact]
    public void Each_Tuning_Value_Of_The_Game_Starts_At_Its_Constant()
    {
        var tunings = typeof(Hero).Assembly.GetTypes().Where(type => type.BaseType == typeof(RecordTuning)).ToList();
        Assert.NotEmpty(tunings);
        foreach (var tuning in tunings)
        {
            var compiled = TuningOf(Tunings.Default, tuning);
            Assert.All(tuning.GetProperties(), property => Assert.Equal(ConstantOf(tuning, property.Name), NumbersOf(property.GetValue(compiled))));
        }
    }

    [Theory]
    [InlineData("ice_lance", "slow_stacks", 4.0, 4)]
    [InlineData("icelance", "slow_stacks", 4.0, 4)]
    [InlineData("lance_of_ice", "slow_stacks", 4.0, 4)]
    [InlineData("ice_lance", "slow_stacks", 4.5, 2)]
    [InlineData("ice_lance", "slow_stacks", -1.0, 2)]
    [InlineData("ice_lance", "slow_stacks", 1e12, 2)]
    [InlineData("ice_lance", "unread", 4.0, 2)]
    [InlineData("frost_bolt", "slow_stacks", 4.0, 2)]
    public void An_Override_Sets_The_Value_Its_Record_And_Name_Give(string record, string slug, double amount, int expected)
    {
        var assembly = SampleAssembly();
        var tunings = Tunings.Of(EngineOverrides.Of([new EngineOverride(OverrideKind.Ability, record, slug, amount)]), TableOf(assembly));
        var tuning = assembly.GetType("FellowshipSim.Core.Heroes.Sample.Abilities.IceLance+Tuning")!;
        Assert.Equal(expected, tuning.GetProperty("SlowStacks")!.GetValue(TuningOf(tunings, tuning)));
        Assert.Equal(expected == 2, ReferenceEquals(tunings, Tunings.Default));
    }

    [Fact]
    public void A_Whole_Default_That_Is_No_Count_Takes_A_Fraction()
    {
        var assembly = SampleAssembly();
        var tunings = Tunings.Of(EngineOverrides.Of([new EngineOverride(OverrideKind.Ability, "ice_lance", "resource_gain", 4.5),
            new EngineOverride(OverrideKind.Ability, "ice_lance", "slow_delay", 1e12)]), TableOf(assembly));
        var tuning = TuningOf(tunings, assembly.GetType("FellowshipSim.Core.Heroes.Sample.Abilities.IceLance+Tuning")!);
        Assert.Equal(4.5, tuning.GetType().GetProperty("ResourceGain")!.GetValue(tuning));
        Assert.Equal(1e12, tuning.GetType().GetProperty("SlowDelay")!.GetValue(tuning));
    }

    [Fact]
    public void An_Override_By_Rank_Is_Every_Ranks_Number()
    {
        var assembly = SampleAssembly();
        var tunings = Tunings.Of(EngineOverrides.Of([new EngineOverride(OverrideKind.Ability, "ice_lance", "bonus", 0.9)]), TableOf(assembly));
        var tuning = assembly.GetType("FellowshipSim.Core.Heroes.Sample.Abilities.IceLance+Tuning")!;
        Assert.Equal([0.9, 0.9, 0.9, 0.9], NumbersOf(tuning.GetProperty("BonusByRank")!.GetValue(TuningOf(tunings, tuning))));
        Assert.Equal([0.1, 0.2, 0.3, 0.4], NumbersOf(tuning.GetProperty("BonusByRank")!.GetValue(TuningOf(Tunings.Default, tuning))));
    }

    [Fact]
    public void A_Negative_Default_Takes_A_Negative_Number()
    {
        var value = TableOf(SampleAssembly()).Single(row => row.Slug == "slow_seconds");
        Assert.True(value.InRange(-3));
        Assert.True(value.InRange(3));
        Assert.False(value.InRange(double.NaN));
    }

    [Fact]
    public void A_Constructed_Record_Is_Noted_With_Its_Base_Classes()
    {
        var assembly = SampleAssembly();
        var lance = assembly.GetType("FellowshipSim.Core.Heroes.Sample.Abilities.IceLance")!;
        var glacial = assembly.GetType("FellowshipSim.Core.Heroes.Sample.Abilities.GlacialLance")!;
        var tunings = Tunings.Of(EngineOverrides.Of([new EngineOverride(OverrideKind.Ability, "ice_lance", "resource_gain", 4)]), TableOf(assembly));
        var build = new CharacterBuild { Hero = "Rime", PrimaryStat = 1000, Stamina = 500, Talents = [Catalog.CreateHero("Rime").TalentTreeSlots[0].TalentId] };
        var hero = HeroImporter.Import(build, tunings);
        Assert.False(tunings.HasRecord(lance));
        var made = Activator.CreateInstance(glacial, hero)!;
        Assert.True(tunings.HasRecord(glacial));
        Assert.True(tunings.HasRecord(lance));
        Assert.True(tunings.HasRecord(hero.GetType()));
        Assert.True(tunings.HasRecord(hero.Talents[0].GetType()));
        Assert.Equal(4.0, glacial.GetProperty("BaseGain")!.GetValue(made));
        Assert.Equal(5.0, glacial.GetProperty("Gain")!.GetValue(made));

        var compiled = HeroImporter.Import(build);
        Activator.CreateInstance(glacial, compiled);
        Assert.Same(Tunings.Default, compiled.Tunings);
        Assert.False(compiled.Tunings.HasRecord(glacial));
    }
}
