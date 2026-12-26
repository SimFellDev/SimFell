using FellowshipSim.Codex.Generators;
using FellowshipSim.Core.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace FellowshipSim.Tests;

public class CodexTuningTests
{
    private const string Export = """
        {"$type":"ability","id":900,"name":"Sample Lance","heroes":["Rime"],"category":"Basic","castTime":1.5,"cooldown":6,"charges":2,"duration":8,"cost":0.5,"tuning":{"Lance.ResourceGain":{"name":"ResourceGain","value":3},"Lance.Scale":{"name":"Scale","value":1.5},"Lance.IsFree":{"name":"IsFree","value":true}}}
        {"$type":"ability","id":901,"name":"Greater Sample Lance","heroes":["Rime"],"category":"Basic","tuning":{"Lance.ResourceGain":{"name":"ResourceGain","value":5}}}
        {"$type":"ability","id":902,"name":"Quiet Sample","heroes":["Rime"],"category":"Basic"}
        {"$type":"talent","id":903,"name":"Sample Shard","cooldown":20,"origins":[{"type":"hero","id":17,"name":"Rime"}],"tuning":{"Shard.Chance":{"name":"Chance","value":0.25}}}
        {"$type":"legendary-power","id":904,"name":"Sample Spite","tuning":{"Spite.Bonus":{"name":"Bonus","value":0.1}}}
        {"$type":"item","id":905,"name":"Sample Helm","slot":"Head","hero":"Rime","grants":{"type":"legendary-power","id":904,"name":"Sample Spite"}}
        """;

    private const string LanceClass = "public abstract partial class SampleLance(Hero owner) : Ability(owner, 1, \"Lance\")";

    private const string ShardClass = "public abstract partial class SampleShard : Talent";

    private const string HandWrittenTuning = """
        {
            public const double Fraction = 0.5;
            public sealed partial class Tuning : RecordTuning;
            public Tuning Tuned => field ??= Tunings.Of<Tuning>();
        }
        """;

    private sealed class ExportText : AdditionalText
    {
        public override string Path => "entities.jsonl";

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(Export);
    }

    private readonly record struct Written(IReadOnlyDictionary<string, string> Files, IReadOnlyList<string> Problems, IReadOnlyList<string> Errors);

    private static Written Generate(string folder, string source)
    {
        var compilation = SampleCompilation.Of(new SampleSource("Sample.cs", $"namespace FellowshipSim.Core.{folder};\n{source}"));
        var driver = CSharpGeneratorDriver.Create(
                [new AbilityGenerator().AsSourceGenerator(), new TalentGenerator().AsSourceGenerator(), new LegendaryGenerator().AsSourceGenerator(), new TuningGenerator().AsSourceGenerator()],
                [new ExportText()], SampleCompilation.Parsing)
            .RunGeneratorsAndUpdateCompilation(compilation, out var written, out var diagnostics);
        var files = driver.GetRunResult().GeneratedTrees.GroupBy(tree => Path.GetFileName(tree.FilePath)).ToDictionary(group => group.Key, group => group.First().ToString());
        return new Written(files, [.. diagnostics.Select(found => found.Id)],
            [.. SampleCompilation.Errors(written).Concat(written.GetDiagnostics().Where(found => found.Id is "CS0108" or "CS0109")).Select(found => found.ToString())]);
    }

    private static Written GenerateAbility(string source) => Generate("Heroes.Rime.Abilities", source);

    private static void AssertClean(Written written)
    {
        Assert.Empty(written.Problems);
        Assert.Empty(written.Errors);
    }

    [Fact]
    public void An_Ability_Has_A_Value_For_Each_Number_But_Its_Id_And_The_Override_Fields()
    {
        var written = GenerateAbility(LanceClass + ";");
        AssertClean(written);
        Assert.EndsWith("""

                public sealed partial class Tuning : global::FellowshipSim.Core.Overrides.RecordTuning
                {
                    public double AbilityCost { get; internal set; } = SampleLance.AbilityCost;
                    public double AbilityDuration { get; internal set; } = SampleLance.AbilityDuration;
                    public double LanceResourceGain { get; internal set; } = Constants.LanceResourceGain;
                    public double LanceScale { get; internal set; } = Constants.LanceScale;
                }

                public Tuning Tuned => field ??= Tunings.Of<Tuning>();
            }

            """.ReplaceLineEndings("\n"), written.Files["Rime.Abilities.SampleLance.g.cs"]);
    }

