using FellowshipSim.Core.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace FellowshipSim.Tests;

public class TunedReadAnalyzerTests
{
    private const string Record = """
        namespace FellowshipSim.Core.Heroes.Sample.Abilities;
        public abstract partial class IceLance(Hero owner) : Ability(owner, AbilityId, AbilityName)
        {
            public const int AbilityId = 900;
            public const string AbilityName = "Ice Lance";
            public const double AbilityCastTime = 1.5;
            public const int AbilityDuration = 8;
            public const double Coefficient = 2.5;
            public const double SlowFraction = 0.5;
            public const int SlowEffectId = 17;
            public static class Constants
            {
                public const int ResourceGain = 3;
                public static readonly double[] BonusByRank = [0.1, 0.2];
            }
            public sealed partial class Tuning : RecordTuning
            {
                public int AbilityDuration { get; internal set; } = IceLance.AbilityDuration;
                public int ResourceGain { get; internal set; } = Constants.ResourceGain;
                public double Coefficient { get; internal set; } = IceLance.Coefficient;
                public double SlowFraction { get; internal set; } = IceLance.SlowFraction;
                public IReadOnlyList<double> BonusByRank { get; internal set; } = Constants.BonusByRank;
            }
            public Tuning Tuned => field ??= Tunings.Of<Tuning>();
            public static readonly AuraDef Chill = AuraDef.Tuned(t => AuraDef.Effect("Chill", SlowEffectId, t.Of<Tuning>().AbilityDuration) with { IsProc = true });
            public static readonly AuraDef Plain = AuraDef.Effect("Plain", SlowEffectId, 5);
        }
        """;

    private static IReadOnlyList<string> Sites(string members, string space = "FellowshipSim.Core.Heroes.Sample.Abilities", bool isEnabled = true)
    {
        var compilation = SampleCompilation.Of(new SampleSource("IceLance.cs", Record), new SampleSource("Reader.cs", $$"""
            using FellowshipSim.Core.Heroes.Sample.Abilities;
            namespace {{space}}
            {
                public abstract class Reader(Hero owner) : IceLance(owner)
                {
                    {{members}}
                }
            }
            """));
        Assert.Empty(SampleCompilation.Errors(compilation));
        if (isEnabled)
        {
            compilation = compilation.WithOptions(compilation.Options.WithSpecificDiagnosticOptions(
                [new KeyValuePair<string, ReportDiagnostic>(TunedReadAnalyzer.UntunedReadId, ReportDiagnostic.Error)]));
        }
        var found = compilation.WithAnalyzers([new TunedReadAnalyzer()]).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
        Assert.All(found, diagnostic => Assert.Equal(TunedReadAnalyzer.UntunedReadId, diagnostic.Id));
        return [.. found.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan))];
    }

    [Theory]
    [InlineData("public double Read() => Constants.ResourceGain;", "Constants.ResourceGain")]
    [InlineData("public double Read() => AbilityDuration;", "AbilityDuration")]
    [InlineData("public double Read() => IceLance.SlowFraction;", "IceLance.SlowFraction")]
    [InlineData("public double Read() => Constants.BonusByRank[0];", "Constants.BonusByRank")]
    [InlineData("public const double Slowed = 1 - SlowFraction;", "SlowFraction")]
    [InlineData("public double Read() { const double Slowed = 1 - SlowFraction; return Slowed; }", "SlowFraction")]
    [InlineData("public static readonly AuraDef Buff = AuraDef.Effect(\"Buff\", 1, AbilityDuration);", "AbilityDuration")]
    [InlineData("public AuraDef Read() => Chill.WithDuration(3);", "Chill.WithDuration(3)")]
    [InlineData("public AuraDef Read() => Chill with { MaxStacks = 3 };", "Chill with { MaxStacks = 3 }")]
    [InlineData("public AuraDef Read() => Tunings.Aura(Chill.WithMaxStacks(3));", "Chill.WithMaxStacks(3)")]
    [InlineData("public double Read() => Chill.Duration.TotalSeconds;", "Chill.Duration")]
    [InlineData("public bool Read(SimTime now) => Owner.Auras.GetStacks(Chill, now) >= IceLance.Chill.MaxStacks;", "IceLance.Chill.MaxStacks")]
    [InlineData("public int Read() => Chill.Modifiers.Count;", "Chill.Modifiers")]
    [InlineData("public static readonly double ChillSeconds = Chill.Duration.TotalSeconds;", "Chill.Duration")]
    [InlineData("public void Read() => Owner.Auras.Get(Chill)!.Stacks.CompareTo(Chill.MaxStacks);", "Chill.MaxStacks")]
    public void A_Read_Of_A_Compiled_Value_Is_An_Error(string members, string site) => Assert.Equal([site], Sites(members));

    [Theory]
    [InlineData("public double Read() => Tuned.ResourceGain + Tuned.AbilityDuration + Tuned.SlowFraction + Tuned.BonusByRank[0];")]
    [InlineData("public double Read(Hero hero) => hero.Tunings.Of<IceLance.Tuning>().ResourceGain;")]
    [InlineData("public string Read() => AbilityName + AbilityId + SlowEffectId;")]
    [InlineData("public double Read() => AbilityCastTime + Coefficient;")]
    [InlineData("public string Read() => nameof(AbilityDuration);")]
    [InlineData("public double Read(double seconds = AbilityDuration) => seconds;")]
    [InlineData("public bool Read(int count) { switch (count) { case Constants.ResourceGain: return true; default: return count is AbilityDuration; } }")]
    [InlineData("[System.ComponentModel.DefaultValue(AbilityDuration)] public int Read() => 1;")]
    [InlineData("public AuraDef Read() => Tunings.Aura(Chill).WithDuration(3);")]
    [InlineData("public AuraDef Read() => Tunings.Aura(Chill) with { MaxStacks = 3 };")]
    [InlineData("public AuraDef Read() => Plain.WithDuration(3);")]
    [InlineData("public double Read() => Plain.Duration.TotalSeconds + Plain.MaxStacks + Plain.Modifiers.Count;")]
    [InlineData("public double Read() => Tunings.Aura(Chill).Duration.TotalSeconds + Tunings.Aura(Chill).MaxStacks + Tunings.Aura(Chill).Modifiers.Count;")]
    [InlineData("public double Read(Aura held) => held.Duration.TotalSeconds + held.MaxStacks + held.Def.Modifiers.Count;")]
    [InlineData("public string Read() => Chill.Name + Chill.LogId + Chill.Id;")]
    [InlineData("public static readonly ResourceDef Frost = new(\"Frost\", Max: AbilityDuration, Initial: Constants.ResourceGain);")]
    [InlineData("public bool Read(SimTime now) => Owner.Auras.HasAura(Chill, now);")]
    public void A_Tuned_Read_And_A_Read_That_Needs_A_Constant_Are_No_Error(string members) => Assert.Empty(Sites(members));

    [Fact]
    public void Customization_Is_Checked_And_Other_Folders_Are_Not()
    {
        const string Read = "public double Read() => AbilityDuration;";
        Assert.Single(Sites(Read, "FellowshipSim.Core.Customization.Aspects"));
        Assert.Empty(Sites(Read, "FellowshipSim.Core.Engine"));
    }

    [Fact]
    public void The_Rule_Is_Off_Until_A_Folder_Turns_It_On() => Assert.Empty(Sites("public double Read() => AbilityDuration;", isEnabled: false));
}
