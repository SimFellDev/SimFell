using System.Runtime.Loader;
using FellowshipSim.Core.Domain;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace FellowshipSim.Tests;

internal static class SampleCompilation
{
    private const string Usings = """
        global using System;
        global using System.Collections.Generic;
        global using FellowshipSim.Core.Domain;
        global using FellowshipSim.Core.Engine;
        global using FellowshipSim.Core.Overrides;
        """;

    public static readonly CSharpParseOptions Parsing = new(LanguageVersion.Preview);

    private static readonly IReadOnlyList<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Append(typeof(Hero).Assembly.Location)
            .DistinctBy(Path.GetFileName).Select(path => MetadataReference.CreateFromFile(path)),
    ];

    public static Compilation Of(params SampleSource[] sources) => CSharpCompilation.Create(typeof(SampleCompilation).Assembly.GetName().Name,
        [.. sources.Prepend(new SampleSource("Usings.cs", Usings)).Select(source => CSharpSyntaxTree.ParseText(source.Text, Parsing, source.Path))],
        References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    public static IReadOnlyList<Diagnostic> Errors(Compilation compilation) =>
        [.. compilation.GetDiagnostics().Where(found => found.Severity == DiagnosticSeverity.Error)];

    public static System.Reflection.Assembly Load(Compilation compilation)
    {
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        Assert.True(emitted.Success, string.Join('\n', emitted.Diagnostics));
        image.Position = 0;
        return new AssemblyLoadContext("Samples", isCollectible: true).LoadFromStream(image);
    }
}
