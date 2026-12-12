using System.Text.RegularExpressions;

namespace FellowshipSim.Tests.Shell;

public partial class JavaScriptModuleTests
{
    private readonly record struct ModuleImport(string SourcePath, int Line, string ModulePath);

    [GeneratedRegex(@"""import""\s*,\s*(?:\$?""(?<path>[^""]*)""|(?<constant>\w+))\s*\)")]
    private static partial Regex ImportCall();

    [GeneratedRegex(@"""import""")]
    private static partial Regex ImportWord();

    [Fact]
    public void Every_imported_module_is_a_file_of_its_project()
    {
        var imports = ModuleImports();
        Assert.NotEmpty(imports);
        var missing = imports
            .Where(i => !File.Exists(ModuleFile(i)))
            .Select(i => $"{Path.GetRelativePath(TestPaths.RepositoryRoot, i.SourcePath)}:{i.Line}: {i.ModulePath} ({Path.GetRelativePath(TestPaths.RepositoryRoot, ModuleFile(i))})")
            .ToList();
        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    private static List<ModuleImport> ModuleImports()
    {
        var sourceFolder = Path.Combine(TestPaths.RepositoryRoot, "src");
        var imports = new List<ModuleImport>();
        foreach (var path in Directory.EnumerateFiles(sourceFolder, "*", SearchOption.AllDirectories)
                     .Where(path => Path.GetExtension(path) is ".razor" or ".cs")
                     .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                                    && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(path);
            var lines = text.Split('\n');
            for (var index = 0; index < lines.Length; index++)
            {
                if (!ImportWord().IsMatch(lines[index])) continue;
                var call = ImportCall().Match(lines[index]);
                Assert.True(call.Success, $"{Path.GetRelativePath(TestPaths.RepositoryRoot, path)}:{index + 1}: an import with no module path the test reads");
                var modulePath = call.Groups["path"].Success ? call.Groups["path"].Value : ConstantValue(text, call.Groups["constant"].Value, path);
                imports.Add(new ModuleImport(path, index + 1, modulePath));
            }
        }
        return imports;
    }

    private static string ConstantValue(string text, string name, string path)
    {
        var constant = Regex.Match(text, $@"const\s+string\s+{Regex.Escape(name)}\s*=\s*""(?<path>[^""]*)""");
        Assert.True(constant.Success, $"{Path.GetRelativePath(TestPaths.RepositoryRoot, path)}: {name} is no string constant of the file");
        return constant.Groups["path"].Value;
    }

    private static string ModuleFile(ModuleImport moduleImport)
    {
        var relative = moduleImport.ModulePath.Split('?')[0];
        if (relative.StartsWith("./")) relative = relative[2..];
        var sourceFolder = Path.Combine(TestPaths.RepositoryRoot, "src");
        var segments = relative.Split('/');
        if (segments[0] == "_content")
            return Path.Combine([sourceFolder, segments[1], "wwwroot", .. segments[2..]]);
        var project = Path.GetRelativePath(sourceFolder, moduleImport.SourcePath).Split(Path.DirectorySeparatorChar)[0];
        return Path.Combine([sourceFolder, project, "wwwroot", .. segments]);
    }
}