    [Fact]
    public void A_Record_With_No_Number_Has_Both_Members()
    {
        var written = GenerateAbility("public abstract partial class QuietSample(Hero owner) : Ability(owner, 1, \"Quiet\");");
        AssertClean(written);
        Assert.Contains("RecordTuning\n    {\n    }\n\n    public Tuning Tuned =>", written.Files["Rime.Abilities.QuietSample.g.cs"]);
    }

    [Fact]
    public void A_Class_Derived_From_A_Record_Has_New_Members_And_Its_Own_Numbers()
    {
        var written = GenerateAbility(LanceClass + "{ public double Gain => Tuned.LanceResourceGain; }"
            + "public abstract partial class GreaterSampleLance(Hero owner) : SampleLance(owner) { public double GreaterGain => Tuned.LanceResourceGain; }");
        AssertClean(written);
        var derived = written.Files["Rime.Abilities.GreaterSampleLance.g.cs"];
        Assert.Contains("public new sealed partial class Tuning", derived);
        Assert.Contains("public new Tuning Tuned", derived);
        Assert.Contains("public const int LanceResourceGain = 5;", derived);
        Assert.DoesNotContain("AbilityDuration", derived);
    }

    [Fact]
    public void A_Class_Derived_From_A_Record_Without_Game_Data_Has_New_Members()
    {
        var written = GenerateAbility("public abstract partial class Finisher(Hero owner) : Ability(owner, 1, \"Finisher\")" + HandWrittenTuning
            + "public abstract partial class SampleLance(Hero owner) : Finisher(owner);");
        AssertClean(written);
        Assert.Contains("public new Tuning Tuned", written.Files["Rime.Abilities.SampleLance.g.cs"]);
        Assert.DoesNotContain("Rime.Abilities.Finisher.g.cs", written.Files.Keys);
    }

    [Theory]
    [InlineData("Heroes.Rime.Abilities", "public abstract partial class Ember(Hero owner) : Ability(owner, 1, \"Ember\")")]
    [InlineData("Heroes.Rime.Talents", "public abstract partial class Ember : Talent")]
    [InlineData("Customization.Legendaries", "public abstract partial class Ember : FellowshipSim.Core.Customization.Legendaries.Legendary")]
    public void A_Hand_Written_Tuning_Is_A_Record_Without_Game_Data(string folder, string declaration)
    {
        var written = Generate(folder, declaration + HandWrittenTuning);
        AssertClean(written);
        Assert.DoesNotContain(written.Files.Keys, file => file.Contains("Ember"));
        Assert.Contains("public double Fraction { get; internal set; } = Ember.Fraction;", written.Files["Tuning.g.cs"]);
    }

    [Fact]
    public void A_Talent_Has_Its_Fields_And_Its_Constants()
    {
        var written = Generate("Heroes.Rime.Talents", ShardClass + ";");
        AssertClean(written);
        var shard = written.Files["Rime.Talents.SampleShard.g.cs"];
        Assert.Contains("public double TalentCooldown { get; internal set; } = SampleShard.TalentCooldown;", shard);
        Assert.Contains("public double ShardChance { get; internal set; } = Constants.ShardChance;", shard);
    }

    [Fact]
    public void A_Legendary_Has_Its_Constants()
    {
        var written = Generate("Customization.Legendaries", "public abstract partial class SampleSpite : Legendary;");
        AssertClean(written);
        Assert.Contains("public double SpiteBonus { get; internal set; } = Constants.SpiteBonus;", written.Files["SampleSpite.g.cs"]);
    }

    [Theory]
    [InlineData("Heroes.Rime.Abilities", LanceClass + " { public int Tuned => 1; }", "CODEX009")]
    [InlineData("Heroes.Rime.Abilities", LanceClass + " { public int Tuning => 1; }", "CODEX009")]
    [InlineData("Heroes.Rime.Talents", ShardClass + " { public int Tuned => 1; }", "CODEX013")]
    [InlineData("Customization.Legendaries", "public abstract partial class SampleSpite : Legendary { public int Tuned => 1; }", "CODEX062")]
    public void A_Hand_Written_Member_With_A_Tuning_Members_Name_Is_An_Error(string folder, string source, string problem) =>
        Assert.Equal([problem], Generate(folder, source).Problems);
}
